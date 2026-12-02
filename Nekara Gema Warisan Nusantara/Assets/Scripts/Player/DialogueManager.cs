using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Events;

[System.Serializable]
public struct DialogItem
{
    public enum PosisiSpeaker { Kiri, Kanan }

    [Header("Siapa yang Berbicara?")]
    public PosisiSpeaker siapaYangNgobrol;

    [Header("Identitas & Percakapan")]
    public string namaKarakter;
    [TextArea(3, 10)]
    public string isiDialog;

    [Header("Sprite Karakter (Opsional)")]
    public Sprite spriteKiri;
    public Sprite spriteKanan;

    [Header("Video Latar (Opsional)")]
    [Tooltip("Kosong = video sebelumnya tetap berputar. Terisi = ganti video dengan transisi crossfade.")]
    public VideoClip videoLatar;
}

public class DialogueManager : MonoBehaviour
{
    // Satu "layer" video: RawImage + VideoPlayer + RenderTexture
    private class LayerVideo
    {
        public RawImage raw;
        public VideoPlayer vp;
        public RenderTexture rt;
    }

    [Header("UI Komponen Nama & Dialog")]
    public TextMeshProUGUI textNamaKiri;
    public TextMeshProUGUI textNamaKanan;
    public TextMeshProUGUI textIsiDialog;
    public Image imageKiri;
    public Image imageKanan;

    [Header("Efek Portrait (PortraitSpeakFX)")]
    [Tooltip("Portrait yang posisinya di KIRI layar")]
    public PortraitSpeakFX fxKiri;
    [Tooltip("Portrait yang posisinya di KANAN layar")]
    public PortraitSpeakFX fxKanan;

    [Header("Fokus UI (vignette + instruksi klik)")]
    [Tooltip("Drag objek yang punya script PrologFokusUI (PrologManager). Kosongin kalau scene ini nggak butuh.")]
    public PrologFokusUI fokusUI;

    [Header("Video Latar (Crossfade)")]
    [Tooltip("Dua RawImage untuk crossfade. WAJIB satu parent yang sama (taruh di belakang UI dialog). VideoPlayer ditambahkan otomatis.")]
    public RawImage videoLayerA;
    public RawImage videoLayerB;
    [Tooltip("Lama transisi mix antar video (detik)")]
    public float durasiTransisiVideo = 1f;
    [Tooltip("Matikan suara video latar")]
    public bool muteVideo = true;

    [Header("Daftar Percakapan (Atur di Inspector)")]
    public List<DialogItem> daftarPercakapan = new List<DialogItem>();

    [Header("Pengaturan Ketik")]
    public float kecepatanKetik = 0.03f;

    [Header("Event Ketika Dialog Selesai")]
    public UnityEvent onDialogSelesai;

    private int indexDialog = 0;
    private string kalimatSaatIni = "";
    private bool sedangMengetik = false;
    private bool bolehLanjut = false;
    private PortraitSpeakFX pembicaraAktif;
    private Coroutine ketikCoroutine;

    // --- state video ---
    private LayerVideo layerAktif;     // yang lagi tampil
    private LayerVideo layerBerikut;   // yang akan masuk
    private VideoClip clipSaatIni;
    private Coroutine transisiCoroutine;
    private bool transisiBerjalan = false;

    void Awake()
    {
        // kalau fx belum di-drag, coba ambil dari imageKiri / imageKanan
        if (!fxKiri && imageKiri) fxKiri = imageKiri.GetComponent<PortraitSpeakFX>();
        if (!fxKanan && imageKanan) fxKanan = imageKanan.GetComponent<PortraitSpeakFX>();

        SiapkanLayerVideo();
    }

    void Start()
    {
        // nyalain vignette dari awal dialog
        if (fokusUI) fokusUI.SetVignette(true);

        if (daftarPercakapan.Count > 0)
        {
            MulaiDialogBaru();
        }
    }

    void OnDestroy()
    {
        BersihkanLayer(layerAktif);
        BersihkanLayer(layerBerikut);
    }

    void Update()
    {
        // Mendeteksi klik mouse / tap layar / tombol Spasi
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))
        {
            if (sedangMengetik)
            {
                // Klik 1: Hentikan animasi ketik (HANYA coroutine ketik, transisi video tetap jalan)
                if (ketikCoroutine != null) StopCoroutine(ketikCoroutine);
                ketikCoroutine = null;
                textIsiDialog.maxVisibleCharacters = int.MaxValue;

                // Pastikan alignment tetap Top-Left atau Top-Right saat di-skip
                DialogItem item = daftarPercakapan[indexDialog];
                if (textIsiDialog != null)
                {
                    if (item.siapaYangNgobrol == DialogItem.PosisiSpeaker.Kiri)
                        textIsiDialog.alignment = TextAlignmentOptions.TopLeft;
                    else
                        textIsiDialog.alignment = TextAlignmentOptions.TopRight;
                }

                sedangMengetik = false;
                bolehLanjut = true;
                if (pembicaraAktif) pembicaraAktif.SetTalking(false);
                if (fokusUI) fokusUI.SetInstruksi(true); // munculin ikon klik
            }
            else if (bolehLanjut)
            {
                // Klik 2: Lanjut ke dialog berikutnya
                bolehLanjut = false;
                LanjutDialog();
            }
        }
    }

    void MulaiDialogBaru()
    {
        // sembunyiin ikon klik selama teks lagi diketik
        if (fokusUI) fokusUI.SetInstruksi(false);

        DialogItem item = daftarPercakapan[indexDialog];
        kalimatSaatIni = item.isiDialog;

        // Video latar: kosong = lanjut video sebelumnya, terisi = crossfade ke video baru
        if (item.videoLatar != null)
        {
            GantiVideo(item.videoLatar);
        }

        bool kiriBicara = item.siapaYangNgobrol == DialogItem.PosisiSpeaker.Kiri;

        // Atur Posisi Nama & Alignment Teks (Top-Left untuk Kiri, Top-Right untuk Kanan)
        if (kiriBicara)
        {
            if (textNamaKiri != null)
            {
                textNamaKiri.gameObject.SetActive(true);
                textNamaKiri.text = item.namaKarakter;
            }
            if (textNamaKanan != null)
            {
                textNamaKanan.gameObject.SetActive(false);
            }

            if (textIsiDialog != null)
            {
                textIsiDialog.alignment = TextAlignmentOptions.TopLeft;
            }
        }
        else
        {
            if (textNamaKanan != null)
            {
                textNamaKanan.gameObject.SetActive(true);
                textNamaKanan.text = item.namaKarakter;
            }
            if (textNamaKiri != null)
            {
                textNamaKiri.gameObject.SetActive(false);
            }

            if (textIsiDialog != null)
            {
                textIsiDialog.alignment = TextAlignmentOptions.TopRight;
            }
        }

        // Atur Gambar Sisi Kiri
        if (imageKiri != null && item.spriteKiri != null)
        {
            imageKiri.gameObject.SetActive(true);
            imageKiri.sprite = item.spriteKiri;
        }
        else if (imageKiri != null)
        {
            imageKiri.gameObject.SetActive(false);
        }

        // Atur Gambar Sisi Kanan
        if (imageKanan != null && item.spriteKanan != null)
        {
            imageKanan.gameObject.SetActive(true);
            imageKanan.sprite = item.spriteKanan;
        }
        else if (imageKanan != null)
        {
            imageKanan.gameObject.SetActive(false);
        }

        // Sorot portrait yang lagi bicara (yang diem jadi redup)
        if (fxKiri) fxKiri.SetSpeaking(kiriBicara);
        if (fxKanan) fxKanan.SetSpeaking(!kiriBicara);
        pembicaraAktif = kiriBicara ? fxKiri : fxKanan;

        // Masukkan teks penuh ke TextMeshPro, lalu jalankan animasi ketik
        if (textIsiDialog != null)
        {
            textIsiDialog.text = kalimatSaatIni;
            ketikCoroutine = StartCoroutine(KetikTeks());
        }
    }

    IEnumerator KetikTeks()
    {
        sedangMengetik = true;
        bolehLanjut = false;
        if (pembicaraAktif) pembicaraAktif.SetTalking(true);

        // hitung karakter yang benar-benar tampil (tag rich text nggak ikut dihitung)
        textIsiDialog.maxVisibleCharacters = 0;
        textIsiDialog.ForceMeshUpdate();
        int totalKarakter = textIsiDialog.textInfo.characterCount;

        for (int i = 0; i <= totalKarakter; i++)
        {
            textIsiDialog.maxVisibleCharacters = i;
            yield return new WaitForSeconds(kecepatanKetik);
        }

        sedangMengetik = false;
        bolehLanjut = true;
        ketikCoroutine = null;
        if (pembicaraAktif) pembicaraAktif.SetTalking(false);
        if (fokusUI) fokusUI.SetInstruksi(true); // munculin ikon klik
    }

    public void LanjutDialog()
    {
        indexDialog++;

        if (indexDialog < daftarPercakapan.Count)
        {
            MulaiDialogBaru();
        }
        else
        {
            Debug.Log("Dialog Selesai!");
            if (fxKiri) fxKiri.SetSpeaking(false);
            if (fxKanan) fxKanan.SetSpeaking(false);
            if (fokusUI)
            {
                fokusUI.SetInstruksi(false);
                fokusUI.SetVignette(false);
            }
            onDialogSelesai.Invoke();
        }
    }

    // =====================================================================
    //  VIDEO LATAR
    // =====================================================================

    void SiapkanLayerVideo()
    {
        if (videoLayerA == null || videoLayerB == null)
        {
            if (videoLayerA != null || videoLayerB != null)
                Debug.LogWarning("DialogueManager: isi KEDUA slot Video Layer (A dan B) supaya crossfade jalan.");
            return;
        }

        layerAktif = BuatLayer(videoLayerA);
        layerBerikut = BuatLayer(videoLayerB);
    }

    LayerVideo BuatLayer(RawImage raw)
    {
        var layer = new LayerVideo { raw = raw };

        layer.vp = raw.GetComponent<VideoPlayer>();
        if (layer.vp == null) layer.vp = raw.gameObject.AddComponent<VideoPlayer>();

        layer.vp.playOnAwake = false;
        layer.vp.isLooping = true;
        layer.vp.skipOnDrop = true;
        layer.vp.renderMode = VideoRenderMode.RenderTexture;
        layer.vp.waitForFirstFrame = true;
        if (muteVideo) layer.vp.audioOutputMode = VideoAudioOutputMode.None;

        SetAlpha(raw, 0f);
        raw.gameObject.SetActive(false);
        return layer;
    }

    void GantiVideo(VideoClip clip)
    {
        if (layerAktif == null || layerBerikut == null) return;
        if (clip == clipSaatIni) return; // video sama, biarkan lanjut

        // kalau transisi sebelumnya belum kelar, langsung selesaikan dulu
        if (transisiBerjalan) SelesaikanTransisi();

        clipSaatIni = clip;
        transisiCoroutine = StartCoroutine(TransisiVideo(clip));
    }

    IEnumerator TransisiVideo(VideoClip clip)
    {
        transisiBerjalan = true;

        LayerVideo masuk = layerBerikut;
        LayerVideo keluar = layerAktif;

        // siapin RenderTexture sesuai ukuran video
        BuangRT(masuk);
        masuk.rt = new RenderTexture((int)clip.width, (int)clip.height, 0);
        masuk.vp.targetTexture = masuk.rt;
        masuk.raw.texture = masuk.rt;
        masuk.vp.clip = clip;

        // layer harus aktif sebelum Prepare(), tapi tetap transparan dulu
        SetAlpha(masuk.raw, 0f);
        masuk.raw.gameObject.SetActive(true);

        // prepare dulu biar nggak ada frame hitam
        masuk.vp.Prepare();
        while (!masuk.vp.isPrepared) yield return null;

        masuk.vp.Play();
        float guard = 0f;
        while (masuk.vp.frame < 1 && guard < 1f)
        {
            guard += Time.unscaledDeltaTime;
            yield return null;
        }

        // layer masuk ditaruh di atas layer keluar, lalu fade in
        masuk.raw.gameObject.SetActive(true);
        masuk.raw.transform.SetAsLastSibling();
        SetAlpha(masuk.raw, 0f);

        float t = 0f;
        float durasi = Mathf.Max(0.01f, durasiTransisiVideo);
        while (t < durasi)
        {
            t += Time.unscaledDeltaTime;
            SetAlpha(masuk.raw, Mathf.Clamp01(t / durasi));
            yield return null;
        }

        SelesaikanTransisi();
    }

    // Dipanggil di akhir transisi, atau kalau transisi diputus oleh video baru
    void SelesaikanTransisi()
    {
        if (!transisiBerjalan) return;

        if (transisiCoroutine != null) StopCoroutine(transisiCoroutine);
        transisiCoroutine = null;

        LayerVideo masuk = layerBerikut;
        LayerVideo keluar = layerAktif;

        if (masuk.vp.isPlaying || masuk.vp.isPrepared)
        {
            SetAlpha(masuk.raw, 1f);
            masuk.raw.gameObject.SetActive(true);
        }

        // video lama dihentikan & dibersihkan
        keluar.vp.Stop();
        SetAlpha(keluar.raw, 0f);
        keluar.raw.gameObject.SetActive(false);
        BuangRT(keluar);

        // tukar peran
        layerAktif = masuk;
        layerBerikut = keluar;
        transisiBerjalan = false;
    }

    void SetAlpha(RawImage raw, float a)
    {
        Color c = raw.color;
        c.a = a;
        raw.color = c;
    }

    void BuangRT(LayerVideo layer)
    {
        if (layer == null || layer.rt == null) return;
        layer.vp.targetTexture = null;
        layer.rt.Release();
        Destroy(layer.rt);
        layer.rt = null;
    }

    void BersihkanLayer(LayerVideo layer)
    {
        if (layer == null) return;
        if (layer.vp != null) layer.vp.Stop();
        BuangRT(layer);
    }
}
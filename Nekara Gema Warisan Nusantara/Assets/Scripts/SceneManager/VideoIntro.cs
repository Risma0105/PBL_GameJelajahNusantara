using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

// Putar video intro layar penuh, lalu pindah ke scene berikutnya.
// Tampilan (layar hitam, video, teks lewati) dibuat otomatis lewat kode.
public class VideoIntro : MonoBehaviour
{
    public VideoClip video;
    public string namaSceneBerikutnya = "08_Prolog";
    public bool bisaDilewati = true;

    [Header("Font Kustom (Opsional)")]
    public TMP_FontAsset fontTeksLewati;

    private VideoPlayer pemutar;
    private RenderTexture layarVideo;
    private RawImage gambar;
    private AspectRatioFitter rasio;
    private readonly List<AudioSource> suaraDijeda = new List<AudioSource>();
    private float waktuMulai;
    private bool sudahPindah;

    void Start()
    {
        waktuMulai = Time.unscaledTime;
        Time.timeScale = 1f;

        if (video == null)
        {
            Debug.LogError("VideoIntro: kolom Video masih kosong.", this);
            Lanjut();
            return;
        }

        // Jeda musik / suara lain supaya tidak menabrak suara video
        foreach (AudioSource s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (!s.isPlaying) continue;
            s.Pause();
            suaraDijeda.Add(s);
        }

        BuatTampilan();

        pemutar = gameObject.AddComponent<VideoPlayer>();
        pemutar.playOnAwake = false;
        pemutar.isLooping = false;
        pemutar.clip = video;
        pemutar.renderMode = VideoRenderMode.RenderTexture;
        pemutar.audioOutputMode = VideoAudioOutputMode.Direct;

        pemutar.prepareCompleted += SiapDiputar;
        pemutar.loopPointReached += _ => Lanjut();
        pemutar.errorReceived += (_, pesan) =>
        {
            Debug.LogError("VideoIntro: " + pesan, this);
            Lanjut();
        };
        pemutar.Prepare();
    }

    void SiapDiputar(VideoPlayer p)
    {
        int lebar = Mathf.Max(1, (int)p.width);
        int tinggi = Mathf.Max(1, (int)p.height);

        if (layarVideo != null)
        {
            layarVideo.Release();
            Destroy(layarVideo);
        }

        layarVideo = new RenderTexture(lebar, tinggi, 0);
        p.targetTexture = layarVideo;

        gambar.texture = layarVideo;
        gambar.color = Color.white;
        rasio.aspectRatio = (float)lebar / tinggi;

        p.Play();
    }

    void Update()
    {
        // Jeda 0.5 detik supaya klik tombol Start tidak ikut melewati video
        if (!bisaDilewati || Time.unscaledTime - waktuMulai < 0.5f) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape))
            Lanjut();
    }

    void Lanjut()
    {
        if (sudahPindah) return;
        sudahPindah = true;

        if (pemutar != null) pemutar.Stop();
        foreach (AudioSource s in suaraDijeda)
            if (s != null) s.UnPause();

        SceneManager.LoadScene(namaSceneBerikutnya);
    }

    void BuatTampilan()
    {
        GameObject kanvasObj = new GameObject("KanvasVideo", typeof(RectTransform));
        Canvas kanvas = kanvasObj.AddComponent<Canvas>();
        kanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        kanvas.sortingOrder = 1000;

        CanvasScaler skala = kanvasObj.AddComponent<CanvasScaler>();
        skala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        skala.referenceResolution = new Vector2(1920f, 1080f);

        // Latar hitam
        Image latar = new GameObject("Latar", typeof(RectTransform)).AddComponent<Image>();
        latar.color = Color.black;
        Penuhi(latar.rectTransform, kanvasObj.transform);

        // Gambar video (hitam dulu sampai video siap)
        gambar = new GameObject("Video", typeof(RectTransform)).AddComponent<RawImage>();
        gambar.color = Color.black;
        Penuhi(gambar.rectTransform, kanvasObj.transform);
        rasio = gambar.gameObject.AddComponent<AspectRatioFitter>();
        rasio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        rasio.aspectRatio = 16f / 9f;

        if (!bisaDilewati) return;

        TextMeshProUGUI teks = new GameObject("TeksLewati", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        teks.transform.SetParent(kanvasObj.transform, false);

        if (fontTeksLewati != null)
            teks.font = fontTeksLewati;

        teks.text = "Tekan Spasi untuk lewati";
        teks.fontSize = 50f;
        teks.alignment = TextAlignmentOptions.BottomRight;
        teks.color = new Color(1f, 1f, 1f, 0.7f);

        RectTransform rt = teks.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-40f, 30f);
        rt.sizeDelta = new Vector2(600f, 50f);
    }

    void Penuhi(RectTransform rt, Transform induk)
    {
        rt.SetParent(induk, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    void OnDestroy()
    {
        if (pemutar != null)
            pemutar.targetTexture = null;

        if (layarVideo != null)
        {
            layarVideo.Release();
            Destroy(layarVideo);
        }
    }
}
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Panah UI yang menunjuk ke tujuan aktif (diambil dari UIManager.KunciTujuan).
/// - Target di luar layar  : panah menempel di tepi layar, mengarah ke target.
/// - Target di dalam layar : panah melayang di atas target, menunjuk ke bawah.
/// Tidak selalu tampil: hanya kalau pemain lama tidak progres, atau minta petunjuk (tombol H / tombol UI).
/// Pasang di objek panah (Image) di dalam Canvas UI.
public class PetunjukArah : MonoBehaviour
{
    [Header("Referensi UI (boleh dikosongkan: panah dibuat otomatis)")]
    [Tooltip("Image panah menghadap ke KANAN. Kosongkan = dibuat otomatis dengan sprite pixel bawaan.")]
    public RectTransform panah;
    [Tooltip("CanvasGroup di objek panah. Kosongkan = dibuat otomatis.")]
    public CanvasGroup grup;
    [Tooltip("Ukuran panah otomatis (pixel referensi canvas).")]
    public float ukuranPanah = 120f;
    [Tooltip("Warna isi panah otomatis.")]
    public Color warnaPanah = new Color32(255, 205, 60, 255);

    [Header("Kapan muncul")]
    [Tooltip("Panah muncul kalau tujuan tidak berubah selama ini (detik). Eksplorasi tetap bebas sebelum itu.")]
    public float munculSetelahDiam = 15f;
    [Tooltip("Lama panah tampil setelah pemain menekan H / tombol petunjuk.")]
    public float durasiMintaPetunjuk = 6f;
    [Tooltip("Centang untuk tes: panah selalu tampil.")]
    public bool selaluTampil = false;
    [Tooltip("Panah hilang kalau player sudah sedekat ini dengan target (unit dunia).")]
    public float jarakSampai = 2.5f;

    [Header("Kunci cadangan scene ini")]
    [Tooltip("Dipakai kalau target tujuan tidak ada di scene ini. Contoh di museum dalam: 'Keluar' (pasang TargetPetunjuk di pintu).")]
    public string kunciCadangan = "";

    [Header("Tampilan")]
    [Tooltip("Jarak panah dari tepi layar (pixel referensi canvas).")]
    public float jarakTepi = 140f;
    [Tooltip("Tinggi panah di atas target saat target terlihat (pixel referensi canvas).")]
    public float tinggiDiAtasTarget = 120f;
    public float kecepatanFade = 4f;

    Camera cam;
    Canvas canvas;
    RectTransform areaCanvas;
    Transform player;

    string kunciTerakhir;
    float waktuTujuanBerubah;
    float tampilSampai;

    void Awake()
    {
        Canvas c = GetComponentInParent<Canvas>();
        if (c == null)
        {
            Debug.LogWarning("[PetunjukArah] Harus berada di dalam Canvas UI.");
            enabled = false;
            return;
        }
        canvas = c.rootCanvas;
        areaCanvas = canvas.transform as RectTransform;

        SiapkanPanah();
        grup.alpha = 0f;
    }

    // Buat objek panah + sprite pixel kalau belum diisi dari Inspector
    void SiapkanPanah()
    {
        if (panah == null)
        {
            GameObject go = new GameObject("Panah", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            panah = (RectTransform)go.transform;
        }

        Image img = panah.GetComponent<Image>();
        if (img != null)
        {
            img.raycastTarget = false;
            if (img.sprite == null)
            {
                img.sprite = BuatSpritePanah(warnaPanah);
                panah.sizeDelta = Vector2.one * ukuranPanah;
            }
        }

        if (grup == null) grup = panah.GetComponent<CanvasGroup>();
        if (grup == null) grup = panah.gameObject.AddComponent<CanvasGroup>();
        grup.blocksRaycasts = false;
        grup.interactable = false;
    }

    // Panah pixel 16x16 menghadap kanan: garis tepi gelap, isi warna, kilau di atas
    static Sprite BuatSpritePanah(Color isi)
    {
        const int N = 16;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;          // biar tetap tajam ala pixel art
        tex.wrapMode = TextureWrapMode.Clamp;

        Color kosong = new Color(0f, 0f, 0f, 0f);
        Color garis = new Color32(45, 28, 16, 255);
        Color terang = Color.Lerp(isi, Color.white, 0.55f);

        bool Di(int x, int y)
        {
            if (x < 0 || y < 0 || x >= N || y >= N) return false;
            float dy = Mathf.Abs(y - 7.5f);
            bool batang = x >= 1 && x <= 8 && dy <= 2.5f;
            bool kepala = x >= 8 && dy <= (15 - x) + 0.5f;
            return batang || kepala;
        }

        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                Color warna;
                if (!Di(x, y)) warna = kosong;
                else if (!Di(x + 1, y) || !Di(x - 1, y) || !Di(x, y + 1) || !Di(x, y - 1)) warna = garis;
                else if (!Di(x, y + 2)) warna = terang;   // baris tepat di bawah garis atas
                else warna = isi;
                tex.SetPixel(x, y, warna);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 16f);
    }

    /// Hubungkan ke OnClick tombol "lampu/petunjuk" di HUD (berguna untuk versi mobile).
    public void MintaPetunjuk()
    {
        tampilSampai = Time.unscaledTime + durasiMintaPetunjuk;
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (cam == null || panah == null) return;

        // Hitung "diam" sejak tujuan terakhir berubah
        string kunci = UIManager.Instance != null ? UIManager.Instance.KunciTujuan : null;
        if (kunci != kunciTerakhir)
        {
            kunciTerakhir = kunci;
            waktuTujuanBerubah = Time.time;   // Time.time berhenti saat game di-pause
        }

        if (TekanH()) MintaPetunjuk();

        Vector3 posPlayer = player != null ? player.position : cam.transform.position;
        TargetPetunjuk target = TargetPetunjuk.Cari(kunci, posPlayer);
        if (target == null && !string.IsNullOrEmpty(kunci))
            target = TargetPetunjuk.Cari(kunciCadangan, posPlayer);

        bool mauTampil = target != null &&
                         (selaluTampil ||
                          Time.time - waktuTujuanBerubah >= munculSetelahDiam ||
                          Time.unscaledTime < tampilSampai);

        if (mauTampil && player != null &&
            Vector2.Distance(player.position, target.Posisi) <= jarakSampai)
            mauTampil = false;

        if (grup != null)
            grup.alpha = Mathf.MoveTowards(grup.alpha, mauTampil ? 1f : 0f, kecepatanFade * Time.unscaledDeltaTime);

        if (target != null) Posisikan(target.Posisi);
    }

    void Posisikan(Vector3 posisiDunia)
    {
        float skala = canvas.scaleFactor;
        Vector3 layar = cam.WorldToScreenPoint(posisiDunia);
        Vector2 tengah = new Vector2(Screen.width, Screen.height) * 0.5f;
        float tepi = jarakTepi * skala;

        bool terlihat = layar.z > 0f &&
                        layar.x > tepi && layar.x < Screen.width - tepi &&
                        layar.y > tepi && layar.y < Screen.height - tepi;

        Vector2 titik;
        float sudut;

        if (terlihat)
        {
            // Melayang naik-turun di atas target, menunjuk ke bawah
            float ayun = Mathf.Sin(Time.unscaledTime * 4f) * 12f * skala;
            titik = new Vector2(layar.x, layar.y + tinggiDiAtasTarget * skala + ayun);
            sudut = -90f;
        }
        else
        {
            Vector2 arah = (Vector2)layar - tengah;
            if (layar.z < 0f) arah = -arah;
            if (arah.sqrMagnitude < 0.01f) arah = Vector2.up;

            float setengahW = tengah.x - tepi;
            float setengahH = tengah.y - tepi;
            float k = Mathf.Min(setengahW / Mathf.Max(Mathf.Abs(arah.x), 0.001f),
                                setengahH / Mathf.Max(Mathf.Abs(arah.y), 0.001f));
            titik = tengah + arah * k;
            sudut = Mathf.Atan2(arah.y, arah.x) * Mathf.Rad2Deg;
        }

        Camera camUI = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(areaCanvas, titik, camUI, out Vector2 lokal);
        panah.position = areaCanvas.TransformPoint(lokal);
        panah.localRotation = Quaternion.Euler(0f, 0f, sudut);
    }

    static bool TekanH()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.H);
#endif
    }
}
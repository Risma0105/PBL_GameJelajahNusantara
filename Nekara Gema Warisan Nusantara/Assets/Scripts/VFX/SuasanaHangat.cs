using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

// Suasana hangat (kekuningan) untuk scene perayaan / pagelaran seni. Semua dibuat lewat kode, tanpa aset.
//
// Cara pakai: tambahkan script ini ke objek yang sama dengan SuasanaMeriah, lalu Play.
// Isinya:
//   1. Global Light 2D digeser pelan ke warna hangat + sedikit lebih terang, lalu "bernapas" halus
//   2. Haze kuning tipis di seluruh layar
//   3. Tepi layar menghangat (vinyet oranye-emas)
//   4. Kilau emas kecil melayang pelan
// Semua layer ada di bawah UI game dan tidak menghalangi klik.
public class SuasanaHangat : MonoBehaviour
{
    public static SuasanaHangat Instance { get; private set; }

    [Header("Cahaya Global (Global Light 2D)")]
    [Tooltip("Kosongkan = otomatis cari semua Global Light 2D di scene")]
    public Light2D lampuGlobal;
    public Color warnaCahaya = new Color(1f, 0.88f, 0.62f);
    [Tooltip("Seberapa jauh warna cahaya digeser ke warna hangat. 0 = tidak berubah, 1 = penuh. Pelan-pelan saja")]
    [Range(0f, 1f)] public float kekuatanWarna = 0.5f;
    [Tooltip("Tambahan terang. 0.04 = 4% lebih terang")]
    public float tambahTerang = 0.04f;
    [Tooltip("Cahaya naik-turun sangat tipis seperti lampu pesta. 0 = tidak bernapas")]
    public float napasCahaya = 0.03f;
    public float kecepatanNapas = 0.8f;
    [Tooltip("Lama suasana menghangat sejak scene dibuka")]
    public float durasiMasuk = 2.5f;

    [Header("Haze Hangat (kuning tipis menutupi layar)")]
    public Color warnaHaze = new Color(1f, 0.82f, 0.45f, 0.06f);

    [Header("Tepi Layar Hangat (vinyet)")]
    public Color warnaVinyet = new Color(1f, 0.60f, 0.20f, 0.25f);
    [Range(0f, 1f)] public float vinyetMulai = 0.45f;
    [Range(0f, 1.2f)] public float vinyetAkhir = 1.0f;

    [Header("Kilau Emas Melayang")]
    public int jumlahKilau = 22;
    public Color warnaKilau = new Color(1f, 0.86f, 0.45f, 0.45f);
    [Tooltip("Ukuran titik kilau (pixel): min, maks")]
    public Vector2 ukuranKilau = new Vector2(6f, 18f);
    [Tooltip("Kecepatan naik (satuan layar per detik): min, maks")]
    public Vector2 kecepatanNaik = new Vector2(0.015f, 0.05f);

    [Header("Kilau Sesaat (dipanggil saat meriam confetti menembak)")]
    public float durasiKilau = 1.2f;

    class KilauRuntime
    {
        public RectTransform rt;
        public RawImage img;
        public float x, y, kecepatan, goyang, fase, kedip;
    }

    private readonly List<Light2D> daftarLampu = new List<Light2D>();
    private readonly List<Color> warnaAsli = new List<Color>();
    private readonly List<float> intensitasAsli = new List<float>();

    private readonly List<KilauRuntime> daftarKilau = new List<KilauRuntime>();
    private RectTransform area;
    private RawImage haze;
    private RawImage vinyet;
    private Texture2D texVinyet;
    private Texture2D texKilau;

    private float waktuMasuk = 0f;
    private float kilauSesaat = 0f;     // 1 -> 0 setelah Kilau() dipanggil

    // Panggil dari SuasanaMeriah.Tembak() supaya cahaya sedikit menyala saat meriam menembak
    public void Kilau()
    {
        kilauSesaat = 1f;
    }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        // --- Cari Global Light 2D & catat nilai aslinya ---
        if (lampuGlobal != null)
        {
            DaftarkanLampu(lampuGlobal);
        }
        else
        {
            Light2D[] semua = FindObjectsByType<Light2D>(FindObjectsSortMode.None);
            foreach (Light2D l in semua)
            {
                if (l.lightType == Light2D.LightType.Global) DaftarkanLampu(l);
            }
        }

        if (daftarLampu.Count == 0)
            Debug.LogWarning("SuasanaHangat: Global Light 2D tidak ditemukan. Yang aktif hanya haze, tepi hangat & kilau. Tarik lampunya ke field 'Lampu Global' kalau mau.");

        BuatKanvas();

        haze = BuatRaw("HazeHangat", null, warnaHaze);
        vinyet = BuatRaw("TepiHangat", texVinyet, warnaVinyet);

        for (int i = 0; i < jumlahKilau; i++) TambahKilau();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;

        // Kembalikan cahaya ke kondisi asli
        for (int i = 0; i < daftarLampu.Count; i++)
        {
            if (daftarLampu[i] == null) continue;
            daftarLampu[i].color = warnaAsli[i];
            daftarLampu[i].intensity = intensitasAsli[i];
        }

        if (texVinyet != null) Destroy(texVinyet);
        if (texKilau != null) Destroy(texKilau);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float t = Time.time;

        waktuMasuk += dt;
        float masuk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(waktuMasuk / Mathf.Max(0.01f, durasiMasuk)));
        kilauSesaat = Mathf.MoveTowards(kilauSesaat, 0f, dt / Mathf.Max(0.01f, durasiKilau));

        float napas = Mathf.Sin(t * kecepatanNapas);

        // --- 1. Cahaya global: menghangat, bernapas, menyala sesaat saat meriam ---
        float geser = Mathf.Clamp01(kekuatanWarna * masuk + kilauSesaat * 0.12f);
        float tambah = (tambahTerang + napas * napasCahaya) * masuk + kilauSesaat * 0.08f;
        for (int i = 0; i < daftarLampu.Count; i++)
        {
            if (daftarLampu[i] == null) continue;
            daftarLampu[i].color = Color.Lerp(warnaAsli[i], warnaCahaya, geser);
            daftarLampu[i].intensity = intensitasAsli[i] * (1f + tambah);
        }

        // --- 2 & 3. Haze + tepi hangat ---
        Warnai(haze, warnaHaze, warnaHaze.a * (1f + napas * 0.15f) * masuk);
        Warnai(vinyet, warnaVinyet, warnaVinyet.a * (1f + napas * 0.08f + kilauSesaat * 0.2f) * masuk);

        // --- 4. Kilau emas: naik pelan, goyang, berkelip ---
        Rect rect = area.rect;
        for (int i = 0; i < daftarKilau.Count; i++)
        {
            KilauRuntime k = daftarKilau[i];

            k.y += k.kecepatan * dt;
            if (k.y > 1.05f)
            {
                k.y = -0.05f;
                k.x = Random.value;
            }

            float xGoyang = k.x + Mathf.Sin(t * k.goyang + k.fase) * 0.02f;
            k.rt.anchoredPosition = new Vector2((xGoyang - 0.5f) * rect.width, (k.y - 0.5f) * rect.height);

            float kelip = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(t * k.kedip + k.fase));
            float tepi = Mathf.Clamp01(Mathf.Min(k.y, 1f - k.y) * 8f);     // memudar di tepi atas & bawah
            Warnai(k.img, warnaKilau, warnaKilau.a * kelip * tepi * masuk * (1f + kilauSesaat * 0.6f));
        }
    }

    // ================== PEMBUAT LAYER ==================

    void DaftarkanLampu(Light2D l)
    {
        daftarLampu.Add(l);
        warnaAsli.Add(l.color);
        intensitasAsli.Add(l.intensity);
    }

    void BuatKanvas()
    {
        GameObject kanvasObj = new GameObject("KanvasHangat", typeof(RectTransform));
        kanvasObj.transform.SetParent(transform, false);

        Canvas kanvas = kanvasObj.AddComponent<Canvas>();
        kanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        kanvas.sortingOrder = -2;       // di bawah confetti (-1) & UI game, tidak menghalangi klik

        CanvasScaler skala = kanvasObj.AddComponent<CanvasScaler>();
        skala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        skala.referenceResolution = new Vector2(1920f, 1080f);
        skala.matchWidthOrHeight = 0.5f;

        area = (RectTransform)kanvasObj.transform;

        texVinyet = BuatTeksturVinyet(128);
        texKilau = BuatTeksturKilau(32);

        Canvas.ForceUpdateCanvases();
    }

    RawImage BuatRaw(string nama, Texture tekstur, Color warna)
    {
        GameObject go = new GameObject(nama, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(area, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;

        RawImage raw = go.GetComponent<RawImage>();
        raw.texture = tekstur;          // null = kotak polos putih (dipakai untuk haze)
        raw.color = new Color(warna.r, warna.g, warna.b, 0f);
        raw.raycastTarget = false;
        return raw;
    }

    void TambahKilau()
    {
        RawImage img = BuatRaw("Kilau", texKilau, warnaKilau);
        RectTransform rt = img.rectTransform;

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        float ukuran = Random.Range(ukuranKilau.x, ukuranKilau.y);
        rt.sizeDelta = new Vector2(ukuran, ukuran);

        KilauRuntime k = new KilauRuntime();
        k.rt = rt;
        k.img = img;
        k.x = Random.value;
        k.y = Random.value;
        k.kecepatan = Random.Range(kecepatanNaik.x, kecepatanNaik.y);
        k.goyang = Random.Range(0.4f, 1.1f);
        k.fase = Random.value * 6.2832f;
        k.kedip = Random.Range(0.8f, 2f);
        daftarKilau.Add(k);
    }

    void Warnai(RawImage r, Color c, float alpha)
    {
        if (r == null) return;
        c.a = Mathf.Clamp01(alpha);
        r.color = c;
    }

    // ================== PEMBUAT TEKSTUR ==================

    // Tengah transparan, tepi menghangat halus
    Texture2D BuatTeksturVinyet(int ukuran)
    {
        Texture2D tex = new Texture2D(ukuran, ukuran, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[ukuran * ukuran];
        for (int y = 0; y < ukuran; y++)
        {
            for (int x = 0; x < ukuran; x++)
            {
                float dx = (x + 0.5f) / ukuran - 0.5f;
                float dy = (y + 0.5f) / ukuran - 0.5f;
                float jarak = Mathf.Sqrt(dx * dx + dy * dy) / 0.7071f;   // 0 di tengah, 1 di sudut
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(vinyetMulai, vinyetAkhir, jarak));
                px[y * ukuran + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // Titik cahaya lembut
    Texture2D BuatTeksturKilau(int ukuran)
    {
        Texture2D tex = new Texture2D(ukuran, ukuran, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[ukuran * ukuran];
        for (int y = 0; y < ukuran; y++)
        {
            for (int x = 0; x < ukuran; x++)
            {
                float dx = (x + 0.5f) / ukuran - 0.5f;
                float dy = (y + 0.5f) / ukuran - 0.5f;
                float jarak = Mathf.Sqrt(dx * dx + dy * dy) * 2f;   // 0 di tengah, 1 di tepi lingkaran
                float a = Mathf.Clamp01(1f - jarak);
                a *= a;
                px[y * ukuran + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
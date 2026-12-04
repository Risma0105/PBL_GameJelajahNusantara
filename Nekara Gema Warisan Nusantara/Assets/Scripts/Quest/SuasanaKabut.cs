using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

// Suasana suram + kabut untuk scene kuis Kabut Memori.
// Semua tekstur (noise kabut, vinyet, debu) digenerate lewat kode, jadi TIDAK butuh aset tambahan.
//
// Cara pakai: tambahkan script ini ke objek yang SAMA dengan MemoryFogQuiz (biasanya "Quest"), lalu Play.
// Layer kabut dibuat otomatis sebagai anak "Quest":
//   - Suasana_Belakang : gelap + kabut tebal + vinyet (di bawah semua UI, menutupi dunia game)
//   - Suasana_Depan    : kabut tipis + debu melayang (tepat di atas "Musuh", di bawah kotak soal / HP / tombol)
// Semua layer raycastTarget = false, jadi tombol jawaban tetap bisa diklik.
public class SuasanaKabut : MonoBehaviour
{
    public static SuasanaKabut Instance { get; private set; }

    [System.Serializable]
    public class LapisKabut
    {
        public string nama = "Kabut";
        [Tooltip("Centang = kabut lewat DI DEPAN musuh. Kosong = di belakang musuh")]
        public bool didepan = false;
        [Tooltip("Pilih pola noise: 0 atau 1")]
        [Range(0, 1)] public int tekstur = 0;
        [Tooltip("Warna kabut. Alpha (A) = ketebalan")]
        public Color warna = new Color(0.5f, 0.45f, 0.68f, 0.3f);
        [Tooltip("Arah & kecepatan hanyut (satuan layar per detik). Contoh 0.02 = pelan")]
        public Vector2 arah = new Vector2(0.015f, 0.004f);
        [Tooltip("Makin besar = pola kabut makin kecil & rapat")]
        public Vector2 tiling = new Vector2(1.6f, 1f);
        [Tooltip("Seberapa kuat kabut menebal-menipis pelan. 0.25 = 25%")]
        public float napas = 0.25f;
        public float kecepatanNapas = 0.5f;
    }

    [Header("Tempat Efek")]
    [Tooltip("Objek 'Quest' (induk semua UI kuis). Kosongkan = otomatis pakai objek ini (kalau RectTransform) atau parent-nya")]
    public RectTransform wadah;
    [Tooltip("Nama anak di dalam wadah sebagai patokan: kabut 'depan' & debu ditaruh tepat di atasnya")]
    public string namaPatokanDepan = "Musuh";
    [Tooltip("Resolusi tekstur noise. 128 sudah cukup untuk kabut lembut")]
    public int resolusiTekstur = 128;

    [Header("Kegelapan (menutupi seluruh layar)")]
    public Color warnaGelap = new Color(0.04f, 0.02f, 0.10f, 0.50f);
    [Tooltip("Gelap-terang berkedip pelan acak (seperti lampu redup). 0 = tidak berkedip")]
    public float kedipGelap = 0.05f;
    public float kecepatanKedip = 1.2f;

    [Header("Vinyet (tepi layar menggelap)")]
    public Color warnaVinyet = new Color(0.02f, 0f, 0.06f, 0.90f);
    [Tooltip("Jarak dari tengah (0-1) saat tepi mulai menggelap")]
    [Range(0f, 1f)] public float vinyetMulai = 0.35f;
    [Range(0f, 1.2f)] public float vinyetAkhir = 1.0f;

    [Header("Bahaya (HP Ujang tipis)")]
    [Tooltip("Vinyet berubah ke warna ini & berdenyut seperti detak jantung")]
    public Color warnaBahaya = new Color(0.30f, 0f, 0.04f, 1f);
    public float kecepatanDenyut = 4.5f;

    [Header("Lapisan Kabut")]
    public List<LapisKabut> lapisKabut = new List<LapisKabut>
    {
        new LapisKabut
        {
            nama = "Kabut Belakang Tebal", didepan = false, tekstur = 0,
            warna = new Color(0.45f, 0.40f, 0.62f, 0.40f),
            arah = new Vector2(0.012f, 0.003f), tiling = new Vector2(1.6f, 1.0f),
            napas = 0.25f, kecepatanNapas = 0.5f
        },
        new LapisKabut
        {
            nama = "Kabut Belakang Tipis", didepan = false, tekstur = 1,
            warna = new Color(0.55f, 0.50f, 0.72f, 0.28f),
            arah = new Vector2(-0.020f, 0.006f), tiling = new Vector2(2.4f, 1.5f),
            napas = 0.30f, kecepatanNapas = 0.8f
        },
        new LapisKabut
        {
            nama = "Kabut Depan", didepan = true, tekstur = 0,
            warna = new Color(0.62f, 0.58f, 0.80f, 0.16f),
            arah = new Vector2(0.030f, -0.004f), tiling = new Vector2(1.2f, 0.8f),
            napas = 0.35f, kecepatanNapas = 0.65f
        },
    };

    [Header("Debu / Abu Ingatan Melayang")]
    public int jumlahDebu = 28;
    public Color warnaDebu = new Color(0.82f, 0.76f, 1f, 0.55f);
    [Tooltip("Ukuran titik debu (pixel): min, maks")]
    public Vector2 ukuranDebu = new Vector2(4f, 12f);
    [Tooltip("Kecepatan naik (satuan layar per detik): min, maks")]
    public Vector2 kecepatanNaikDebu = new Vector2(0.01f, 0.04f);

    [Header("Efek Kejut (dipanggil saat Ujang kena damage)")]
    public float durasiKejut = 0.6f;

    // ---------- data runtime ----------
    class LapisRuntime
    {
        public LapisKabut data;
        public RawImage img;
        public Vector2 offset;
        public float fase;
    }

    class DebuRuntime
    {
        public RectTransform rt;
        public RawImage img;
        public float x, y, kecepatan, goyang, fase, kedip;
    }

    readonly List<LapisRuntime> lapis = new List<LapisRuntime>();
    readonly List<DebuRuntime> debu = new List<DebuRuntime>();

    RectTransform rootBelakang;
    RectTransform rootDepan;
    RawImage gelap;
    RawImage vinyet;
    Texture2D texA, texB, texVinyet, texDebu;
    bool siap = false;

    float intensitasTampil = 1f;
    float intensitasTarget = 1f;
    float lajuIntensitas = 1f;
    float bahayaTampil = 0f;
    float bahayaTarget = 0f;
    float kejut = 0f;

    // ================== API (dipanggil dari MemoryFogQuiz) ==================

    // 1 = normal, 0 = kabut hilang, >1 = lebih pekat
    public void SetIntensitas(float nilai, float durasi = 1.5f)
    {
        intensitasTarget = Mathf.Clamp(nilai, 0f, 2f);
        lajuIntensitas = Mathf.Max(0.05f, Mathf.Abs(intensitasTarget - intensitasTampil)) / Mathf.Max(0.05f, durasi);
    }

    // Kabut memudar sampai hilang (dipakai saat menang)
    public void Sirna(float durasi = 2.5f)
    {
        SetBahaya(0f);
        SetIntensitas(0f, durasi);
    }

    // 0..1 : makin besar makin merah & berdenyut (dipakai saat HP Ujang tipis)
    public void SetBahaya(float nilai)
    {
        bahayaTarget = Mathf.Clamp01(nilai);
    }

    // Kabut & kegelapan sempat pekat sekejap lalu kembali normal
    public void Kejut()
    {
        kejut = 1f;
    }

    // ================== SIKLUS HIDUP ==================

    void Awake()
    {
        Instance = this;
    }

    void OnEnable()
    {
        if (rootBelakang != null) rootBelakang.gameObject.SetActive(true);
        if (rootDepan != null) rootDepan.gameObject.SetActive(true);
    }

    void OnDisable()
    {
        // Kalau script ini dimatikan (mis. kuis dinonaktifkan), layer kabut ikut disembunyikan
        if (rootBelakang != null) rootBelakang.gameObject.SetActive(false);
        if (rootDepan != null) rootDepan.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (texA != null) Destroy(texA);
        if (texB != null) Destroy(texB);
        if (texVinyet != null) Destroy(texVinyet);
        if (texDebu != null) Destroy(texDebu);
    }

    void Start()
    {
        if (wadah == null)
        {
            wadah = transform as RectTransform;
            if (wadah == null) wadah = transform.parent as RectTransform;
        }
        if (wadah == null)
        {
            Debug.LogError("SuasanaKabut: 'Wadah' belum diisi. Tarik objek Quest ke field Wadah di Inspector.");
            enabled = false;
            return;
        }

        // --- Tekstur (digenerate sekali di awal) ---
        int res = Mathf.Max(32, resolusiTekstur);
        texA = BuatTeksturKabut(res, 3.1f, 3f, 4);
        texB = BuatTeksturKabut(res, 47.7f, 4f, 4);
        texVinyet = BuatTeksturVinyet(128);
        texDebu = BuatTeksturDebu(32);

        // --- Layer BELAKANG: di paling bawah Quest (di atas dunia game, di bawah semua UI) ---
        rootBelakang = BuatRoot("Suasana_Belakang");
        rootBelakang.SetAsFirstSibling();

        gelap = BuatRaw(rootBelakang, "Gelap", null, warnaGelap);

        for (int i = 0; i < lapisKabut.Count; i++)
        {
            if (!lapisKabut[i].didepan) TambahLapis(lapisKabut[i], rootBelakang);
        }

        vinyet = BuatRaw(rootBelakang, "Vinyet", texVinyet, warnaVinyet);

        // --- Layer DEPAN: tepat di atas "Musuh", tetap di bawah kotak soal, HP, tombol & cutscene ---
        Transform patokan = wadah.Find(namaPatokanDepan);
        rootDepan = BuatRoot("Suasana_Depan");
        int indexDepan = patokan != null ? patokan.GetSiblingIndex() + 1 : 1;
        rootDepan.SetSiblingIndex(indexDepan);

        for (int i = 0; i < lapisKabut.Count; i++)
        {
            if (lapisKabut[i].didepan) TambahLapis(lapisKabut[i], rootDepan);
        }

        for (int i = 0; i < jumlahDebu; i++) TambahDebu(rootDepan);

        siap = true;
    }

    void Update()
    {
        if (!siap) return;

        float dt = Time.deltaTime;
        float t = Time.time;

        intensitasTampil = Mathf.MoveTowards(intensitasTampil, intensitasTarget, lajuIntensitas * dt);
        bahayaTampil = Mathf.MoveTowards(bahayaTampil, bahayaTarget, dt * 1.5f);
        kejut = Mathf.MoveTowards(kejut, 0f, dt / Mathf.Max(0.01f, durasiKejut));

        float k = intensitasTampil;
        float boost = 1f + kejut * 0.6f;

        // --- Gelap: redup, berkedip pelan acak ---
        float kedip = (Mathf.PerlinNoise(t * kecepatanKedip, 7.3f) - 0.5f) * 2f * kedipGelap;
        Warnai(gelap, warnaGelap, (warnaGelap.a + kedip) * k * boost);

        // --- Vinyet: makin merah & berdenyut saat HP Ujang tipis ---
        float denyut = 1f + bahayaTampil * 0.3f * Mathf.Sin(t * kecepatanDenyut);
        Color warnaV = Color.Lerp(warnaVinyet, warnaBahaya, bahayaTampil);
        float kuatV = Mathf.Max(k, bahayaTampil * 0.9f);
        Warnai(vinyet, warnaV, warnaVinyet.a * kuatV * denyut * (1f + kejut * 0.4f));

        // --- Kabut: hanyut + menebal-menipis ---
        for (int i = 0; i < lapis.Count; i++)
        {
            LapisRuntime l = lapis[i];

            l.offset += l.data.arah * dt;
            l.offset.x -= Mathf.Floor(l.offset.x);
            l.offset.y -= Mathf.Floor(l.offset.y);
            l.img.uvRect = new Rect(l.offset.x, l.offset.y, l.data.tiling.x, l.data.tiling.y);

            float napas = 1f + Mathf.Sin(t * l.data.kecepatanNapas + l.fase) * l.data.napas;
            Warnai(l.img, l.data.warna, l.data.warna.a * napas * k * boost);
        }

        // --- Debu melayang naik sambil goyang & berkelip ---
        Rect area = wadah.rect;
        for (int i = 0; i < debu.Count; i++)
        {
            DebuRuntime d = debu[i];

            d.y += d.kecepatan * dt;
            if (d.y > 1.05f)
            {
                d.y = -0.05f;
                d.x = Random.value;
            }

            float xGoyang = d.x + Mathf.Sin(t * d.goyang + d.fase) * 0.015f;
            d.rt.anchoredPosition = new Vector2((xGoyang - 0.5f) * area.width, (d.y - 0.5f) * area.height);

            float kelip = 0.5f + 0.5f * Mathf.Sin(t * d.kedip + d.fase);
            float tepi = Mathf.Clamp01(Mathf.Min(d.y, 1f - d.y) * 8f);   // memudar di tepi atas & bawah
            Warnai(d.img, warnaDebu, warnaDebu.a * kelip * tepi * k);
        }
    }

    // ================== PEMBUAT LAYER ==================

    RectTransform BuatRoot(string nama)
    {
        GameObject go = new GameObject(nama, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(wadah, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
        return rt;
    }

    RawImage BuatRaw(RectTransform induk, string nama, Texture tekstur, Color warna)
    {
        GameObject go = new GameObject(nama, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(induk, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;

        RawImage raw = go.GetComponent<RawImage>();
        raw.texture = tekstur;          // null = kotak polos putih (dipakai untuk layer gelap)
        raw.color = new Color(warna.r, warna.g, warna.b, 0f);
        raw.raycastTarget = false;      // jangan menghalangi klik tombol jawaban
        return raw;
    }

    void TambahLapis(LapisKabut data, RectTransform induk)
    {
        Texture tex = data.tekstur == 0 ? (Texture)texA : (Texture)texB;
        RawImage img = BuatRaw(induk, data.nama, tex, data.warna);

        LapisRuntime l = new LapisRuntime();
        l.data = data;
        l.img = img;
        l.offset = new Vector2(Random.value, Random.value);
        l.fase = Random.value * 6.2832f;
        lapis.Add(l);
    }

    void TambahDebu(RectTransform induk)
    {
        RawImage img = BuatRaw(induk, "Debu", texDebu, warnaDebu);
        RectTransform rt = img.rectTransform;

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        float ukuran = Random.Range(ukuranDebu.x, ukuranDebu.y);
        rt.sizeDelta = new Vector2(ukuran, ukuran);

        DebuRuntime d = new DebuRuntime();
        d.rt = rt;
        d.img = img;
        d.x = Random.value;
        d.y = Random.value;
        d.kecepatan = Random.Range(kecepatanNaikDebu.x, kecepatanNaikDebu.y);
        d.goyang = Random.Range(0.4f, 1.2f);
        d.fase = Random.value * 6.2832f;
        d.kedip = Random.Range(0.8f, 2.2f);
        debu.Add(d);
    }

    void Warnai(RawImage r, Color c, float alpha)
    {
        if (r == null) return;
        c.a = Mathf.Clamp01(alpha);
        r.color = c;
    }

    // ================== PEMBUAT TEKSTUR ==================

    // Noise kabut yang bisa diulang mulus (tileable), beberapa lapis detail ("oktaf")
    Texture2D BuatTeksturKabut(int ukuran, float seed, float frekuensi, int oktaf)
    {
        Texture2D tex = new Texture2D(ukuran, ukuran, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] px = new Color32[ukuran * ukuran];
        for (int y = 0; y < ukuran; y++)
        {
            for (int x = 0; x < ukuran; x++)
            {
                float u = x / (float)ukuran;
                float v = y / (float)ukuran;

                float n = 0f, amp = 1f, total = 0f, f = frekuensi;
                for (int o = 0; o < oktaf; o++)
                {
                    n += NoiseUlang(u, v, f, seed + o * 17.3f) * amp;
                    total += amp;
                    amp *= 0.5f;
                    f *= 2f;
                }
                n /= total;

                // Tajamkan kontras supaya ada gumpalan tebal & celah tipis
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.72f, n));
                px[y * ukuran + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // Perlin noise yang sisi kiri-kanan & atas-bawahnya menyambung (teknik blend 4 sampel)
    float NoiseUlang(float u, float v, float frek, float seed)
    {
        const float geser = 100f;   // supaya koordinat Perlin selalu positif
        float a = Mathf.PerlinNoise(seed + geser + u * frek,        seed + geser + v * frek);
        float b = Mathf.PerlinNoise(seed + geser + (u - 1f) * frek, seed + geser + v * frek);
        float c = Mathf.PerlinNoise(seed + geser + (u - 1f) * frek, seed + geser + (v - 1f) * frek);
        float d = Mathf.PerlinNoise(seed + geser + u * frek,        seed + geser + (v - 1f) * frek);
        return a * (1f - u) * (1f - v) + b * u * (1f - v) + c * u * v + d * (1f - u) * v;
    }

    // Tengah transparan, tepi (sudut) menggelap halus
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

    // Titik cahaya lembut untuk debu
    Texture2D BuatTeksturDebu(int ukuran)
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
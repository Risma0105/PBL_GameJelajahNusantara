using UnityEngine;
using UnityEngine.UI;
using TMPro;

// UI progres "Mengambil 1/3..." yang naik dari bawah layar saat pemain menebang / mengambil bahan,
// lalu turun dan hilang sendiri kalau pemain berhenti. Cuma teks dengan titik-titik beranimasi.
//
// TIDAK PERLU setup di scene: ProgresAmbilUI.Instance membuat UI-nya sendiri saat pertama dipakai.
//
// Cara pakai dari script lain:
//   ProgresAmbilUI.Instance.Tampilkan(sekarang, total);                       // teks default: "Mengambil 1/3..."
//   ProgresAmbilUI.Instance.Tampilkan(sekarang, total, "Mengambil kulit");    // teks beda per objek: "Mengambil kulit 1/3..."
//   ProgresAmbilUI.Instance.Selesai();                                         // "Berhasil diambil!"
//   ProgresAmbilUI.Instance.Selesai("Kulit berhasil diambil!");                // pesan sukses beda per objek
//   ProgresAmbilUI.Instance.Sembunyikan();
public class ProgresAmbilUI : MonoBehaviour
{
    static ProgresAmbilUI instance;

    public static ProgresAmbilUI Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<ProgresAmbilUI>();
                if (instance == null)
                    instance = new GameObject("ProgresAmbilUI").AddComponent<ProgresAmbilUI>();
            }
            return instance;
        }
    }

    [Header("Teks")]
    [Tooltip("Dipakai kalau Tampilkan() dipanggil tanpa nama aksi. {0} = hit sekarang, {1} = total hit.")]
    public string formatTeks = "Mengambil {0}/{1}";
    public string teksSelesai = "Berhasil diambil!";
    [Tooltip("Font TMP pixel game. Kosong = font default TMP.")]
    public TMP_FontAsset font;
    public float ukuranFont = 30f;
    public Color warnaTeks = Color.white;
    [Tooltip("Outline tipis biar teks tetap kebaca tanpa background.")]
    public float tebalOutline = 0.25f;
    public Color warnaOutline = Color.black;

    [Header("Titik Animasi")]
    public int jumlahTitik = 3;
    [Tooltip("Berapa kali titik bertambah per detik.")]
    public float kecepatanTitik = 3f;

    [Header("Posisi & Animasi")]
    public Vector2 ukuranPanel = new Vector2(420f, 60f);
    [Tooltip("Jarak tepi bawah teks dari bawah layar saat tampil penuh (satuan referensi 1920x1080).")]
    public float jarakDariBawah = 150f;
    [Tooltip("Seberapa jauh teks turun saat menghilang.")]
    public float jarakGeser = 90f;
    public float durasiMuncul = 0.25f;
    public float durasiHilang = 0.35f;
    [Tooltip("Detik tanpa hit baru sebelum teks turun dan hilang.")]
    public float waktuTungguHilang = 1.2f;
    [Tooltip("Detik teks tetap tampil setelah Selesai() dipanggil.")]
    public float waktuTungguSelesai = 0.9f;

    private RectTransform panelRect;
    private CanvasGroup group;
    private TextMeshProUGUI teks;

    private float tampil;      // 0 = tersembunyi, 1 = tampil penuh
    private float target;      // yang dituju: 0 atau 1
    private float waktuAksiTerakhir;
    private float durasiTunggu;

    private string teksDasar = "";
    private bool animasiTitik;
    private int titikTerakhir = -1;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        Bangun();
        TerapkanPosisi();
    }

    void Update()
    {
        // Pemain berhenti (tidak ada hit baru) -> mulai turun
        if (target > 0f && Time.unscaledTime - waktuAksiTerakhir > durasiTunggu)
            target = 0f;

        float durasi = target > 0f ? durasiMuncul : durasiHilang;
        tampil = Mathf.MoveTowards(tampil, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, durasi));

        // Animasi titik: 0 -> 1 -> 2 -> 3 titik, lalu ulang
        if (animasiTitik && tampil > 0f)
        {
            int n = (int)(Time.unscaledTime * Mathf.Max(0.1f, kecepatanTitik)) % (jumlahTitik + 1);
            if (n != titikTerakhir)
            {
                titikTerakhir = n;
                PerbaruiTeks(n);
            }
        }

        TerapkanPosisi();
    }

    // =====================================
    // API
    // =====================================

    // aksi (opsional): nama aksi yang ditampilkan, contoh "Mengambil kulit".
    // Kosong = pakai formatTeks bawaan ("Mengambil {0}/{1}").
    public void Tampilkan(int sekarang, int total, string aksi = null)
    {
        total = Mathf.Max(1, total);
        sekarang = Mathf.Clamp(sekarang, 0, total);

        if (string.IsNullOrEmpty(aksi))
            teksDasar = string.Format(formatTeks, sekarang, total);
        else
            teksDasar = aksi + " " + sekarang + "/" + total;

        animasiTitik = true;
        titikTerakhir = -1;
        PerbaruiTeks(0);

        MulaiTunggu(waktuTungguHilang);
        target = 1f;
    }

    public void Selesai(string pesan = null)
    {
        animasiTitik = false;
        teks.text = string.IsNullOrEmpty(pesan) ? teksSelesai : pesan;

        MulaiTunggu(waktuTungguSelesai);
        target = 1f;
    }

    public void Sembunyikan()
    {
        target = 0f;
    }

    // =====================================
    // INTERNAL
    // =====================================

    void MulaiTunggu(float detik)
    {
        waktuAksiTerakhir = Time.unscaledTime;
        durasiTunggu = detik;
    }

    // Titik yang belum "muncul" dibuat transparan (bukan dihapus),
    // jadi lebar teks tetap dan tulisan nggak goyang-goyang di tengah.
    void PerbaruiTeks(int titikTampil)
    {
        string terlihat = new string('.', titikTampil);
        string tersembunyi = new string('.', Mathf.Max(0, jumlahTitik - titikTampil));
        teks.text = teksDasar + " " + terlihat + "<alpha=#00>" + tersembunyi;
    }

    void TerapkanPosisi()
    {
        float e = tampil * tampil * (3f - 2f * tampil); // smoothstep

        group.alpha = e;
        panelRect.anchoredPosition = new Vector2(
            0f,
            Mathf.Lerp(jarakDariBawah - jarakGeser, jarakDariBawah, e));
    }

    void Bangun()
    {
        // Canvas layar penuh. Tanpa GraphicRaycaster, jadi tidak memblok klik ke game.
        GameObject cv = new GameObject("ProgresAmbilCanvas");
        cv.transform.SetParent(transform, false);

        Canvas canvas = cv.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = cv.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // Wadah teks (tengah bawah), tanpa background
        GameObject p = new GameObject("Panel", typeof(RectTransform));
        p.transform.SetParent(cv.transform, false);

        panelRect = p.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.sizeDelta = ukuranPanel;

        group = p.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // Teks
        GameObject t = new GameObject("Teks", typeof(RectTransform));
        t.transform.SetParent(p.transform, false);

        RectTransform tr = t.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = Vector2.zero;
        tr.offsetMax = Vector2.zero;

        teks = t.AddComponent<TextMeshProUGUI>();
        teks.alignment = TextAlignmentOptions.Center;
        teks.fontSize = ukuranFont;
        teks.color = warnaTeks;
        teks.raycastTarget = false;
        teks.richText = true;
        teks.textWrappingMode = TextWrappingModes.NoWrap;
        if (font != null) teks.font = font;

        teks.outlineWidth = tebalOutline;
        teks.outlineColor = warnaOutline;
    }
}
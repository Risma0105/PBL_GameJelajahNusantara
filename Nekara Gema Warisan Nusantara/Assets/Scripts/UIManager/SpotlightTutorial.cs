using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum PosisiKartu { Otomatis, Atas, Bawah, Kiri, Kanan, Tengah }

[Serializable]
public class LangkahSpotlight
{
    public string judul;
    [TextArea(2, 5)] public string isi;

    [Tooltip("Objek UI yang disorot (tarik dari Hierarchy). Kosong = kartu di tengah layar tanpa sorotan.")]
    public RectTransform sasaran;

    [Tooltip("Gambar yang tampil di kartu, mis. sprite WASD/panah. Kosong = tidak ada.")]
    public Sprite ikon;

    [Tooltip("Teks tombol keyboard yang tampil sebagai keycap di kartu, mis. E. Kosong = tidak ada. Dipakai kalau 'Ikon' kosong.")]
    public string teksTombol;

    [Tooltip("Otomatis = kartu memilih sisi yang paling lega di sekitar objek yang disorot.")]
    public PosisiKartu posisiKartu = PosisiKartu.Otomatis;
}

/// Tutorial "sorot": layar menggelap, satu elemen UI diberi lubang + glow berdenyut, kartu penjelasan muncul di dekatnya.
/// Klik di mana saja = lanjut. Tombol "Lewati" = tutup semua.
/// Semua tampilan (gelap, glow, kartu, tombol) dibuat lewat kode, tidak perlu aset.
///
/// Pasang di GameObject kosong di scene (main menu / museum), isi daftar 'Langkah', tarik objek UI ke 'Sasaran'.
public class SpotlightTutorial : MonoBehaviour
{
    public static bool SedangAktif { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatik() { SedangAktif = false; }

    [Header("Umum")]
    [Tooltip("ID unik tutorial ini (mis. menu, museum). Dipakai untuk mencatat bahwa tutorial sudah pernah dilihat.")]
    public string idTutorial = "museum";
    public bool mulaiOtomatis = true;
    [Tooltip("Jeda sebelum tutorial mulai (detik), supaya fade masuk scene selesai dulu.")]
    public float tundaMulai = 1.5f;
    [Tooltip("Centang = waktu game berhenti selama tutorial (jam & hari tidak jalan, pemain tidak bisa bergerak). Matikan di main menu.")]
    public bool bekukanGame = true;
    [Tooltip("Centang untuk testing: tutorial selalu muncul walau sudah pernah dilihat. MATIKAN sebelum build!")]
    public bool abaikanRiwayat = false;
    [Tooltip("Dipanggil setelah tutorial selesai atau dilewati.")]
    public UnityEvent saatSelesai;

    [Header("Langkah (urutan dari atas ke bawah)")]
    public List<LangkahSpotlight> langkah = new List<LangkahSpotlight>();

    [Header("Teks tombol")]
    public string teksLanjut = "Lanjut >>";
    public string teksMulai = "Mulai!";
    public string teksLewati = "Lewati tutorial";
    [Tooltip("'Lewati' sengaja dibuat kecil dan pucat supaya pemain lebih tertarik menekan 'Lanjut'. 2 = baru muncul mulai langkah ke-2 (kartu pertama selalu terbaca). 1 = selalu ada.")]
    [Min(1)] public int lewatiMulaiLangkah = 2;

    [Header("Tampilan")]
    [Tooltip("Font TMP untuk kartu. Kosong = otomatis memakai font guide / font UI di scene.")]
    public TMP_FontAsset font;
    public Color warnaGelap = new Color(0f, 0f, 0f, 0.78f);
    public Color warnaSorot = new Color32(255, 205, 60, 255);
    [Tooltip("Jarak lubang sorotan dari tepi objek (pixel referensi 1920x1080).")]
    public float paddingSorot = 14f;
    public float lebarKartu = 640f;
    public float ukuranJudul = 40f;
    public float ukuranIsi = 30f;
    public float ukuranKecil = 26f;
    [Tooltip("Ukuran tulisan 'Lewati tutorial'. Besarkan kalau terlalu kecil, tapi jangan melebihi ukuran tombol Lanjut.")]
    public float ukuranLewati = 32f;
    [Tooltip("Ketebalan garis bingkai sorot & kartu (pengali pixel art).")]
    public float skalaBingkai = 3f;
    public float durasiFade = 0.3f;
    [Tooltip("Di atas semua UI game, tapi di bawah layar hitam fade (32000).")]
    public int urutanCanvas = 31000;

    // ---------- state ----------
    bool aktif;
    bool sudahDijalankan;
    bool membeku;
    float timeScaleAsli = 1f;
    bool navigasiAsli = true;
    bool navigasiDiubah;

    readonly List<LangkahSpotlight> daftar = new List<LangkahSpotlight>();
    readonly List<UnityEngine.Object> objekDibuat = new List<UnityEngine.Object>();
    readonly Vector3[] sudut = new Vector3[4];

    bool lanjut, lewati;
    float waktuGanti, waktuStep;
    float alphaKonten;

    Vector2 holeCenter, holeSize;
    bool holeBaru;
    float glowAlpha;
    Vector2 kartuPos;
    bool kartuLangsung;

    // UI
    RectTransform akar, glowRt, kartuRt, barisIkon, lanjutRt;
    CanvasGroup grupKonten, grupKartu;
    RectTransform dimAtas, dimBawah, dimKiri, dimKanan;
    Image glowImg, imgIkon, keycap;
    TextMeshProUGUI txJudul, txIsi, txCounter, txLanjut, txKeycap, txLewati;
    Button btnLewati;

    string Kunci { get { return "spotlight_" + idTutorial; } }

    // =====================================
    // MULAI / SELESAI
    // =====================================

    void Start()
    {
        if (mulaiOtomatis) StartCoroutine(MulaiTertunda());
    }

    IEnumerator MulaiTertunda()
    {
        if (tundaMulai > 0f) yield return new WaitForSecondsRealtime(tundaMulai);
        Mulai();
    }

    /// Bisa dipanggil dari script lain / UnityEvent (mis. setelah dialog pembuka selesai).
    public void Mulai()
    {
        if (aktif || sudahDijalankan) return;
        if (!abaikanRiwayat && PlayerPrefs.GetInt(Kunci, 0) == 1)
        {
            Debug.Log("[Spotlight] '" + idTutorial + "' dilewati: sudah pernah dilihat. Centang 'Abaikan Riwayat' atau klik kanan komponen > 'Reset riwayat tutorial ini'.");
            return;
        }

        daftar.Clear();
        foreach (LangkahSpotlight l in langkah)
        {
            if (l == null) continue;
            if (l.sasaran != null && !l.sasaran.gameObject.activeInHierarchy)
            {
                Debug.LogWarning("[Spotlight] Sasaran '" + l.sasaran.name + "' tidak aktif di scene, langkah '" + l.judul + "' dilewati.");
                continue;
            }
            daftar.Add(l);
        }

        if (daftar.Count == 0)
        {
            Debug.LogWarning("[Spotlight] Daftar langkah kosong. Klik kanan komponen > 'Isi teks contoh' lalu tarik sasarannya.");
            return;
        }

        Debug.Log("[Spotlight] '" + idTutorial + "' mulai dengan " + daftar.Count + " langkah (dari " + langkah.Count + ").");

        sudahDijalankan = true;
        aktif = true;
        SedangAktif = true;

        BangunUI();

        if (bekukanGame)
        {
            timeScaleAsli = Time.timeScale > 0.01f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            membeku = true;
        }

        // Cegah Enter/Spasi/panah memicu tombol menu yang sedang terpilih (mis. Start) selama tutorial
        EventSystem es = EventSystem.current;
        if (es != null)
        {
            navigasiAsli = es.sendNavigationEvents;
            es.sendNavigationEvents = false;
            es.SetSelectedGameObject(null);
            navigasiDiubah = true;
        }

        StartCoroutine(Alur());
    }

    IEnumerator Alur()
    {
        // Tunggu canvas selesai dihitung ukurannya
        yield return null;
        while (akar != null && akar.rect.width < 1f) yield return null;

        int i = 0;
        holeBaru = true;
        alphaKonten = 0f;

        while (i < daftar.Count && !lewati)
        {
            TampilkanLangkah(i);
            lanjut = false;
            waktuGanti = Time.unscaledTime;

            while (!lanjut && !lewati)
            {
                alphaKonten = Mathf.MoveTowards(alphaKonten, 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, durasiFade));
                grupKonten.alpha = alphaKonten;
                Frame(daftar[i]);
                yield return null;
            }

            if (lewati) break;
            i++;
        }

        // Fade keluar
        while (alphaKonten > 0f)
        {
            alphaKonten = Mathf.MoveTowards(alphaKonten, 0f, Time.unscaledDeltaTime / 0.25f);
            grupKonten.alpha = alphaKonten;
            yield return null;
        }

        PlayerPrefs.SetInt(Kunci, 1);
        PlayerPrefs.Save();   // penting untuk build WebGL

        Bersihkan();
        if (saatSelesai != null) saatSelesai.Invoke();
    }

    void Bersihkan()
    {
        if (membeku)
        {
            Time.timeScale = timeScaleAsli;
            membeku = false;
        }

        if (navigasiDiubah)
        {
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = navigasiAsli;
            navigasiDiubah = false;
        }

        if (akar != null) Destroy(akar.gameObject);
        foreach (UnityEngine.Object o in objekDibuat)
            if (o != null) Destroy(o);
        objekDibuat.Clear();

        aktif = false;
        SedangAktif = false;
    }

    // Pindah scene di tengah tutorial: kembalikan waktu & event system (riwayat TIDAK dicatat)
    void OnDestroy()
    {
        if (aktif) Bersihkan();
    }

    void SaatKlikLayar()
    {
        if (Time.unscaledTime - waktuGanti < 0.25f) return;   // cegah klik ganda melompati langkah
        lanjut = true;
    }

    // =====================================
    // PER LANGKAH
    // =====================================

    void TampilkanLangkah(int i)
    {
        LangkahSpotlight l = daftar[i];
        bool terakhir = i == daftar.Count - 1;

        txJudul.text = l.judul;
        txJudul.gameObject.SetActive(!string.IsNullOrEmpty(l.judul));
        txIsi.text = l.isi;
        txCounter.text = (i + 1) + " / " + daftar.Count;
        txLanjut.text = terakhir ? teksMulai : teksLanjut;
        btnLewati.gameObject.SetActive(!terakhir && (i + 1) >= lewatiMulaiLangkah);

        bool adaIkon = l.ikon != null;
        bool adaTombol = !adaIkon && !string.IsNullOrEmpty(l.teksTombol);

        barisIkon.gameObject.SetActive(adaIkon || adaTombol);
        imgIkon.gameObject.SetActive(adaIkon);
        keycap.gameObject.SetActive(adaTombol);

        if (adaIkon)
        {
            imgIkon.sprite = l.ikon;
            Vector2 s = l.ikon.rect.size;
            float h = 100f;
            float w = h * s.x / Mathf.Max(1f, s.y);
            float wMaks = lebarKartu - 80f;
            if (w > wMaks) { w = wMaks; h = w * s.y / Mathf.Max(1f, s.x); }
            imgIkon.rectTransform.sizeDelta = new Vector2(w, h);
        }
        if (adaTombol) txKeycap.text = l.teksTombol;

        waktuStep = Time.unscaledTime;
        grupKartu.alpha = 0f;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(kartuRt);

        if (i == 0) kartuLangsung = true;
    }

    void Frame(LangkahSpotlight l)
    {
        float dt = Time.unscaledDeltaTime;

        // --- lubang sorotan (mengikuti objek, bergeser halus antar langkah) ---
        Rect r;
        bool ada = HitungRect(l.sasaran, out r);
        Vector2 tc = ada ? r.center : Vector2.zero;
        Vector2 ts = ada ? r.size + Vector2.one * paddingSorot * 2f : Vector2.zero;

        if (holeBaru)
        {
            holeCenter = tc;
            holeSize = Vector2.zero;
            holeBaru = false;
        }

        float k = 1f - Mathf.Exp(-14f * dt);
        holeCenter = Vector2.Lerp(holeCenter, tc, k);
        holeSize = Vector2.Lerp(holeSize, ts, k);
        TerapkanDim();

        // --- bingkai glow berdenyut ---
        float tebal = 4f * skalaBingkai;
        float denyut = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.5f);
        glowAlpha = Mathf.MoveTowards(glowAlpha, ada ? 1f : 0f, dt * 5f);

        bool tampilGlow = glowAlpha > 0.01f && holeSize.x > 4f && holeSize.y > 4f;
        glowRt.gameObject.SetActive(tampilGlow);
        if (tampilGlow)
        {
            glowRt.anchoredPosition = holeCenter;
            glowRt.sizeDelta = holeSize + Vector2.one * (tebal * 2f + denyut * 10f);
            Color c = warnaSorot;
            c.a = glowAlpha * (0.72f + 0.28f * denyut);
            glowImg.color = c;
        }

        // --- kartu ---
        Rect sasaranRect = Rect.MinMaxRect(tc.x - ts.x * 0.5f - tebal, tc.y - ts.y * 0.5f - tebal,
                                           tc.x + ts.x * 0.5f + tebal, tc.y + ts.y * 0.5f + tebal);
        PosisikanKartu(l, ada, sasaranRect, dt);

        grupKartu.alpha = Mathf.Clamp01((Time.unscaledTime - waktuStep) / 0.2f);
        // Tombol Lanjut berdenyut pelan: dialah yang harus paling menarik perhatian
        lanjutRt.localScale = Vector3.one * (1f + 0.04f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f)));
    }

    void TerapkanDim()
    {
        float hw = akar.rect.width * 0.5f;
        float hh = akar.rect.height * 0.5f;

        float x0 = Mathf.Clamp(holeCenter.x - holeSize.x * 0.5f, -hw, hw);
        float x1 = Mathf.Clamp(holeCenter.x + holeSize.x * 0.5f, -hw, hw);
        float y0 = Mathf.Clamp(holeCenter.y - holeSize.y * 0.5f, -hh, hh);
        float y1 = Mathf.Clamp(holeCenter.y + holeSize.y * 0.5f, -hh, hh);

        AturRect(dimAtas, -hw, y1, hw, hh);
        AturRect(dimBawah, -hw, -hh, hw, y0);
        AturRect(dimKiri, -hw, y0, x0, y1);
        AturRect(dimKanan, x1, y0, hw, y1);
    }

    static void AturRect(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x0, y0);
        rt.sizeDelta = new Vector2(Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
    }

    void PosisikanKartu(LangkahSpotlight l, bool ada, Rect H, float dt)
    {
        float hw = akar.rect.width * 0.5f;
        float hh = akar.rect.height * 0.5f;
        Vector2 u = kartuRt.rect.size;
        const float m = 32f;

        Vector2 target = Vector2.zero;
        if (ada && l.posisiKartu != PosisiKartu.Tengah)
        {
            PosisiKartu p = l.posisiKartu;
            if (p == PosisiKartu.Otomatis) p = PilihSisi(H, u, hw, hh, m);

            switch (p)
            {
                case PosisiKartu.Bawah: target = new Vector2(H.center.x, H.yMin - m - u.y * 0.5f); break;
                case PosisiKartu.Atas:  target = new Vector2(H.center.x, H.yMax + m + u.y * 0.5f); break;
                case PosisiKartu.Kanan: target = new Vector2(H.xMax + m + u.x * 0.5f, H.center.y); break;
                case PosisiKartu.Kiri:  target = new Vector2(H.xMin - m - u.x * 0.5f, H.center.y); break;
            }
        }

        float mx = Mathf.Max(0f, hw - u.x * 0.5f - 16f);
        float my = Mathf.Max(0f, hh - u.y * 0.5f - 16f);
        target.x = Mathf.Clamp(target.x, -mx, mx);
        target.y = Mathf.Clamp(target.y, -my, my);

        if (kartuLangsung)
        {
            kartuPos = target;
            kartuLangsung = false;
        }
        else
        {
            kartuPos = Vector2.Lerp(kartuPos, target, 1f - Mathf.Exp(-12f * dt));
        }
        kartuRt.anchoredPosition = kartuPos;
    }

    // Pilih sisi dengan ruang paling lega untuk kartu
    static PosisiKartu PilihSisi(Rect H, Vector2 u, float hw, float hh, float m)
    {
        float bawah = (H.yMin + hh) - (u.y + m * 2f);
        float atas = (hh - H.yMax) - (u.y + m * 2f);
        float kanan = (hw - H.xMax) - (u.x + m * 2f);
        float kiri = (H.xMin + hw) - (u.x + m * 2f);

        PosisiKartu t = PosisiKartu.Bawah;
        float terbaik = bawah;
        if (atas > terbaik) { t = PosisiKartu.Atas; terbaik = atas; }
        if (kanan > terbaik) { t = PosisiKartu.Kanan; terbaik = kanan; }
        if (kiri > terbaik) { t = PosisiKartu.Kiri; }
        return t;
    }

    // Persegi objek UI dalam koordinat canvas overlay milik tutorial ini (pusat layar = 0,0)
    bool HitungRect(RectTransform s, out Rect hasil)
    {
        hasil = default(Rect);
        if (s == null || !s.gameObject.activeInHierarchy) return false;

        s.GetWorldCorners(sudut);

        Camera cam = null;
        Canvas c = s.GetComponentInParent<Canvas>();
        if (c != null)
        {
            c = c.rootCanvas;
            if (c.renderMode != RenderMode.ScreenSpaceOverlay)
                cam = c.worldCamera != null ? c.worldCamera : Camera.main;
        }
        else cam = Camera.main;

        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, sudut[i]);
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(akar, sp, null, out lp)) continue;
            x0 = Mathf.Min(x0, lp.x); y0 = Mathf.Min(y0, lp.y);
            x1 = Mathf.Max(x1, lp.x); y1 = Mathf.Max(y1, lp.y);
        }

        if (x0 > x1 || y0 > y1) return false;
        hasil = Rect.MinMaxRect(x0, y0, x1, y1);
        return true;
    }

    // =====================================
    // MEMBANGUN UI (semua lewat kode)
    // =====================================

    void BangunUI()
    {
        GameObject go = new GameObject("Spotlight_Tutorial",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        akar = (RectTransform)go.transform;

        Canvas cv = go.GetComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = urutanCanvas;

        CanvasScaler cs = go.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0.5f;

        TMP_FontAsset f = CariFont();

        Sprite sprKartu = BuatPanel(new Color32(250, 240, 218, 255), new Color32(58, 34, 22, 255), new Color32(196, 148, 98, 255));
        Sprite sprUtama = BuatPanel(new Color32(255, 205, 60, 255), new Color32(58, 34, 22, 255), new Color32(255, 234, 160, 255));
        Sprite sprKeycap = BuatPanel(new Color32(58, 58, 74, 255), new Color32(20, 20, 28, 255), new Color32(160, 160, 184, 255));
        Sprite sprBingkai = BuatBingkai();

        Color tinta = new Color32(70, 42, 28, 255);

        // 1. Lapisan klik: menangkap SEMUA klik (juga di dalam lubang), jadi objek di bawahnya tidak ikut terklik
        RectTransform klikRt = BuatRect("Klik", akar);
        Regang(klikRt);
        Image klikImg = klikRt.gameObject.AddComponent<Image>();
        klikImg.color = new Color(0f, 0f, 0f, 0f);
        Button klikBtn = klikRt.gameObject.AddComponent<Button>();
        klikBtn.transition = Selectable.Transition.None;
        klikBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        klikBtn.onClick.AddListener(SaatKlikLayar);

        // 2. Konten (di-fade bersama)
        RectTransform kontenRt = BuatRect("Konten", akar);
        Regang(kontenRt);
        grupKonten = kontenRt.gameObject.AddComponent<CanvasGroup>();
        grupKonten.alpha = 0f;

        dimAtas = BuatDim("DimAtas", kontenRt);
        dimBawah = BuatDim("DimBawah", kontenRt);
        dimKiri = BuatDim("DimKiri", kontenRt);
        dimKanan = BuatDim("DimKanan", kontenRt);

        // 3. Bingkai glow
        glowRt = BuatRect("Sorot", kontenRt);
        glowImg = glowRt.gameObject.AddComponent<Image>();
        glowImg.sprite = sprBingkai;
        glowImg.type = Image.Type.Sliced;
        glowImg.fillCenter = false;
        glowImg.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.1f, skalaBingkai);
        glowImg.raycastTarget = false;

        // 4. Kartu penjelasan
        kartuRt = BuatRect("Kartu", kontenRt);
        kartuRt.sizeDelta = new Vector2(lebarKartu, 200f);
        grupKartu = kartuRt.gameObject.AddComponent<CanvasGroup>();
        Image kartuBg = kartuRt.gameObject.AddComponent<Image>();
        kartuBg.sprite = sprKartu;
        kartuBg.type = Image.Type.Sliced;
        kartuBg.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.1f, skalaBingkai);
        kartuBg.raycastTarget = false;   // klik pada kartu tetap diteruskan ke lapisan klik

        VerticalLayoutGroup vlg = kartuRt.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(34, 34, 26, 26);
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = kartuRt.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 4a. Baris atas: nomor langkah saja
        RectTransform atas = BuatRect("BarisAtas", kartuRt);
        HorizontalLayoutGroup hlg = atas.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        LayoutElement leAtas = atas.gameObject.AddComponent<LayoutElement>();
        leAtas.preferredHeight = 36f;
        leAtas.minHeight = 36f;

        txCounter = BuatTeks("Nomor", atas, f, ukuranKecil, tinta, TextAlignmentOptions.MidlineLeft);

        // 4b. Baris ikon / keycap
        barisIkon = BuatRect("BarisIkon", kartuRt);
        LayoutElement leIkon = barisIkon.gameObject.AddComponent<LayoutElement>();
        leIkon.preferredHeight = 112f;
        leIkon.minHeight = 112f;

        RectTransform ikonRt = BuatRect("Ikon", barisIkon);
        imgIkon = ikonRt.gameObject.AddComponent<Image>();
        imgIkon.preserveAspect = true;
        imgIkon.raycastTarget = false;

        RectTransform keyRt = BuatRect("Keycap", barisIkon);
        keyRt.sizeDelta = new Vector2(104f, 104f);
        keycap = keyRt.gameObject.AddComponent<Image>();
        keycap.sprite = sprKeycap;
        keycap.type = Image.Type.Sliced;
        keycap.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.1f, skalaBingkai);
        keycap.raycastTarget = false;
        txKeycap = BuatTeks("Huruf", keyRt, f, 54f, Color.white, TextAlignmentOptions.Center);
        Regang(txKeycap.rectTransform);

        // 4c. Judul, isi, petunjuk lanjut
        txJudul = BuatTeks("Judul", kartuRt, f, ukuranJudul, tinta, TextAlignmentOptions.TopLeft);
        txJudul.fontStyle = FontStyles.Bold;

        txIsi = BuatTeks("Isi", kartuRt, f, ukuranIsi, tinta, TextAlignmentOptions.TopLeft);


        // 4d. Baris bawah. Hierarki perhatian: 'Lanjut' besar & berwarna emas (kanan),
        // 'Lewati' hanya teks kecil, pucat, bergaris bawah (kiri).
        RectTransform bawah = BuatRect("BarisBawah", kartuRt);
        HorizontalLayoutGroup hb = bawah.gameObject.AddComponent<HorizontalLayoutGroup>();
        hb.spacing = 16f;
        hb.childAlignment = TextAnchor.MiddleCenter;
        hb.childControlWidth = true;
        hb.childControlHeight = true;
        hb.childForceExpandWidth = false;
        hb.childForceExpandHeight = false;
        LayoutElement leBawah = bawah.gameObject.AddComponent<LayoutElement>();
        leBawah.preferredHeight = 76f;
        leBawah.minHeight = 76f;

        // Lewati: teks + tombol di objek yang sama
        txLewati = BuatTeks("Lewati", bawah, f, ukuranLewati, new Color32(120, 92, 70, 255), TextAlignmentOptions.MidlineLeft);
        txLewati.textWrappingMode = TextWrappingModes.NoWrap;
        txLewati.fontStyle = FontStyles.Underline;
        txLewati.text = teksLewati;
        txLewati.raycastTarget = true;
        txLewati.raycastPadding = new Vector4(-14f, -12f, -14f, -12f);   // area klik lebih lega dari tulisannya
        btnLewati = txLewati.gameObject.AddComponent<Button>();
        btnLewati.targetGraphic = txLewati;
        btnLewati.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock cbl = btnLewati.colors;
        cbl.normalColor = new Color(1f, 1f, 1f, 0.7f);
        cbl.highlightedColor = Color.white;
        cbl.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cbl.fadeDuration = 0.08f;
        btnLewati.colors = cbl;
        btnLewati.onClick.AddListener(() => { lewati = true; });

        // Pengisi supaya 'Lanjut' selalu menempel di kanan
        RectTransform pengisi = BuatRect("Pengisi", bawah);
        LayoutElement lePengisi = pengisi.gameObject.AddComponent<LayoutElement>();
        lePengisi.flexibleWidth = 1f;

        // Lanjut: tombol utama
        lanjutRt = BuatRect("Lanjut", bawah);
        Image lanjutImg = lanjutRt.gameObject.AddComponent<Image>();
        lanjutImg.sprite = sprUtama;
        lanjutImg.type = Image.Type.Sliced;
        lanjutImg.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.1f, skalaBingkai);
        Button btnLanjut = lanjutRt.gameObject.AddComponent<Button>();
        btnLanjut.targetGraphic = lanjutImg;
        btnLanjut.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock cbu = btnLanjut.colors;
        cbu.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        cbu.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        btnLanjut.colors = cbu;
        btnLanjut.onClick.AddListener(SaatKlikLayar);

        HorizontalLayoutGroup hl = lanjutRt.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(30, 30, 12, 12);
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = false;
        hl.childForceExpandHeight = false;
        LayoutElement leLanjut = lanjutRt.gameObject.AddComponent<LayoutElement>();
        leLanjut.minHeight = 64f;

        txLanjut = BuatTeks("Teks", lanjutRt, f, ukuranIsi, tinta, TextAlignmentOptions.Center);
        txLanjut.textWrappingMode = TextWrappingModes.NoWrap;
        txLanjut.fontStyle = FontStyles.Bold;
    }

    TMP_FontAsset CariFont()
    {
        if (font != null) return font;

        if (UIManager.Instance != null && UIManager.Instance.teksGuideUtama != null &&
            UIManager.Instance.teksGuideUtama.font != null)
            return UIManager.Instance.teksGuideUtama.font;

        TMP_Text lain = FindFirstObjectByType<TMP_Text>();
        if (lain != null && lain.font != null) return lain.font;

        return TMP_Settings.defaultFontAsset;
    }

    static RectTransform BuatRect(string nama, Transform induk)
    {
        GameObject g = new GameObject(nama, typeof(RectTransform));
        g.transform.SetParent(induk, false);
        return (RectTransform)g.transform;
    }

    static void Regang(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    RectTransform BuatDim(string nama, Transform induk)
    {
        RectTransform rt = BuatRect(nama, induk);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = warnaGelap;
        img.raycastTarget = false;
        return rt;
    }

    static TextMeshProUGUI BuatTeks(string nama, Transform induk, TMP_FontAsset f, float ukuran, Color warna, TextAlignmentOptions rata)
    {
        RectTransform rt = BuatRect(nama, induk);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (f != null) t.font = f;
        t.fontSize = ukuran;
        t.color = warna;
        t.alignment = rata;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    // Panel pixel art 16x16 (sudut terpotong, garis luar + garis dalam), diregangkan 9-slice
    Sprite BuatPanel(Color isi, Color garisLuar, Color garisDalam)
    {
        const int n = 16;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        objekDibuat.Add(tex);

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                bool sudutLuar = (x == 0 || x == n - 1) && (y == 0 || y == n - 1);
                int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, n - 1 - y));

                Color c;
                if (sudutLuar) c = new Color(0f, 0f, 0f, 0f);
                else if (d == 0) c = garisLuar;
                else if (d == 1) c = garisDalam;
                else c = isi;
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();

        Sprite sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                                  SpriteMeshType.FullRect, new Vector4(5, 5, 5, 5));
        objekDibuat.Add(sp);
        return sp;
    }

    // Bingkai putih tipis dengan kilau lembut di tepinya (diwarnai lewat Image.color), tengahnya transparan
    Sprite BuatBingkai()
    {
        const int n = 16;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        objekDibuat.Add(tex);

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                bool sudutLuar = (x == 0 || x == n - 1) && (y == 0 || y == n - 1);
                int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, n - 1 - y));

                float a = 0f;
                if (!sudutLuar)
                {
                    if (d == 0) a = 0.30f;
                    else if (d == 1 || d == 2) a = 1f;
                    else if (d == 3) a = 0.35f;
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();

        Sprite sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                                  SpriteMeshType.FullRect, new Vector4(5, 5, 5, 5));
        objekDibuat.Add(sp);
        return sp;
    }

    // =====================================
    // RIWAYAT & MENU KONTEKS
    // =====================================

    public static void ResetRiwayat(string id)
    {
        PlayerPrefs.DeleteKey("spotlight_" + id);
        PlayerPrefs.Save();
    }

    [ContextMenu("Reset riwayat tutorial ini")]
    void MenuResetRiwayat()
    {
        ResetRiwayat(idTutorial);
        Debug.Log("[Spotlight] Riwayat '" + idTutorial + "' dihapus, tutorial akan muncul lagi.");
    }

    // Komponen lama menyimpan teks tombol lama di Inspector. Menu ini menerapkan teks tombol yang baru.
    [ContextMenu("Terapkan teks tombol baru (Lanjut / Mulai / Lewati)")]
    void MenuTeksTombolBaru()
    {
#if UNITY_EDITOR
        Undo.RecordObject(this, "Teks tombol tutorial");
#endif
        teksLanjut = "Lanjut >>";
        teksMulai = "Mulai!";
        teksLewati = "Lewati tutorial";
        lewatiMulaiLangkah = 2;
#if UNITY_EDITOR
        EditorUtility.SetDirty(this);
#endif
    }

    // Mengisi daftar dengan teks siap pakai. Setelah itu tinggal tarik objek UI ke kolom 'Sasaran'.
    [ContextMenu("Isi teks contoh: Museum")]
    void IsiContohMuseum()
    {
#if UNITY_EDITOR
        Undo.RecordObject(this, "Isi teks contoh Museum");
#endif
        idTutorial = "museum";
        bekukanGame = true;
        tundaMulai = 1.5f;
        langkah = new List<LangkahSpotlight>
        {
            new LangkahSpotlight { judul = "Siap?", isi = "Mari Mulai Petualangan!" },
            new LangkahSpotlight { judul = "Badge", isi = "Lihat semua pencapaianmu di sini." },
            new LangkahSpotlight { judul = "Mini Map", isi = "Lihat letak NPC dan peta keseluruhan area." },
            new LangkahSpotlight { judul = "Progress Bar", isi = "Pantau sejauh mana kamu sudah menyelesaikan map ini." },
            new LangkahSpotlight { judul = "Jam", isi = "Waktu terus berjalan di dalam permainan. Gunakan dengan bijak!" },
            new LangkahSpotlight { judul = "Hitungan Hari", isi = "Setiap map punya batas waktu 3 hari. Selesaikan sebelum waktunya habis." },
            new LangkahSpotlight { judul = "Pause", isi = "Jeda permainan kapan saja." },
            new LangkahSpotlight { judul = "Settings", isi = "Atur suara dan tampilan sesukamu." },
            new LangkahSpotlight { judul = "Buku Kultur", isi = "Baca kembali informasi budaya yang telah kamu temukan." },
            new LangkahSpotlight { judul = "Inventory", isi = "Simpan dan lihat semua item yang kamu kumpulkan selama menjelajah." },
        };
#if UNITY_EDITOR
        EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("Isi teks contoh: Main Menu")]
    void IsiContohMainMenu()
    {
#if UNITY_EDITOR
        Undo.RecordObject(this, "Isi teks contoh Main Menu");
#endif
        idTutorial = "menu";
        bekukanGame = false;
        tundaMulai = 1f;
        langkah = new List<LangkahSpotlight>
        {
            new LangkahSpotlight { judul = "Selamat Datang di Nekara!", isi = "Kenali dulu menu utamanya sebelum memulai petualangan." },
            new LangkahSpotlight { judul = "Lencana", isi = "Semua lencana yang kamu dapatkan terkumpul di sini. Pakai tombol panah untuk melihat lencana lainnya." },
            new LangkahSpotlight { judul = "Exit", isi = "Keluar dari permainan." },
            new LangkahSpotlight { judul = "Start", isi = "Mulai atau lanjutkan petualanganmu." },
            new LangkahSpotlight { judul = "Progress Bar", isi = "Pantau sejauh mana petualanganmu sudah berjalan." },
            new LangkahSpotlight { judul = "Settings", isi = "Atur suara dan tampilan sesukamu." },
            new LangkahSpotlight { judul = "Buku Kultur", isi = "Baca informasi budaya yang telah kamu temukan selama berpetualang." },
        };
#if UNITY_EDITOR
        EditorUtility.SetDirty(this);
#endif
    }
}
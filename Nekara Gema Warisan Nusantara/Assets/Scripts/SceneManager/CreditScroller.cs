using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Credits: latar hitam, teks rata tengah, bergulir dari bawah ke atas.
// Semua UI dibangun otomatis lewat kode, jadi cukup pasang script ini di objek kosong di scene credit
// lalu isi data (anggota, dosen, aset, dst.) lewat Inspector.
//
// Saat kembali ke Main Menu, progres game otomatis DIRESET (kredit hanya bisa
// dicapai setelah game tamat).
public class CreditsScroller : MonoBehaviour
{
    [System.Serializable]
    public class Anggota
    {
        public string nama = "[Nama Anggota]";
        public string nim = "[NIM]";
        public string kelas = "[Kelas]";
        public string peran = "[Peran, mis. Programmer]";
    }

    [System.Serializable]
    public class Bagian
    {
        public string judul;
        [TextArea(2, 10)] public string isi;
    }

    [Header("Gulir")]
    public float speed = 60f;                       // pixel per detik
    [Tooltip("Tahan tombol apa saja / klik = ngebut sebanyak ini")]
    public float kaliCepat = 3f;
    [Tooltip("Gulir berhenti saat bagian paling bawah teks sampai di posisi ini (0 = atas layar, 0.5 = tengah, 1 = bawah)")]
    [Range(0f, 1f)] public float posisiBerhenti = 0.5f;
    [Tooltip("Ulang dari awal setelah selesai. Kalau dimatikan, setelah selesai kembali ke menu")]
    public bool loop = false;
    public float jedaAkhir = 4f;                    // lama teks penutup ditahan sebelum kembali ke menu
    public string menuScene = "00_MainMenu";

    [Header("Reset Progres")]
    [Tooltip("Reset progres saat kembali ke menu setelah kredit")]
    public bool resetProgresSetelahTamat = true;

    [Header("Tampilan")]
    [Tooltip("Font TMP game (pixel font). Kosong = font bawaan TMP")]
    public TMP_FontAsset font;
    public Color warnaLatar = Color.black;
    public Color warnaJudul = new Color(1f, 0.85f, 0.4f);
    public Color warnaIsi = new Color(0.94f, 0.94f, 0.94f);
    public Color warnaRedup = new Color(0.68f, 0.68f, 0.68f);
    public float lebarTeks = 1300f;
    public float ukuranJudulGame = 84f;
    public float ukuranJudulBagian = 44f;
    public float ukuranIsi = 34f;
    public float ukuranLabel = 24f;
    public float jarakBaris = 14f;                  // jarak antar baris teks
    public float jarakAnggota = 40f;                // jarak antar anggota tim
    public float jarakBagian = 130f;                // jarak antar bagian besar
    public float paddingBawah = 120f;
    public float lineSpacing = 8f;

    [Header("Judul & Logo Game")]
    [Tooltip("Logo game (boleh kosong). Tampil paling atas, di atas judul")]
    public Sprite logoGame;
    public float tinggiLogoGame = 300f;
    [Tooltip("Matikan kalau logo game sudah memuat tulisan judulnya, supaya tidak dobel")]
    public bool tampilkanJudulTeks = true;
    public string judulGame = "Nekara Gema Warisan Nusantara";
    public string subJudul = "";

    [Header("Tim Pengembang")]
    public List<Anggota> anggota = new List<Anggota>
    {
        new Anggota(), new Anggota(), new Anggota()
    };

    [Header("Dosen & Institusi")]
    public string namaDosenPIC = "[Nama Dosen PIC]";
    public string prodi = "Teknik Multimedia Digital";
    public string jurusan = "Teknik Informatika dan Komputer";
    public string instansi = "Politeknik Negeri Jakarta";
    public string tahun = "2026";
    [Tooltip("Logo kampus / prodi (boleh kosong)")]
    public Sprite logoInstansi;
    public float tinggiLogo = 160f;

    [Header("Bagian Tambahan (urut dari atas ke bawah)")]
    public List<Bagian> bagianTambahan = new List<Bagian>
    {
        new Bagian
        {
            judul = "Aset Visual",
            isi = "[Nama aset] - [Pembuat]\n[Sumber / Lisensi]\n\n[Nama aset] - [Pembuat]\n[Sumber / Lisensi]"
        },
        new Bagian
        {
            judul = "Aset Audio",
            isi = "[Judul musik / SFX] - [Pembuat]\n[Sumber / Lisensi]\n\n[Judul musik / SFX] - [Pembuat]\n[Sumber / Lisensi]"
        },
        new Bagian
        {
            judul = "Referensi Budaya",
            isi = "Angklung\nSarone\nGeso-geso\n\n[Tambahkan sumber referensi / narasumber]"
        },
        new Bagian
        {
            judul = "Dibuat Dengan",
            isi = "Unity 6.3 LTS\nTextMesh Pro"
        },
        new Bagian
        {
            judul = "Terima Kasih Kepada",
            isi = "Dosen-dosen Teknik Multimedia Digital\natas ilmu dan bimbingannya\n\nDosen PIC\natas arahan selama pengerjaan proyek\n\nPara playtester\natas waktu dan masukannya\n\nKeluarga dan teman-teman\natas doa dan dukungannya\n\nDan semua pihak yang terlibat"
        },
    };

    [Header("Penutup")]
    public string penutup = "Terima kasih telah bermain";

    private RectTransform canvasRT;
    private RectTransform content;
    private float startY;
    private float endY;
    private float posY;
    private bool siap = false;
    private bool selesai = false;

    // ================== SIKLUS ==================

    IEnumerator Start()
    {
        BangunCanvas();
        BangunIsi();

        // Tunggu 1 frame supaya layout & ukuran teks (TMP) sudah dihitung
        yield return null;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        float tinggiKonten = content.rect.height;
        float tinggiLayar = canvasRT.rect.height;

        // Pivot konten = atas. Posisi 0 = tepi atas konten rata dengan tepi atas layar.
        startY = -tinggiLayar;                                          // konten tepat di bawah layar
        endY = Mathf.Max(startY + 1f, tinggiKonten - tinggiLayar * posisiBerhenti);
        posY = startY;
        content.anchoredPosition = new Vector2(0f, posY);

        Debug.Log($"Credits: tinggi konten {tinggiKonten:F0}px, durasi gulir sekitar {(endY - startY) / Mathf.Max(1f, speed):F0} detik.");
        siap = true;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            KeMenu();
            return;
        }

        if (!siap || selesai) return;

        float s = Input.anyKey ? speed * kaliCepat : speed;     // tahan tombol = ngebut
        posY += s * Time.deltaTime;

        if (posY >= endY)
        {
            if (loop)
            {
                posY = startY;
            }
            else
            {
                posY = endY;
                selesai = true;
                StartCoroutine(TungguLaluKeMenu());
            }
        }

        content.anchoredPosition = new Vector2(0f, posY);
    }

    IEnumerator TungguLaluKeMenu()
    {
        yield return new WaitForSeconds(jedaAkhir);
        KeMenu();
    }

    void KeMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded(menuScene))
        {
            Debug.LogError($"CreditsScroller: scene '{menuScene}' tidak ditemukan. Cek 'Menu Scene' & Build Profiles.");
            return;
        }

        if (resetProgresSetelahTamat)
            ResetKalauTamat();

        SceneManager.LoadScene(menuScene);
    }

    // Kredit hanya bisa dicapai setelah game tamat, jadi begitu kredit selesai
    // (atau di-skip dengan Escape) progres langsung direset tanpa syarat tambahan.
    void ResetKalauTamat()
    {
        GameProgress.ResetProgress();

        if (GameManager.Instance != null)
            GameManager.Instance.ResetSemuaProgress();

        // Inventory disimpan di PlayerPrefs (key SavedInventory), ikut dibersihkan
        PlayerPrefs.DeleteKey("SavedInventory");

        // Flag yang dibaca MainMenuManager: tanpa ini tombol menu tetap tampil Resume
        PlayerPrefs.DeleteKey("GameSudahDimulai");
        PlayerPrefs.Save();

        // Progres buku budaya (Quest_... dan titik merah Baru_...)
        CultureBookManager.ResetSemuaProgresBuku();

        // Status alat yang sudah dipajang di display museum
        MuseumData.ResetSemua();

        // Badge/lencana yang sudah didapat (panel Lencana di menu)
        BadgeManager.ResetSemuaBadge();

        Debug.Log("🎬 Game tamat & kredit selesai: progres direset.");
    }

    // ================== PEMBANGUN UI ==================

    void BangunCanvas()
    {
        GameObject kanvasObj = new GameObject("CanvasCredits", typeof(RectTransform));
        // Taruh di root scene (bukan anak objek ini), supaya jadi Canvas Overlay sungguhan & selalu layar penuh.
        // Kalau jadi anak Canvas lain, ukurannya cuma 100x100 dan tidak menutupi background lama.
        kanvasObj.transform.SetParent(null, false);

        Canvas kanvas = kanvasObj.AddComponent<Canvas>();
        kanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        kanvas.sortingOrder = 50;

        CanvasScaler skala = kanvasObj.AddComponent<CanvasScaler>();
        skala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        skala.referenceResolution = new Vector2(1920f, 1080f);
        skala.matchWidthOrHeight = 0.5f;

        canvasRT = (RectTransform)kanvasObj.transform;

        // Latar hitam penuh
        GameObject bg = new GameObject("LatarHitam", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform bgRT = bg.GetComponent<RectTransform>();
        bgRT.SetParent(canvasRT, false);
        bgRT.anchorMin = Vector2.zero;
        bgRT.anchorMax = Vector2.one;
        bgRT.offsetMin = Vector2.zero;
        bgRT.offsetMax = Vector2.zero;
        Image img = bg.GetComponent<Image>();
        img.color = warnaLatar;
        img.raycastTarget = false;

        // Wadah teks: tersusun vertikal otomatis, rata tengah
        GameObject isiObj = new GameObject("IsiCredits", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content = isiObj.GetComponent<RectTransform>();
        content.SetParent(canvasRT, false);
        content.anchorMin = new Vector2(0.5f, 1f);
        content.anchorMax = new Vector2(0.5f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(lebarTeks, 0f);
        content.anchoredPosition = new Vector2(0f, -20000f);    // disembunyikan dulu sampai ukuran selesai dihitung

        VerticalLayoutGroup susun = isiObj.GetComponent<VerticalLayoutGroup>();
        susun.childAlignment = TextAnchor.UpperCenter;
        susun.childControlWidth = true;
        susun.childControlHeight = true;
        susun.childForceExpandWidth = true;
        susun.childForceExpandHeight = false;
        susun.spacing = jarakBaris;
        susun.padding = new RectOffset(0, 0, 0, Mathf.RoundToInt(paddingBawah));

        ContentSizeFitter fit = isiObj.GetComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    void BangunIsi()
    {
        string hexJudul = ColorUtility.ToHtmlStringRGB(warnaJudul);
        string hexRedup = ColorUtility.ToHtmlStringRGB(warnaRedup);

        // --- Logo & judul game ---
        if (logoGame != null)
        {
            TambahLogo(logoGame, tinggiLogoGame);
            Jarak(jarakAnggota);
        }
        if (tampilkanJudulTeks || logoGame == null)
            Teks(judulGame, ukuranJudulGame, warnaJudul, FontStyles.Bold);
        if (!string.IsNullOrEmpty(subJudul)) Teks(subJudul, ukuranIsi, warnaRedup, FontStyles.Normal);
        Jarak(jarakBagian);

        // --- Tim pengembang ---
        if (anggota.Count > 0)
        {
            Teks("Dikembangkan Oleh", ukuranJudulBagian, warnaJudul, FontStyles.Bold);
            Jarak(jarakAnggota * 0.5f);

            for (int i = 0; i < anggota.Count; i++)
            {
                Anggota a = anggota[i];
                string teks = $"<size=115%>{a.nama}</size>";

                string info = a.nim;
                if (!string.IsNullOrEmpty(a.kelas)) info += (string.IsNullOrEmpty(info) ? "" : "  |  ") + a.kelas;
                if (!string.IsNullOrEmpty(info)) teks += $"\n<color=#{hexRedup}>{info}</color>";
                if (!string.IsNullOrEmpty(a.peran)) teks += $"\n<i><color=#{hexJudul}>{a.peran}</color></i>";

                Teks(teks, ukuranIsi, warnaIsi, FontStyles.Normal);
                if (i < anggota.Count - 1) Jarak(jarakAnggota);
            }
            Jarak(jarakBagian);
        }

        // --- Dosen PIC ---
        Teks("Dosen PIC", ukuranJudulBagian, warnaJudul, FontStyles.Bold);
        Jarak(jarakAnggota * 0.5f);
        Teks(namaDosenPIC, ukuranIsi * 1.15f, warnaIsi, FontStyles.Normal);
        Jarak(jarakBagian);

        // --- Institusi ---
        if (logoInstansi != null)
        {
            TambahLogo(logoInstansi, tinggiLogo);
            Jarak(jarakAnggota);
        }

        LabelNilai("Program Studi", prodi, hexRedup);
        Jarak(jarakAnggota * 0.6f);
        LabelNilai("Jurusan", jurusan, hexRedup);
        Jarak(jarakAnggota);
        Teks(instansi, ukuranJudulBagian, warnaIsi, FontStyles.Bold);
        Teks(tahun, ukuranIsi, warnaRedup, FontStyles.Normal);
        Jarak(jarakBagian);

        // --- Bagian tambahan (aset visual, aset audio, dst.) ---
        for (int i = 0; i < bagianTambahan.Count; i++)
        {
            Bagian b = bagianTambahan[i];
            if (!string.IsNullOrEmpty(b.judul))
            {
                Teks(b.judul, ukuranJudulBagian, warnaJudul, FontStyles.Bold);
                Jarak(jarakAnggota * 0.5f);
            }
            if (!string.IsNullOrEmpty(b.isi)) Teks(b.isi, ukuranIsi, warnaIsi, FontStyles.Normal);
            Jarak(jarakBagian);
        }

        // --- Penutup ---
        if (!string.IsNullOrEmpty(penutup)) Teks(penutup, ukuranJudulBagian, warnaJudul, FontStyles.Bold);
    }

    void LabelNilai(string label, string nilai, string hexRedup)
    {
        string teks = $"<size={Mathf.RoundToInt(ukuranLabel / ukuranIsi * 100f)}%><color=#{hexRedup}>{label}</color></size>\n{nilai}";
        Teks(teks, ukuranIsi, warnaIsi, FontStyles.Normal);
    }

    TextMeshProUGUI Teks(string isi, float ukuran, Color warna, FontStyles gaya)
    {
        GameObject go = new GameObject("Teks", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(content, false);

        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = isi;
        t.fontSize = ukuran;
        t.fontStyle = gaya;
        t.color = warna;
        t.alignment = TextAlignmentOptions.Center;      // rata tengah
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.enableAutoSizing = false;
        t.lineSpacing = lineSpacing;
        t.raycastTarget = false;
        return t;
    }

    // Gambar logo rata tengah, proporsi asli dipertahankan, tinggi sesuai pengaturan
    void TambahLogo(Sprite sprite, float tinggi)
    {
        GameObject go = new GameObject("Logo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        go.transform.SetParent(content, false);

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;

        LayoutElement le = go.GetComponent<LayoutElement>();
        le.minHeight = tinggi;
        le.preferredHeight = tinggi;
    }

    void Jarak(float tinggi)
    {
        GameObject go = new GameObject("Jarak", typeof(RectTransform), typeof(LayoutElement));
        go.transform.SetParent(content, false);
        LayoutElement le = go.GetComponent<LayoutElement>();
        le.minHeight = tinggi;
        le.preferredHeight = tinggi;
    }
}
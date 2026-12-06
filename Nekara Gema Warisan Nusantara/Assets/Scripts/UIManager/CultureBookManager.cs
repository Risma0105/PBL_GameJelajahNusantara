using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using TMPro;

public class CultureBookManager : MonoBehaviour
{
    [System.Serializable]
    public class CultureItem
    {
        public string namaAlat; // Contoh: "Angklung" (untuk mencocokkan kunci progres)
        public string judul;

        [Header("Deskripsi Singkat (terbuka setelah ngobrol dengan Warlok)")]
        [FormerlySerializedAs("infoNPCWarlok")]
        [TextArea(2, 4)] public string deskripsiSingkat;

        [Header("Daftar Bahan (terbuka sesuai aturan 'Aturan Buka Bagian Bahan')")]
        [FormerlySerializedAs("infoBahan")]
        [TextArea(2, 6)] public string daftarBahan;

        [Tooltip("Opsional. Kalau diisi, tampil di bawah daftar bahan.")]
        [FormerlySerializedAs("infoCrafting")]
        [TextArea(2, 4)] public string catatanCrafting;

        public Sprite gambarAlatMusik;
    }

    [Header("Daftar Konten Buku")]
    public List<CultureItem> daftarBudaya = new List<CultureItem>();
    private int indexSekarang = 0;

    [Header("Komponen UI")]
    public TextMeshProUGUI txtJudulKiri;      // objek Judul
    public TextMeshProUGUI txtDeskripsiKiri;  // objek Info (halaman kanan)
    public Image imgKanan;                    // objek AlatMusik

    [Header("Teks Tambahan")]
    public string judulLembarBahan = "Bahan yang Dibutuhkan";
    [TextArea(1, 3)] public string teksTerkunci = "Temui Warlok setempat untuk membuka informasi awal...";
    public string teksBahanTerkunci = "???";

    [Header("Aturan Buka Bagian Bahan")]
    [Tooltip("Dicentang: bahan baru tampil setelah alat musik berhasil dibuat (Craft). " +
             "Tidak dicentang: bahan tampil begitu semua bahan di scene terkumpul.")]
    public bool bahanTerbukaSetelahCraft = false;

    [Header("Ukuran Teks Halaman (supaya semua muat di 1 lembar)")]
    public bool pakaiAutoSize = true;
    public float ukuranFontMin = 3f;
    public float ukuranFontMax = 8f;

    [Header("Transform Lembaran untuk Animasi Flip")]
    public RectTransform lembarKanan;
    public RectTransform lembarKiri;
    public float durasiBalik = 0.2f;

    [Header("Tombol Navigasi (pindah antar alat musik)")]
    public Button btnNext;
    public Button btnPrev;

    [Header("Titik Merah Info Baru (opsional)")]
    [Tooltip("Titik merah di tombol Next: muncul kalau ada info baru di alat musik setelah halaman ini")]
    public GameObject titikNext;
    [Tooltip("Titik merah di tombol Prev: muncul kalau ada info baru di alat musik sebelum halaman ini")]
    public GameObject titikPrev;

    private bool sedangAnimasi = false;

    // Dipanggil setiap status "info baru" berubah (dibaca CultureBookBadge)
    public static event System.Action OnInfoBaruBerubah;

    // ---------- Reset progres (dipanggil CreditsScroller setelah game tamat) ----------

    // Isi harus sama persis dengan kolom "Nama Alat" di Daftar Budaya (Inspector)
    static readonly string[] semuaNamaAlat = { "Angklung", "Sarone", "GesoGeso" };
    static readonly string[] semuaJenisProgres = { "Warlok", "Bahan", "Craft" };

    // Hapus semua progres buku budaya + titik merah info baru
    public static void ResetSemuaProgresBuku()
    {
        foreach (string alat in semuaNamaAlat)
        {
            foreach (string jenis in semuaJenisProgres)
            {
                PlayerPrefs.DeleteKey("Quest_" + jenis + "_" + alat);
                PlayerPrefs.DeleteKey(KunciBaru(jenis, alat));
            }
        }
        PlayerPrefs.Save();

        if (OnInfoBaruBerubah != null) OnInfoBaruBerubah.Invoke();
    }

    // OnEnable, bukan Start: panel buku sering dimatikan, jadi harus refresh tiap dibuka
    void OnEnable()
    {
        sedangAnimasi = false; // jaga-jaga kalau buku ditutup di tengah animasi
        if (lembarKanan != null) lembarKanan.localEulerAngles = Vector3.zero;
        if (lembarKiri != null) lembarKiri.localEulerAngles = Vector3.zero;

        SiapkanTeks();
        UpdateTampilanLangsung();
    }

    // Auto size supaya deskripsi + bahan + crafting muat di satu halaman
    void SiapkanTeks()
    {
        if (txtDeskripsiKiri == null) return;

        txtDeskripsiKiri.enableAutoSizing = pakaiAutoSize;
        if (pakaiAutoSize)
        {
            txtDeskripsiKiri.fontSizeMin = ukuranFontMin;
            txtDeskripsiKiri.fontSizeMax = ukuranFontMax;
        }
        txtDeskripsiKiri.overflowMode = TextOverflowModes.Truncate;
        txtDeskripsiKiri.alignment = TextAlignmentOptions.TopLeft;
    }

    // ---------- Navigasi: 1 alat musik = 1 lembar ----------

    bool BisaMaju()
    {
        return daftarBudaya.Count > 0 && indexSekarang < daftarBudaya.Count - 1;
    }

    bool BisaMundur()
    {
        return indexSekarang > 0;
    }

    public void HalamanBerikutnya()
    {
        if (sedangAnimasi || !BisaMaju()) return;
        StartCoroutine(AnimasiBalikHalaman(true));
    }

    public void HalamanSebelumnya()
    {
        if (sedangAnimasi || !BisaMundur()) return;
        StartCoroutine(AnimasiBalikHalaman(false));
    }

    IEnumerator AnimasiBalikHalaman(bool keKanan)
    {
        sedangAnimasi = true;

        RectTransform lembarTarget = keKanan ? lembarKanan : lembarKiri;
        float arah = keKanan ? 1f : -1f;

        float waktu = 0f;
        while (waktu < durasiBalik)
        {
            waktu += Time.deltaTime;
            float rotY = Mathf.Lerp(0f, 90f * arah, waktu / durasiBalik);
            if (lembarTarget != null) lembarTarget.localEulerAngles = new Vector3(0, rotY, 0);
            yield return null;
        }

        indexSekarang += keKanan ? 1 : -1;
        UpdateTampilanLangsung();

        waktu = 0f;
        while (waktu < durasiBalik)
        {
            waktu += Time.deltaTime;
            float rotY = Mathf.Lerp(90f * arah, 0f, waktu / durasiBalik);
            if (lembarTarget != null) lembarTarget.localEulerAngles = new Vector3(0, rotY, 0);
            yield return null;
        }

        if (lembarTarget != null) lembarTarget.localEulerAngles = Vector3.zero;

        sedangAnimasi = false;
        UpdateTampilanLangsung();
    }

    // ---------- Tampilan ----------

    void UpdateTampilanLangsung()
    {
        if (daftarBudaya.Count == 0) return;

        indexSekarang = Mathf.Clamp(indexSekarang, 0, daftarBudaya.Count - 1);
        CultureItem data = daftarBudaya[indexSekarang];

        bool progressNPC = PlayerPrefs.GetInt("Quest_Warlok_" + data.namaAlat, 0) == 1;
        bool progressBahan = PlayerPrefs.GetInt("Quest_Bahan_" + data.namaAlat, 0) == 1;
        bool progressCraft = PlayerPrefs.GetInt("Quest_Craft_" + data.namaAlat, 0) == 1;

        if (txtJudulKiri != null) txtJudulKiri.text = data.judul;

        // Gambar: terang kalau semua progres lengkap, abu-abu gelap kalau belum
        if (imgKanan != null)
        {
            imgKanan.sprite = data.gambarAlatMusik;
            bool semuaTerbuka = progressNPC && progressBahan && progressCraft;
            imgKanan.color = semuaTerbuka ? Color.white : new Color(0.4f, 0.4f, 0.4f, 1f);
        }

        // Semua isi digabung di satu halaman
        if (txtDeskripsiKiri != null)
        {
            bool bahanTerbuka = bahanTerbukaSetelahCraft ? progressCraft : progressBahan;

            if (!progressNPC)
            {
                // Belum ngobrol dengan Warlok: semuanya masih terkunci
                txtDeskripsiKiri.text = teksTerkunci;
            }
            else
            {
                string teks = data.deskripsiSingkat;

                teks += "\n\n" + judulLembarBahan + "\n";
                teks += bahanTerbuka ? data.daftarBahan : teksBahanTerkunci;

                // Info ketiga (catatan crafting) baru muncul setelah alat musik berhasil dibuat
                if (progressCraft && !string.IsNullOrEmpty(data.catatanCrafting))
                    teks += "\n\n" + data.catatanCrafting;

                txtDeskripsiKiri.text = teks;
            }
        }

        if (btnPrev != null) btnPrev.interactable = BisaMundur() && !sedangAnimasi;
        if (btnNext != null) btnNext.interactable = BisaMaju() && !sedangAnimasi;

        // Halaman ini sedang dibaca = info barunya dianggap sudah dilihat
        TandaiSudahDibaca(data);
        PerbaruiTitikNavigasi();
    }

    // ---------- Info baru (titik merah) ----------

    static string KunciBaru(string jenis, string namaAlat)
    {
        return "Baru_" + jenis + "_" + namaAlat;
    }

    // Bagian bahan baru terlihat di buku kalau aturannya terpenuhi
    bool BahanTerlihat(CultureItem item)
    {
        if (!bahanTerbukaSetelahCraft) return true;
        return PlayerPrefs.GetInt("Quest_Craft_" + item.namaAlat, 0) == 1;
    }

    bool ItemAdaBaru(CultureItem item)
    {
        if (PlayerPrefs.GetInt(KunciBaru("Warlok", item.namaAlat), 0) == 1) return true;
        if (PlayerPrefs.GetInt(KunciBaru("Craft", item.namaAlat), 0) == 1) return true;
        if (BahanTerlihat(item) && PlayerPrefs.GetInt(KunciBaru("Bahan", item.namaAlat), 0) == 1) return true;
        return false;
    }

    // Ada info baru di alat musik mana pun? (dipakai CultureBookBadge)
    public bool AdaInfoBaru()
    {
        for (int i = 0; i < daftarBudaya.Count; i++)
            if (ItemAdaBaru(daftarBudaya[i])) return true;
        return false;
    }

    bool AdaBaruDiRentang(int dari, int sampai)
    {
        for (int i = Mathf.Max(0, dari); i <= sampai && i < daftarBudaya.Count; i++)
            if (ItemAdaBaru(daftarBudaya[i])) return true;
        return false;
    }

    void TandaiSudahDibaca(CultureItem item)
    {
        bool adaYangDihapus = false;

        // Hanya bagian yang benar-benar tampil di halaman yang dihapus tandanya
        string[] jenisTerlihat = BahanTerlihat(item)
            ? new[] { "Warlok", "Bahan", "Craft" }
            : new[] { "Warlok", "Craft" };

        foreach (string jenis in jenisTerlihat)
        {
            string kunci = KunciBaru(jenis, item.namaAlat);
            if (PlayerPrefs.GetInt(kunci, 0) == 1)
            {
                PlayerPrefs.DeleteKey(kunci);
                adaYangDihapus = true;
            }
        }

        if (adaYangDihapus)
        {
            PlayerPrefs.Save();
            if (OnInfoBaruBerubah != null) OnInfoBaruBerubah.Invoke();
        }
    }

    void PerbaruiTitikNavigasi()
    {
        if (titikPrev != null) titikPrev.SetActive(AdaBaruDiRentang(0, indexSekarang - 1));
        if (titikNext != null) titikNext.SetActive(AdaBaruDiRentang(indexSekarang + 1, daftarBudaya.Count - 1));
    }

    // Dipanggil dari skrip Quest / NPC / Crafting. jenisProgres: "Warlok", "Bahan", atau "Craft"
    public static void BukaProgresBuku(string namaAlat, string jenisProgres)
    {
        string kunci = "Quest_" + jenisProgres + "_" + namaAlat;
        bool sudahTerbukaSebelumnya = PlayerPrefs.GetInt(kunci, 0) == 1;

        PlayerPrefs.SetInt(kunci, 1);

        // Titik merah hanya untuk info yang BARU terbuka, bukan yang diulang
        if (!sudahTerbukaSebelumnya)
            PlayerPrefs.SetInt(KunciBaru(jenisProgres, namaAlat), 1);

        PlayerPrefs.Save();

        if (!sudahTerbukaSebelumnya && OnInfoBaruBerubah != null)
            OnInfoBaruBerubah.Invoke();
    }

    public void TogglePanelBuku()
    {
        gameObject.SetActive(!gameObject.activeSelf);
    }

    public void TutupBuku()
    {
        gameObject.SetActive(false);
    }
}
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [Header("Referensi Text Guide Utama")]
    public TextMeshProUGUI teksGuideUtama;

    [Header("Ukuran Font Guide (berlaku di semua scene)")]
    public float ukuranFontMax = 28f;   // teks pendek
    public float ukuranFontMin = 20f;   // batas mengecil untuk teks panjang

    [Header("Teks Cadangan (kalau GameProgress tidak ada)")]
    [TextArea]
    public string teksDefault = "Jelajahi area sekitar dan berinteraksi dengan objek.";

    [Header("Nama Portal (urutan sama dengan GameProgress: Angklung, Sarone, GesoGeso)")]
    public string[] portalPerLevel = { "Bumi Parahyangan", "Tana Samawa", "Tana Toraja" };

    [Header("Festival")]
    [TextArea]
    public string teksFestival = "Kamu telah berhasil mengembalikan memori kebudayaan! Festival terwujud!";

    [Header("Lama pesan khusus sebelum kembali ke guide (detik)")]
    public float durasiPesan = 3f;

    // Harus sama dengan urutan di GameProgress
    private static readonly string[] urutanAlat = { "Angklung", "Sarone", "GesoGeso" };

    private bool sedangPesan;
    private float pesanSampai;
    private float jadwalSegar;
    private PlayerInventory inventory;
    private NPCCrafting pengrajin;

    void Awake()
    {
        // Singleton pattern sederhana
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        // Font membesar mengisi kotak, tapi tidak melewati batas di atas
        if (teksGuideUtama != null)
        {
            teksGuideUtama.enableAutoSizing = true;
            teksGuideUtama.fontSizeMin = ukuranFontMin;
            teksGuideUtama.fontSizeMax = ukuranFontMax;
            teksGuideUtama.textWrappingMode = TextWrappingModes.Normal;
        }
    }

    // Pesan khusus (saat dekat objek/pohon/NPC)
    public void TampilkanPesan(string pesan)
    {
        sedangPesan = true;

        // Pesan kosong dipakai saat dialog: tahan sampai ada panggilan berikutnya
        pesanSampai = string.IsNullOrEmpty(pesan) ? float.PositiveInfinity : Time.unscaledTime + durasiPesan;

        SetTeks(pesan);
    }

    // Kembali ke guide (diperbarui di Update)
    public void TampilkanDefault()
    {
        sedangPesan = false;
        jadwalSegar = 0f;
    }

    void Update()
    {
        if (sedangPesan)
        {
            if (Time.unscaledTime < pesanSampai) return;
            TampilkanDefault();
        }

        if (Time.unscaledTime < jadwalSegar) return;
        jadwalSegar = Time.unscaledTime + 0.25f;

        SetTeks(AmbilTeksTujuan());
    }

    // Guide ditentukan dari keadaan game saat ini, jadi berganti otomatis
    string AmbilTeksTujuan()
    {
        if (MuseumManager.Instance != null &&
            MuseumManager.Instance.faseAktif == MuseumManager.FaseMuseum.KarnavalRamai)
            return teksFestival;

        if (inventory == null)
            inventory = FindFirstObjectByType<PlayerInventory>();

        GameProgress progres = GameProgress.Instance;
        if (progres == null) return TeksTanpaProgres();

        if (progres.SedangAnimasiCheckpoint)
            return "Alat musik sudah kembali ke etalase!";

        int tahap = progres.CheckpointSelesai;
        if (tahap >= urutanAlat.Length)
            return "Selesaikan tantangan terakhir untuk mewujudkan festival!";

        string alat = urutanAlat[tahap];
        string namaAlat = Rapikan(alat);

        // 4. Alat musik sudah di tangan
        if (inventory != null && inventory.PunyaItem(alat))
            return "Kembali ke museum, lalu kembalikan " + namaAlat + " ke etalase.";

        // 1. Belum berada di daerah alat musik ini
        if (SceneManager.GetActiveScene().name != progres.sceneAlatMusik[tahap])
        {
            string portal = tahap < portalPerLevel.Length ? portalPerLevel[tahap] : namaAlat;
            return "Keluar dari museum, lalu masuk ke portal " + portal + ".";
        }

        if (pengrajin == null || pengrajin.namaAlatMusik != alat)
            pengrajin = CariPengrajin(alat);

        return TeksDiDaerah(alat);
    }

    // Saat Play langsung dari scene daerah (GameProgress belum ada):
    // alat musiknya dikenali dari pengrajin di scene ini
    string TeksTanpaProgres()
    {
        if (pengrajin == null)
            pengrajin = FindFirstObjectByType<NPCCrafting>();

        if (pengrajin == null) return teksDefault;

        string alat = pengrajin.namaAlatMusik;

        if (inventory != null && inventory.PunyaItem(alat))
            return "Kembali ke museum, lalu kembalikan " + Rapikan(alat) + " ke etalase.";

        return TeksDiDaerah(alat);
    }

    string TeksDiDaerah(string alat)
    {
        string namaAlat = Rapikan(alat);

        if (pengrajin == null || inventory == null)
            return "Cari bahan dan pengrajin " + namaAlat + ".";

        if (pengrajin.HasilSiapDiambil)
            return "Ambil " + namaAlat + " yang sudah jadi!";

        if (pengrajin.SedangMerakit)
            return "Tunggu " + namaAlat + " selesai dirakit, lalu bicara dengan pengrajin.";

        // 2. Checklist bahan, diambil dari daftar di NPCCrafting
        bool lengkap = true;
        string daftar = "Kumpulkan bahan " + namaAlat + ":";
        foreach (string bahan in pengrajin.bahanDibutuhkan)
        {
            bool punya = inventory.PunyaItem(bahan);
            if (!punya) lengkap = false;
            daftar += "\n" + (punya ? "[\u2714] " : "[ ] ") + Rapikan(bahan);
        }

        // 3. Bahan lengkap
        if (lengkap)
            return "Cari pengrajin " + namaAlat + " dan dapatkan " + namaAlat + "-mu!";

        // Daftar bahan baru dibuka setelah ngobrol dengan Warga Lokal
        if (PerluBicaraWarga(alat))
            return "Temui Warga Lokal untuk mencari tahu bahan " + namaAlat + ".";

        return daftar;
    }

    // False kalau sudah ngobrol, atau di scene ini tidak ada Warga Lokal untuk alat tersebut
    bool PerluBicaraWarga(string alat)
    {
        // Key harus sama dengan yang disimpan NPCDialog.SelesaiDialog (pakai nama scene)
        string namaScene = SceneManager.GetActiveScene().name;
        if (PlayerPrefs.GetInt(NPCDialog.KunciSudahBicara(namaScene), 0) == 1) return false;

        foreach (NPCDialog npc in FindObjectsByType<NPCDialog>(FindObjectsSortMode.None))
        {
            if (!npc.dikendalikanScriptLain &&
                string.Equals(npc.namaAlatMusikTerkait.Trim(), alat, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    NPCCrafting CariPengrajin(string alat)
    {
        foreach (NPCCrafting npc in FindObjectsByType<NPCCrafting>(FindObjectsSortMode.None))
        {
            if (npc.namaAlatMusik == alat) return npc;
        }
        return null;
    }

    // "BambuApus" -> "Bambu Apus"
    static string Rapikan(string nama)
    {
        return Regex.Replace(nama, "(?<=[a-z])(?=[A-Z])", " ");
    }

    void SetTeks(string pesan)
    {
        if (teksGuideUtama != null) teksGuideUtama.text = pesan;
    }
}
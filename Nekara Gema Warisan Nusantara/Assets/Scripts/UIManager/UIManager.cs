using System.Collections;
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

    // ===== BARU: efek saat guide berganti =====
    [Header("Efek Ganti Guide (supaya pemain ngeh)")]
    [Tooltip("Kotak/panel guide yang berdenyut saat tujuan berganti. Kosongkan = teksnya saja yang berdenyut.")]
    public RectTransform kotakGuide;
    [Tooltip("Label kecil 'TUJUAN BARU!' di atas kotak guide (opsional). Biarkan nonaktif di hierarki.")]
    public GameObject labelTujuanBaru;
    public float durasiLabel = 2.5f;
    [Tooltip("Warna kedip teks saat tujuan berganti.")]
    public Color warnaSorot = new Color(1f, 0.85f, 0.2f);
    public float durasiFadeTeks = 0.15f;
    [Tooltip("Seberapa besar kotak membesar saat tujuan baru.")]
    public float skalaDenyutBesar = 1.12f;
    [Tooltip("Denyut kecil saat checklist bahan bertambah.")]
    public float skalaDenyutKecil = 1.05f;
    [Tooltip("Suara 'ting' saat tujuan baru (opsional).")]
    public AudioSource sumberSuara;
    public AudioClip suaraTujuanBaru;
    // ===== AKHIR BARU =====

    // Harus sama dengan urutan di GameProgress
    private static readonly string[] urutanAlat = { "Angklung", "Sarone", "GesoGeso" };

    private bool sedangPesan;
    private float pesanSampai;
    private float jadwalSegar;
    private PlayerInventory inventory;
    private NPCCrafting pengrajin;

    // ===== BARU: status animasi guide =====
    private enum JenisGanti { Biasa, ProgresChecklist, TujuanBaru }
    private string teksTarget;          // teks yang sedang/akan tampil
    private string teksTujuanTerakhir;  // teks tujuan terakhir (bukan pesan)
    private string kunciTujuan;         // baris pertama teks tujuan, penanda "tahap"
    private Coroutine animasi;
    private Color warnaAsli = Color.white;
    private Vector3 skalaAsli = Vector3.one;
    private float sembunyikanLabelPada;
    // ===== AKHIR BARU =====

    // ===== BARU: kunci tujuan untuk panah petunjuk (lihat TargetPetunjuk.cs) =====
    // null = tidak ada yang ditunjuk (misal saat mencari bahan: biar tetap eksplorasi)
    public string KunciTujuan { get; private set; }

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

            warnaAsli = teksGuideUtama.color;
            skalaAsli = TargetDenyut().localScale;
        }

        if (labelTujuanBaru != null) labelTujuanBaru.SetActive(false);
    }

    void OnDisable()
    {
        if (animasi != null) StopCoroutine(animasi);
        animasi = null;
        ResetEfek();
    }

    // Pesan khusus (saat dekat objek/pohon/NPC)
    public void TampilkanPesan(string pesan)
    {
        sedangPesan = true;

        // Pesan kosong dipakai saat dialog: tahan sampai ada panggilan berikutnya
        pesanSampai = string.IsNullOrEmpty(pesan) ? float.PositiveInfinity : Time.unscaledTime + durasiPesan;

        SetTeks(pesan, false);
    }

    // Kembali ke guide (diperbarui di Update)
    public void TampilkanDefault()
    {
        sedangPesan = false;
        jadwalSegar = 0f;
    }

    void Update()
    {
        if (labelTujuanBaru != null && labelTujuanBaru.activeSelf && Time.unscaledTime >= sembunyikanLabelPada)
            labelTujuanBaru.SetActive(false);

        if (sedangPesan)
        {
            if (Time.unscaledTime < pesanSampai) return;
            TampilkanDefault();
        }

        if (Time.unscaledTime < jadwalSegar) return;
        jadwalSegar = Time.unscaledTime + 0.25f;

        SetTeks(AmbilTeksTujuan(), true);
    }

    // Guide ditentukan dari keadaan game saat ini, jadi berganti otomatis
    string AmbilTeksTujuan()
    {
        KunciTujuan = null;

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

        bool diDaerah = SceneManager.GetActiveScene().name == progres.sceneAlatMusik[tahap];

        // 4. Alat musik sudah di tangan
        if (inventory != null && inventory.PunyaItem(alat))
        {
            KunciTujuan = diDaerah ? "KeMuseum" : "Etalase_" + alat;
            return "Kembali ke museum, lalu kembalikan " + namaAlat + " ke etalase.";
        }

        // 1. Belum berada di daerah alat musik ini
        if (!diDaerah)
        {
            KunciTujuan = "Portal_" + alat;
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
        KunciTujuan = null;

        if (pengrajin == null)
            pengrajin = FindFirstObjectByType<NPCCrafting>();

        if (pengrajin == null) return teksDefault;

        string alat = pengrajin.namaAlatMusik;

        if (inventory != null && inventory.PunyaItem(alat))
        {
            KunciTujuan = "KeMuseum";
            return "Kembali ke museum, lalu kembalikan " + Rapikan(alat) + " ke etalase.";
        }

        return TeksDiDaerah(alat);
    }

    string TeksDiDaerah(string alat)
    {
        string namaAlat = Rapikan(alat);

        if (pengrajin == null || inventory == null)
            return "Cari bahan dan pengrajin " + namaAlat + ".";

        if (pengrajin.HasilSiapDiambil)
        {
            KunciTujuan = "Pengrajin";
            return "Ambil " + namaAlat + " yang sudah jadi!";
        }

        if (pengrajin.SedangMerakit)
        {
            KunciTujuan = "Pengrajin";
            return "Tunggu " + namaAlat + " selesai dirakit, lalu bicara dengan pengrajin.";
        }

        // 2. Checklist bahan, diambil dari daftar di NPCCrafting
        bool lengkap = true;
        string daftar = "Kumpulkan bahan " + namaAlat + ":";
        foreach (string bahan in pengrajin.bahanDibutuhkan)
        {
            bool punya = inventory.PunyaItem(bahan);
            if (!punya) lengkap = false;
            daftar += "\n" + (punya ? "[✔] " : "[ ] ") + Rapikan(bahan);
        }

        // 3. Bahan lengkap
        if (lengkap)
        {
            KunciTujuan = "Pengrajin";
            return "Cari pengrajin " + namaAlat + " dan dapatkan " + namaAlat + "-mu!";
        }

        // Daftar bahan baru dibuka setelah ngobrol dengan Warga Lokal
        if (PerluBicaraWarga(alat))
        {
            KunciTujuan = "Warga";
            return "Temui Warga Lokal untuk mencari tahu bahan " + namaAlat + ".";
        }

        // Mencari bahan: sengaja tidak ditunjuk (eksplorasi)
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

    // ===================== BARU: ganti teks dengan efek =====================

    void SetTeks(string pesan, bool dariTujuan)
    {
        if (teksGuideUtama == null) return;
        if (pesan == teksTarget) return;   // Update memanggil tiap 0.25 dtk: abaikan kalau sama

        bool pertamaKali = teksTarget == null;
        teksTarget = pesan;

        JenisGanti jenis = JenisGanti.Biasa;
        if (dariTujuan)
        {
            string kunci = BarisPertama(pesan);
            if (kunciTujuan != null && kunci != kunciTujuan)
                jenis = JenisGanti.TujuanBaru;              // tahap berubah (portal -> warga -> bahan -> pengrajin ...)
            else if (kunciTujuan != null && pesan != teksTujuanTerakhir)
                jenis = JenisGanti.ProgresChecklist;        // judul sama, isi checklist bertambah

            kunciTujuan = kunci;
            teksTujuanTerakhir = pesan;
        }

        // Teks pertama saat scene dibuka: langsung tampil tanpa animasi
        if (pertamaKali || !isActiveAndEnabled)
        {
            teksGuideUtama.text = pesan;
            return;
        }

        if (animasi != null)
        {
            StopCoroutine(animasi);
            ResetEfek();
        }
        animasi = StartCoroutine(GantiTeks(pesan, jenis));
    }

    IEnumerator GantiTeks(string pesan, JenisGanti jenis)
    {
        // Crossfade: teks lama memudar, teks baru muncul
        yield return FadeTeks(teksGuideUtama.alpha, 0f);
        teksGuideUtama.text = pesan;
        yield return FadeTeks(0f, 1f);

        if (jenis == JenisGanti.TujuanBaru)
        {
            if (labelTujuanBaru != null)
            {
                labelTujuanBaru.SetActive(true);
                sembunyikanLabelPada = Time.unscaledTime + durasiLabel;
            }
            if (sumberSuara != null && suaraTujuanBaru != null)
                sumberSuara.PlayOneShot(suaraTujuanBaru, AudioManager.VolumeSFXEfektif);

            yield return Denyut(skalaDenyutBesar, 1.2f, true);
        }
        else if (jenis == JenisGanti.ProgresChecklist)
        {
            yield return Denyut(skalaDenyutKecil, 0.35f, false);
        }

        animasi = null;
    }

    IEnumerator FadeTeks(float dari, float ke)
    {
        float t = 0f;
        while (t < durasiFadeTeks)
        {
            t += Time.unscaledDeltaTime;
            teksGuideUtama.alpha = Mathf.Lerp(dari, ke, t / durasiFadeTeks);
            yield return null;
        }
        teksGuideUtama.alpha = ke;
    }

    // Membesar sebentar lalu kembali; kalau 'kedip', warna teks berkedip 2x ke warnaSorot
    IEnumerator Denyut(float skalaPuncak, float durasi, bool kedip)
    {
        RectTransform target = TargetDenyut();
        float t = 0f;
        while (t < durasi)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / durasi);

            // denyut terjadi di sepertiga awal
            float s = 1f + (skalaPuncak - 1f) * Mathf.Sin(Mathf.Clamp01(p * 3f) * Mathf.PI);
            target.localScale = skalaAsli * s;

            if (kedip)
            {
                float k = 0.5f - 0.5f * Mathf.Cos(p * Mathf.PI * 4f); // 0 -> 1 -> 0 -> 1 -> 0
                SetWarnaTeks(Color.Lerp(warnaAsli, warnaSorot, k));
            }
            yield return null;
        }
        ResetEfek();
    }

    void ResetEfek()
    {
        if (teksGuideUtama == null) return;
        teksGuideUtama.alpha = 1f;
        SetWarnaTeks(warnaAsli);
        TargetDenyut().localScale = skalaAsli;
    }

    void SetWarnaTeks(Color warna)
    {
        warna.a = teksGuideUtama.alpha;
        teksGuideUtama.color = warna;
    }

    RectTransform TargetDenyut()
    {
        return kotakGuide != null ? kotakGuide : teksGuideUtama.rectTransform;
    }

    static string BarisPertama(string teks)
    {
        if (string.IsNullOrEmpty(teks)) return "";
        int i = teks.IndexOf('\n');
        return i < 0 ? teks : teks.Substring(0, i);
    }
}
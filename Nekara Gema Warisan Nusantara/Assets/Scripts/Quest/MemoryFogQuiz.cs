using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

public class MemoryFogQuiz : MonoBehaviour
{
    [System.Serializable]
    public struct Pertanyaan
    {
        [TextArea(2, 3)]
        public string soal;
        public string[] pilihanJawaban;
        public int indexJawabanBenar;
    }

    [Header("Data Pertanyaan")]
    public Pertanyaan[] daftarPertanyaan;
    private int indexSoalAktif = 0;

    [Header("UI Referensi Teks & Tombol")]
    public TextMeshProUGUI teksSoal;
    public Button[] tombolPilihan;
    public TextMeshProUGUI teksTimer;           // Angka hitung mundur di bar timer (boleh dikosongkan)

    [Header("UI Bar HP")]
    public Slider sliderHpBoss;                 // Bilah HP merah di atas (Kabut Memori)
    public Slider sliderHpPlayer;               // Bilah HP hijau di bawah (Ujang)

    [Header("UI Nama, Angka HP & Bar Timer")]
    public string namaPlayer = "Ujang";
    public string namaBoss = "Kabut Memori";
    public TextMeshProUGUI teksNamaPlayer;      // TMP "Ujang"
    public TextMeshProUGUI teksNamaBoss;        // TMP "Kabut Memori"
    public TextMeshProUGUI teksHpPlayer;        // TMP angka HP Ujang, contoh "100/100"
    public TextMeshProUGUI teksHpBoss;          // TMP angka HP Kabut Memori, contoh "100/100"
    public Slider sliderTimer;                  // Bar timer (pakai aset timer-bar)

    [Header("Referensi Musuh & Ekspresi UI Image")]
    public GameObject objekKabut;
    public Image imageMusuh;
    [Tooltip("Ekspresi datar: dipakai saat awal kuis & saat menunggu jawaban")]
    public Sprite spriteMusuhDatar;
    [Tooltip("Ekspresi happy: dipakai saat jawaban salah / waktu habis")]
    public Sprite spriteMusuhHappy;
    [Tooltip("Ekspresi marah/sakit: dipakai saat jawaban benar")]
    public Sprite spriteMusuhSakit;

    public enum EkspresiMusuh { Datar, Marah, Happy }

    [Header("Animasi Idle Musuh (tanpa aset tambahan)")]
    [Tooltip("Seberapa jauh kabut melayang naik-turun (satuan UI)")]
    public float idleNaikTurun = 8f;
    [Tooltip("Makin besar makin cepat melayangnya")]
    public float idleKecepatan = 1.6f;
    [Tooltip("Efek 'bernapas': kabut sedikit memanjang & menyempit. 0.03 = 3%")]
    public float idleNapas = 0.03f;
    [Tooltip("Kemiringan halus kiri-kanan (derajat). 0 = tidak miring")]
    public float idleMiring = 1.5f;

    [Header("Animasi Musuh Marah (jawaban benar)")]
    [Tooltip("Kekuatan getaran marah (satuan UI)")]
    public float marahGetar = 7f;
    [Tooltip("1.1 = kabut membesar 10% saat marah")]
    public float marahSkala = 1.1f;
    [Tooltip("Goyang miring cepat saat marah (derajat). 0 = tidak miring")]
    public float marahMiring = 3f;
    [Tooltip("Lama 'ledakan' awal marah (getar & membesar paling kuat di awal)")]
    public float durasiPunchMarah = 0.5f;
    public Color warnaMarah = new Color(1f, 0.4f, 0.4f);

    [Header("Animasi Musuh Senang Jahat (jawaban salah / waktu habis)")]
    [Tooltip("Tinggi lompatan 'tertawa' (satuan UI)")]
    public float happyLompat = 14f;
    [Tooltip("Makin besar makin cepat tertawanya")]
    public float happyKecepatan = 10f;
    [Tooltip("Efek memanjang saat naik & gepeng saat turun. 0.12 = 12%")]
    public float happyRegang = 0.12f;
    [Tooltip("Goyang miring kiri-kanan saat tertawa (derajat). 0 = tidak miring")]
    public float happyMiring = 5f;
    public Color warnaHappy = new Color(0.85f, 0.6f, 1f);

    [Tooltip("Makin besar makin cepat berpindah antar ekspresi")]
    public float kecepatanTransisiEkspresi = 8f;

    [Header("Visual Efek Alat Musik (Otomatis Muncul)")]
    public Image imageIkonAlatMusik;    // Tarik UI Image tempat ikon alat musik muncul di kabut
    public Sprite[] spriteAlatMusik;    // URUTAN WAJIB: 0 = Angklung, 1 = Sarone, 2 = Geso-geso
    public Image imageKarakter;         // Tarik objek "Char" (gambar Ujang) ke sini
    [Tooltip("Sisa waktu minimal untuk dapat Level 3. 0.66 = dijawab dalam 10 detik pertama (dari 30)")]
    [Range(0f, 1f)] public float sisaUntukLevel3 = 0.66f;
    [Tooltip("Sisa waktu minimal untuk dapat Level 2. Di bawah ini dapat Level 1")]
    [Range(0f, 1f)] public float sisaUntukLevel2 = 0.33f;
    private SeranganAlatMusik seranganAlatMusik;

    [Header("Suara Alat Musik")]
    [Tooltip("URUTAN sama dengan Sprite Alat Musik: 0 = Angklung, 1 = Sarone, 2 = Geso-geso")]
    public AudioClip[] suaraAlatMusik;
    [Range(0f, 1f)] public float volumeSuaraAlatMusik = 1f;
    [Tooltip("Jeda (detik) antara serangan dimulai dan suara mulai. 0 = langsung.")]
    public float jedaSuaraAlatMusik = 0f;
    private AudioSource sumberSuara;

    [Header("Pengaturan Waktu & HP")]
    public float batasWaktuJawab = 30f;
    private float timerSoal = 0f;
    private bool sedangMenjawab = false;

    [Tooltip("HP awal Kabut Memori. Damage per jawaban benar dihitung otomatis = HP / jumlah soal (5 soal, HP 100 -> 20)")]
    public int maxHpBoss = 100;
    private int currentHpBoss;
    public int maxHpPlayer = 100;
    private int currentHpPlayer;

    [Header("Efek Bar Timer")]
    public float batasGenting = 5f;             // detik terakhir mulai berdenyut
    public Color warnaBarAman = new Color(0.18f, 0.5f, 0.93f);    // biru
    public Color warnaBarTengah = new Color(1f, 0.75f, 0f);       // kuning
    public Color warnaBarGenting = new Color(0.9f, 0.1f, 0.15f);  // merah
    private Image fillTimer;
    private Vector3 skalaAsliTeksTimer = Vector3.one;

    [Header("Animasi Angka Timer")]
    [Tooltip("Seberapa besar angka 'membal' tiap ganti detik (0.5 = membesar 50%)")]
    public float skalaPunchTimer = 0.5f;
    public float durasiPunchTimer = 0.35f;
    [Tooltip("Bar timer bergetar sebesar ini (pixel) di detik-detik genting. 0 = tidak bergetar")]
    public float goyangBarGenting = 2f;

    [Header("Animasi HP Berkurang")]
    [Tooltip("Makin besar makin cepat bar & angka HP menyusut")]
    public float kecepatanHp = 6f;
    public float durasiGoyang = 0.35f;
    public float kekuatanGoyang = 8f;           // dalam pixel
    public float durasiFlashBar = 0.3f;
    public Color warnaFlashBar = Color.white;
    [Tooltip("Kosongkan kalau tidak mau panel Ujang bergetar saat kena damage (default: bar HP Ujang)")]
    public RectTransform panelPlayer;
    public float durasiTeksDamage = 0.9f;
    public float jarakNaikTeksDamage = 60f;
    public Color warnaTeksDamageBoss = new Color(1f, 0.85f, 0.2f);
    public Color warnaTeksDamagePlayer = new Color(1f, 0.3f, 0.3f);

    [Header("Penalti HP Player")]
    [Tooltip("HP player berkurang segini kalau jawaban salah")]
    public int penaltiSalah = 25;
    [Tooltip("HP player berkurang segini kalau waktu habis")]
    public int penaltiWaktuHabis = 30;

    [Header("Pengaturan Warna Tombol")]
    public Color warnaNormal = Color.white;
    public Color warnaBenar = Color.green;
    public Color warnaSalah = Color.red;
    public float durasiFeedback = 1.5f;

    [Header("Sprite Tombol (Opsional, menggantikan warna)")]
    public Sprite spriteNormal;
    public Sprite spriteBenar;
    public Sprite spriteSalah;

    [Header("Animasi Hover Opsi Jawaban")]
    [Tooltip("1.08 = tombol membesar 8% saat kursor di atasnya")]
    public float skalaHover = 1.08f;
    public float durasiHover = 0.12f;
    public Color warnaHover = new Color(1f, 0.95f, 0.75f);

    [Header("Animasi Soal & Tombol")]
    public float kecepatanKetik = 40f;      // huruf per detik
    public float jedaTandaBaca = 0.15f;     // jeda tambahan di . , ! ?
    public float jedaAntarKotak = 0.12f;    // jeda muncul antar kotak jawaban
    public float durasiPop = 0.25f;         // lama animasi pop tiap kotak

    [Header("Kotak Soal Dinamis")]
    [Tooltip("Objek Kotak_Soal (yang punya Image kotaknya). Teks Soal harus jadi ANAK-nya.")]
    public RectTransform kotakSoal;
    public Vector2 paddingSoal = new Vector2(16f, 12f);
    public float lebarMinSoal = 80f;
    public float lebarMaksSoal = 240f;      // lebar maksimal TEKS (kotak = ini + padding)
    public float tinggiMinSoal = 24f;

    [Header("Cutscene Hasil Akhir")]
    [Tooltip("Image layar penuh (anak paling bawah di Quest). Kosongkan kalau tidak mau cutscene.")]
    public Image layarCutscene;
    [Tooltip("Teks di tengah layar, harus ANAK dari layarCutscene.")]
    public TextMeshProUGUI teksCutscene;
    [TextArea(2, 3)] public string teksKalah = "Kabut Memori telah menguasai...";
    [TextArea(2, 3)] public string teksMenang = "Kabut Memori sirna.\nIngatan Nusantara kembali bersinar.";
    public bool tampilkanSkor = true;
    public Color warnaLayarKalah = Color.black;
    public Color warnaTeksKalah = Color.white;
    public Color warnaLayarMenang = new Color(1f, 0.96f, 0.85f);
    public Color warnaTeksMenang = new Color(0.25f, 0.15f, 0.05f);
    public float durasiFade = 1f;               // lama layar memudar masuk
    public float kecepatanKetikCutscene = 15f;  // huruf per detik (lebih pelan dari soal)
    public float jedaTitikCutscene = 0.35f;     // jeda tiap tanda titik, bikin "..." terasa menggantung
    public float durasiTahanCutscene = 1.5f;    // lama teks ditahan setelah selesai diketik

    [Header("Hasil Akhir Kuis")]
    [Tooltip("Nama scene PERSIS seperti di Build Profiles, contoh: 06_Pagelaran...")]
    public string namaSceneMenang = "";     // dituju kalau menang
    [Tooltip("Scene MUSEUM DALAM tempat BossIntroSequence berada (nama persis seperti di Build Profiles). " +
             "Kalau kalah, scene ini dimuat dan boss intro otomatis diputar ulang, lalu lanjut ke level boss lagi.")]
    public string namaSceneKalah = "";      // dituju kalau kalah
    [Tooltip("Hanya dipakai kalau cutscene tidak diisi")]
    public float jedaSebelumPindahScene = 2f;
    [Tooltip("Matikan kalau MuseumManager.MenangKarnaval() sudah memindahkan scene sendiri")]
    public bool pindahSceneMenang = true;
    [Tooltip("Biarkan MATI: kalau kalah, progres crafting/display dipertahankan supaya boss intro dan level boss bisa jalan lagi. " +
             "Kalau dinyalakan, progres crafting direset dan kuis tidak akan aktif lagi setelah kalah.")]
    public bool resetProgresSaatKalah = false;

    [Header("Pilihan Ulangi (setelah kalah)")]
    [Tooltip("Centang = setelah cutscene kalah muncul pertanyaan 'Ulangi?' dengan tombol Ya / Tidak (dibuat lewat kode, tanpa aset). Tidak dicentang = langsung ulang boss intro.")]
    public bool tampilkanPilihanUlang = true;
    [Tooltip("Lama teks cutscene kalah ditahan setelah selesai diketik, supaya sempat dibaca (detik)")]
    public float durasiTahanKalah = 4f;
    public string teksPertanyaanUlang = "Ulangi?";
    public string teksTombolYa = "Ya";
    public string teksTombolTidak = "Tidak";
    [Tooltip("Lama teks kalah memudar keluar, lalu pertanyaan + tombol memudar masuk (detik)")]
    public float durasiFadePilihan = 0.5f;
    [Tooltip("Ukuran tiap tombol (satuan UI canvas)")]
    public Vector2 ukuranTombolUlang = new Vector2(90f, 28f);
    [Tooltip("X = setengah jarak antar tombol dari tengah layar, Y = posisi tombol dari tengah (negatif = ke bawah)")]
    public Vector2 posisiTombolUlang = new Vector2(60f, -40f);
    [Tooltip("Scene MAIN MENU tujuan kalau pemain pilih TIDAK (nama persis seperti di Build Profiles, mis. 00_MainMenu). " +
             "Progres TIDAK direset. Saat pemain Lanjutkan dari main menu, intro boss langsung diputar.")]
    public string namaSceneTidakUlang = "00_MainMenu";
    // Dipakai kalau field di atas kosong / salah diisi scene museum (nilai lama di Inspector tidak ikut berubah)
    const string sceneMainMenuCadangan = "00_MainMenu";

    private int jumlahBenar = 0;
    private int jumlahSalah = 0;

    private Coroutine alurSoal;
    private bool sedangKetik = false;
    private bool lewatiKetik = false;
    private bool kuisSelesai = false;

    // Ukuran asli (scale) tiap objek, dicatat di awal supaya animasi pop tidak mengubah ukuran
    private Vector3[] skalaAsliTombol;
    private Vector3 skalaAsliKotakSoal = Vector3.one;

    // --- Animasi ekspresi & idle musuh ---
    private EkspresiMusuh ekspresiAktif = EkspresiMusuh.Datar;
    private float bobotMarah = 0f;              // 0 -> 1 halus saat masuk ekspresi marah
    private float bobotHappy = 0f;
    private float punchMarah = 0f;              // 1 -> 0 setelah mulai marah
    private RectTransform rtMusuh;
    private Vector2 posAsliMusuh;
    private Vector3 skalaAsliMusuh = Vector3.one;
    private Color warnaAsliMusuh = Color.white;
    private bool musuhSiap = false;

    // --- Animasi hover tombol jawaban ---
    private bool[] sedangHover;
    private float[] progresHover;

    // Referensi Player disimpan di awal (objek nonaktif tidak bisa dicari lagi dengan Find)
    private PlayerMovement playerMove;
    private GameObject playerObj;

    // --- Animasi timer ---
    private float sisaTampil = 0f;
    private int detikTerakhir = -1;
    private float punchTimer = 0f;              // 1 -> 0 setelah tiap ganti detik
    private RectTransform rtSliderTimer;
    private Vector2 posAsliSliderTimer;

    // --- Animasi HP ---
    private float tampilHpBoss;                 // nilai yang tampil (mengejar HP asli secara halus)
    private float tampilHpPlayer;
    private int teksHpBossTerakhir = -1;
    private int teksHpPlayerTerakhir = -1;
    private Image fillHpBoss;
    private Image fillHpPlayer;
    private Color warnaAsliFillBoss = Color.white;
    private Color warnaAsliFillPlayer = Color.white;
    private readonly Dictionary<Component, Coroutine> animAktif = new Dictionary<Component, Coroutine>();
    private readonly Dictionary<RectTransform, Vector2> posAsliGoyang = new Dictionary<RectTransform, Vector2>();

    // Damage ke boss per jawaban benar (dibulatkan ke atas supaya jawaban benar terakhir pasti menghabiskan HP)
    int DamageBossPerBenar
    {
        get { return Mathf.CeilToInt(maxHpBoss / (float)Mathf.Max(1, daftarPertanyaan.Length)); }
    }

    void Start()
    {
        // Pemain pilih TIDAK, keluar ke main menu, lalu Lanjutkan dan mendarat langsung di scene kuis ini:
        // arahkan ke museum dulu supaya intro boss diputar (BossIntroSequence di museum membaca penanda yang sama).
        if (BossIntroSequence.IntroTertunda && !string.IsNullOrEmpty(namaSceneKalah))
        {
            Debug.Log("[Kuis] Intro boss tertunda, dialihkan ke museum dulu: " + namaSceneKalah);
            SceneManager.LoadScene(namaSceneKalah);
            gameObject.SetActive(false);
            return;
        }

        if (MuseumManager.Instance != null)
        {
            bool semuaSelesai = MuseumManager.Instance.sudahCraftingAngklung &&
                                MuseumManager.Instance.sudahCraftingGesoGeso &&
                                MuseumManager.Instance.sudahCraftingSarone;

            if (!semuaSelesai)
            {
                gameObject.SetActive(false);
                return;
            }
        }

        // Komponen animasi serangan (ditambahkan otomatis kalau belum ada)
        seranganAlatMusik = GetComponent<SeranganAlatMusik>();
        if (seranganAlatMusik == null) seranganAlatMusik = gameObject.AddComponent<SeranganAlatMusik>();

        // AudioSource untuk suara alat musik (dibuat otomatis, 2D supaya terdengar penuh)
        sumberSuara = gameObject.AddComponent<AudioSource>();
        sumberSuara.playOnAwake = false;
        sumberSuara.spatialBlend = 0f;

        currentHpBoss = maxHpBoss;
        currentHpPlayer = maxHpPlayer;
        tampilHpBoss = currentHpBoss;
        tampilHpPlayer = currentHpPlayer;
        jumlahBenar = 0;
        jumlahSalah = 0;
        kuisSelesai = false;

        // Simpan referensi Player SEBELUM dinonaktifkan
        playerMove = Object.FindFirstObjectByType<PlayerMovement>();
        playerObj = GameObject.FindWithTag("Player");
        if (playerObj == null && playerMove != null) playerObj = playerMove.gameObject;

        // Layar cutscene disembunyikan sampai kuis selesai
        if (layarCutscene != null) layarCutscene.gameObject.SetActive(false);

        // Catat ukuran asli tombol & kotak soal
        skalaAsliTombol = new Vector3[tombolPilihan.Length];
        for (int i = 0; i < tombolPilihan.Length; i++)
            skalaAsliTombol[i] = tombolPilihan[i].transform.localScale;
        if (kotakSoal != null) skalaAsliKotakSoal = kotakSoal.localScale;

        // Siapkan data hover tiap tombol
        sedangHover = new bool[tombolPilihan.Length];
        progresHover = new float[tombolPilihan.Length];

        // Warna diatur script, jadi efek warna bawaan Button dimatikan
        for (int i = 0; i < tombolPilihan.Length; i++)
        {
            int indexTombol = i;
            tombolPilihan[i].transition = Selectable.Transition.None;
            tombolPilihan[i].onClick.AddListener(() => CekJawaban(indexTombol));
            PasangHover(indexTombol);
        }

        // Nama karakter & musuh
        if (teksNamaPlayer != null) teksNamaPlayer.text = namaPlayer;
        if (teksNamaBoss != null) teksNamaBoss.text = namaBoss;

        // Siapkan bar timer
        if (sliderTimer != null)
        {
            sliderTimer.minValue = 0f;
            sliderTimer.maxValue = batasWaktuJawab;
            sliderTimer.value = batasWaktuJawab;
            sliderTimer.wholeNumbers = false;
            sliderTimer.transition = Selectable.Transition.None;
            sliderTimer.interactable = false;
            if (sliderTimer.fillRect != null) fillTimer = sliderTimer.fillRect.GetComponent<Image>();

            rtSliderTimer = sliderTimer.transform as RectTransform;
            if (rtSliderTimer != null) posAsliSliderTimer = rtSliderTimer.anchoredPosition;
        }
        if (teksTimer != null) skalaAsliTeksTimer = teksTimer.rectTransform.localScale;

        // Siapkan bar HP (nilai awal penuh, fill dicatat untuk efek flash)
        if (sliderHpBoss != null)
        {
            sliderHpBoss.minValue = 0f;
            sliderHpBoss.wholeNumbers = false;
            sliderHpBoss.maxValue = maxHpBoss;
            sliderHpBoss.value = tampilHpBoss;
            if (sliderHpBoss.fillRect != null)
            {
                fillHpBoss = sliderHpBoss.fillRect.GetComponent<Image>();
                if (fillHpBoss != null) warnaAsliFillBoss = fillHpBoss.color;
            }
        }
        if (sliderHpPlayer != null)
        {
            sliderHpPlayer.minValue = 0f;
            sliderHpPlayer.wholeNumbers = false;
            sliderHpPlayer.maxValue = maxHpPlayer;
            sliderHpPlayer.value = tampilHpPlayer;
            if (sliderHpPlayer.fillRect != null)
            {
                fillHpPlayer = sliderHpPlayer.fillRect.GetComponent<Image>();
                if (fillHpPlayer != null) warnaAsliFillPlayer = fillHpPlayer.color;
            }
        }

        UpdateUIStatus();
        AturKarakterDanGerakan(false, false);

        // Catat posisi, ukuran & warna asli musuh (dasar animasi idle / marah / happy)
        if (imageMusuh != null)
        {
            rtMusuh = imageMusuh.rectTransform;
            posAsliMusuh = rtMusuh.anchoredPosition;
            skalaAsliMusuh = rtMusuh.localScale;
            warnaAsliMusuh = imageMusuh.color;
            musuhSiap = true;
        }

        // Ekspresi awal boss: DATAR (melayang idle naik-turun)
        SetEkspresi(EkspresiMusuh.Datar);

        // Sembunyikan ikon alat musik di awal
        if (imageIkonAlatMusik != null) imageIkonAlatMusik.gameObject.SetActive(false);

        TampilkanSoal();
    }

    void Update()
    {
        // Spasi / klik saat teks masih diketik = langsung tampil penuh
        if (sedangKetik && (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)))
        {
            lewatiKetik = true;
        }

        if (sedangMenjawab)
        {
            timerSoal += Time.deltaTime;

            float sisaWaktuHitung = Mathf.Max(0f, batasWaktuJawab - timerSoal);

            UpdateTampilanTimer(sisaWaktuHitung);

            if (timerSoal >= batasWaktuJawab)
            {
                ProsesWaktuHabis();
            }
        }

        AnimasiBarHp();
        AnimasiTimer();
        AnimasiHoverTombol();
        AnimasiMusuh();
    }

    // statusJalan = PlayerMovement aktif, statusTampil = objek Player aktif
    void AturKarakterDanGerakan(bool statusJalan, bool statusTampil)
    {
        // Aktifkan objek dulu, baru atur movement (kalau dimatikan, urutan ini juga aman)
        if (playerObj != null) playerObj.SetActive(statusTampil);
        if (playerMove != null) playerMove.enabled = statusJalan;
    }

    // Kembalikan ekspresi boss ke datar
    void SetEkspresiDatar()
    {
        SetEkspresi(EkspresiMusuh.Datar);
    }

    // Ganti sprite + pilih animasi musuh (datar = idle, marah, happy jahat)
    void SetEkspresi(EkspresiMusuh ekspresi)
    {
        ekspresiAktif = ekspresi;
        if (ekspresi == EkspresiMusuh.Marah) punchMarah = 1f;

        if (imageMusuh == null) return;

        Sprite sprite = null;
        switch (ekspresi)
        {
            case EkspresiMusuh.Datar: sprite = spriteMusuhDatar; break;
            case EkspresiMusuh.Marah: sprite = spriteMusuhSakit; break;
            case EkspresiMusuh.Happy: sprite = spriteMusuhHappy; break;
        }
        if (sprite != null) imageMusuh.sprite = sprite;
    }

    // Semua gerakan musuh digabung di sini (posisi, ukuran, miring, warna) supaya tidak saling bentrok:
    // - Datar : melayang naik-turun + "bernapas" pelan
    // - Marah : bergetar keras + membesar + memerah berkedip
    // - Happy : melompat-lompat seperti tertawa + gepeng/memanjang + keunguan
    void AnimasiMusuh()
    {
        if (!musuhSiap || rtMusuh == null) return;

        float laju = kecepatanTransisiEkspresi * Time.deltaTime;
        bobotMarah = Mathf.MoveTowards(bobotMarah, ekspresiAktif == EkspresiMusuh.Marah ? 1f : 0f, laju);
        bobotHappy = Mathf.MoveTowards(bobotHappy, ekspresiAktif == EkspresiMusuh.Happy ? 1f : 0f, laju);
        punchMarah = Mathf.MoveTowards(punchMarah, 0f, Time.deltaTime / Mathf.Max(0.01f, durasiPunchMarah));

        float t = Time.time;
        Vector2 geser = Vector2.zero;
        float skalaX = 1f;
        float skalaY = 1f;
        float miring = 0f;
        Color warna = warnaAsliMusuh;

        // --- Idle: melayang naik-turun, berayun tipis, bernapas ---
        float bobotIdle = 1f - Mathf.Max(bobotMarah, bobotHappy);
        if (bobotIdle > 0f)
        {
            float naik = Mathf.Sin(t * idleKecepatan);
            float ayun = Mathf.Sin(t * idleKecepatan * 0.5f);
            float napas = Mathf.Sin(t * idleKecepatan * 0.9f) * idleNapas;

            geser += new Vector2(ayun * idleNaikTurun * 0.4f, naik * idleNaikTurun) * bobotIdle;
            skalaY += napas * bobotIdle;
            skalaX -= napas * 0.5f * bobotIdle;
            miring += Mathf.Sin(t * idleKecepatan * 0.6f) * idleMiring * bobotIdle;
        }

        // --- Marah: getar keras di awal, tetap bergetar selama marah ---
        if (bobotMarah > 0f)
        {
            float kekuatan = Mathf.Lerp(0.45f, 1f, punchMarah);
            geser += Random.insideUnitCircle * marahGetar * kekuatan * bobotMarah;

            float membesar = 1f + (marahSkala - 1f) * bobotMarah * (0.7f + 0.3f * punchMarah)
                                + 0.1f * punchMarah * bobotMarah;
            skalaX *= membesar;
            skalaY *= membesar;

            miring += Mathf.Sin(t * 55f) * marahMiring * kekuatan * bobotMarah;

            float kedip = 0.7f + 0.3f * Mathf.Sin(t * 22f);
            warna = Color.Lerp(warna, warnaMarah, bobotMarah * kedip);
        }

        // --- Happy jahat: lompat-lompat tertawa sambil goyang ---
        if (bobotHappy > 0f)
        {
            float tawa = Mathf.Abs(Mathf.Sin(t * happyKecepatan));
            float ayun = Mathf.Sin(t * happyKecepatan * 0.5f);

            geser += new Vector2(ayun * happyLompat * 0.5f, tawa * happyLompat) * bobotHappy;

            float regang = (tawa - 0.5f) * happyRegang * bobotHappy;
            skalaY += regang;
            skalaX -= regang * 0.7f;

            miring += ayun * happyMiring * bobotHappy;
            warna = Color.Lerp(warna, warnaHappy, bobotHappy * 0.7f);
        }

        rtMusuh.anchoredPosition = posAsliMusuh + geser;
        rtMusuh.localScale = new Vector3(skalaAsliMusuh.x * skalaX, skalaAsliMusuh.y * skalaY, skalaAsliMusuh.z);
        rtMusuh.localRotation = Quaternion.Euler(0f, 0f, miring);
        imageMusuh.color = warna;
    }

    void TampilkanSoal()
    {
        timerSoal = 0f;
        sedangMenjawab = false; // timer baru jalan setelah semua kotak jawaban muncul

        if (daftarPertanyaan.Length == 0)
        {
            Debug.LogWarning("Daftar pertanyaan kosong di Inspector (Memory Fog Quiz > Data Pertanyaan).");
            return;
        }
        if (indexSoalAktif >= daftarPertanyaan.Length) indexSoalAktif = 0;

        if (alurSoal != null) StopCoroutine(alurSoal);
        alurSoal = StartCoroutine(AlurTampilSoal(daftarPertanyaan[indexSoalAktif]));
    }

    IEnumerator AlurTampilSoal(Pertanyaan p)
    {
        // 1. Sembunyikan semua kotak jawaban dulu
        for (int i = 0; i < tombolPilihan.Length; i++)
        {
            tombolPilihan[i].transform.localScale = skalaAsliTombol[i];
            tombolPilihan[i].gameObject.SetActive(false);
            sedangHover[i] = false;
            progresHover[i] = 0f;
        }

        detikTerakhir = -1; // paksa angka timer "pop" saat soal baru muncul
        UpdateTampilanTimer(batasWaktuJawab); // bar timer penuh lagi tiap soal baru

        // 2. Siapkan soal: kotak menyesuaikan isi, lalu muncul dengan efek pop
        teksSoal.text = p.soal.Replace('\u00A0', ' ');
        teksSoal.maxVisibleCharacters = 0;

        if (kotakSoal != null)
        {
            AturUkuranKotakSoal();                                        // kotak pas dengan isi soal
            StartCoroutine(PopTombol(kotakSoal, skalaAsliKotakSoal));     // efek pop yang sama dengan tombol
            yield return new WaitForSeconds(durasiPop * 0.6f);
        }

        teksSoal.ForceMeshUpdate();

        // 3. Ketik soal huruf per huruf
        TMP_TextInfo info = teksSoal.textInfo;
        int total = info.characterCount;
        float jedaHuruf = 1f / Mathf.Max(1f, kecepatanKetik);
        float sisaJeda = 0f;
        int tampil = 0;

        sedangKetik = true;
        lewatiKetik = false;
        while (tampil < total && !lewatiKetik)
        {
            sisaJeda -= Time.deltaTime;
            while (sisaJeda <= 0f && tampil < total)
            {
                tampil++;
                char huruf = info.characterInfo[tampil - 1].character;
                sisaJeda += jedaHuruf;
                if (huruf == '.' || huruf == ',' || huruf == '!' || huruf == '?') sisaJeda += jedaTandaBaca;
            }
            teksSoal.maxVisibleCharacters = tampil;
            yield return null;
        }
        teksSoal.maxVisibleCharacters = 99999;
        sedangKetik = false;

        yield return new WaitForSeconds(0.2f);

        // 4. Kotak jawaban muncul satu per satu
        for (int i = 0; i < tombolPilihan.Length; i++)
        {
            if (i >= p.pilihanJawaban.Length) continue;

            TerapkanVisualTombol(i, spriteNormal, warnaNormal);
            tombolPilihan[i].interactable = false;

            TextMeshProUGUI teksTombol = tombolPilihan[i].GetComponentInChildren<TextMeshProUGUI>();
            if (teksTombol != null) teksTombol.text = p.pilihanJawaban[i];

            tombolPilihan[i].gameObject.SetActive(true);
            StartCoroutine(PopTombol(tombolPilihan[i].transform, skalaAsliTombol[i]));

            yield return new WaitForSeconds(jedaAntarKotak);
        }

        yield return new WaitForSeconds(durasiPop);

        // 5. Semua siap: tombol bisa diklik, timer mulai
        for (int i = 0; i < tombolPilihan.Length; i++)
        {
            if (tombolPilihan[i].gameObject.activeSelf) tombolPilihan[i].interactable = true;
        }

        timerSoal = 0f;
        sedangMenjawab = true;
    }

    // Pecah teks jadi beberapa baris sesuai lebar maksimal
    string BungkusManual(string isi, float lebarMaks)
    {
        teksSoal.textWrappingMode = TextWrappingModes.NoWrap;
        string[] kata = isi.Replace("\n", " ").Split(' ');
        string baris = "";
        string hasil = "";

        foreach (string k in kata)
        {
            string coba = baris.Length == 0 ? k : baris + " " + k;
            float w = teksSoal.GetPreferredValues(coba).x;
            if (w > lebarMaks && baris.Length > 0)
            {
                hasil += baris + "\n";
                baris = k;
            }
            else baris = coba;
        }
        return hasil + baris;
    }

    // Ukur soal (dengan semua huruf dihitung), lalu sesuaikan kotak Soal
    void AturUkuranKotakSoal()
    {
        RectTransform rtTeks = teksSoal.rectTransform;
        if (teksSoal.transform.parent != kotakSoal) teksSoal.transform.SetParent(kotakSoal, false);
        rtTeks.localScale = Vector3.one;

        int visibleLama = teksSoal.maxVisibleCharacters;
        teksSoal.maxVisibleCharacters = 99999;
        teksSoal.overflowMode = TextOverflowModes.Overflow;
        teksSoal.alignment = TextAlignmentOptions.Center;
        teksSoal.enableAutoSizing = false;

        teksSoal.text = BungkusManual(teksSoal.text, lebarMaksSoal);

        Vector2 ukuran = teksSoal.GetPreferredValues(teksSoal.text);
        float lebar = Mathf.Max(Mathf.Ceil(ukuran.x) + 4f, lebarMinSoal);
        float tinggi = Mathf.Max(Mathf.Ceil(ukuran.y), tinggiMinSoal);

        kotakSoal.sizeDelta = new Vector2(lebar + paddingSoal.x, tinggi + paddingSoal.y);

        rtTeks.anchorMin = Vector2.zero;
        rtTeks.anchorMax = Vector2.one;
        rtTeks.pivot = new Vector2(0.5f, 0.5f);
        rtTeks.offsetMin = paddingSoal * 0.5f;
        rtTeks.offsetMax = -paddingSoal * 0.5f;

        Canvas.ForceUpdateCanvases();
        teksSoal.ForceMeshUpdate(true, true);

        teksSoal.maxVisibleCharacters = visibleLama;
    }

    // Pop dari 0 menuju ukuran asli objek (skalaAkhir), bukan selalu 1
    IEnumerator PopTombol(Transform t, Vector3 skalaAkhir)
    {
        t.localScale = Vector3.zero;
        float waktu = 0f;
        while (waktu < durasiPop)
        {
            waktu += Time.deltaTime;
            float n = Mathf.Clamp01(waktu / durasiPop);
            t.localScale = skalaAkhir * EaseOutBack(n);
            yield return null;
        }
        t.localScale = skalaAkhir;
    }

    // Membesar sedikit melebihi 1 lalu mengendap (kesan "pop")
    float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    // Ganti sprite kalau disediakan, kalau tidak ganti warna
    void TerapkanVisualTombol(int index, Sprite sprite, Color warna)
    {
        if (index < 0 || index >= tombolPilihan.Length) return;

        Image img = tombolPilihan[index].GetComponent<Image>();
        if (img == null) return;

        if (sprite != null)
        {
            img.sprite = sprite;
            img.color = Color.white;
        }
        else
        {
            if (spriteNormal != null) img.sprite = spriteNormal;
            img.color = warna;
        }
    }

    // ================== HOVER TOMBOL JAWABAN ==================

    // Daftarkan event kursor masuk/keluar ke tombol (tanpa perlu setting manual di Inspector)
    void PasangHover(int index)
    {
        GameObject go = tombolPilihan[index].gameObject;
        EventTrigger trigger = go.GetComponent<EventTrigger>();
        if (trigger == null) trigger = go.AddComponent<EventTrigger>();

        EventTrigger.Entry masuk = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        masuk.callback.AddListener(_ => sedangHover[index] = true);
        trigger.triggers.Add(masuk);

        EventTrigger.Entry keluar = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        keluar.callback.AddListener(_ => sedangHover[index] = false);
        trigger.triggers.Add(keluar);
    }

    // Tombol membesar halus + warna menghangat saat dihover (hanya saat soal bisa dijawab)
    void AnimasiHoverTombol()
    {
        if (tombolPilihan == null || progresHover == null) return;

        for (int i = 0; i < tombolPilihan.Length; i++)
        {
            if (!tombolPilihan[i].gameObject.activeSelf) continue;

            float sebelum = progresHover[i];
            float target = (sedangMenjawab && sedangHover[i]) ? 1f : 0f;
            progresHover[i] = Mathf.MoveTowards(progresHover[i], target, Time.deltaTime / Mathf.Max(0.01f, durasiHover));

            // Hanya sentuh scale kalau hover sedang aktif / baru selesai, supaya tidak bentrok dengan animasi pop
            if (sebelum > 0f || progresHover[i] > 0f)
            {
                float n = Mathf.SmoothStep(0f, 1f, progresHover[i]);
                tombolPilihan[i].transform.localScale = skalaAsliTombol[i] * Mathf.Lerp(1f, skalaHover, n);
            }

            // Warna hover hanya saat tombol masih normal (belum dijawab)
            if (sedangMenjawab)
            {
                Image img = tombolPilihan[i].GetComponent<Image>();
                if (img != null)
                {
                    Color dasar = spriteNormal != null ? Color.white : warnaNormal;
                    img.color = Color.Lerp(dasar, warnaHover, progresHover[i]);
                }
            }
        }
    }

    // ================== JAWABAN ==================

    public void CekJawaban(int pilihanPemain)
    {
        if (!sedangMenjawab) return;
        sedangMenjawab = false;

        // Angka timer berhenti beranimasi & kembali ke ukuran normal saat sudah dijawab
        punchTimer = 0f;
        if (teksTimer != null)
        {
            teksTimer.rectTransform.localScale = skalaAsliTeksTimer;
            teksTimer.rectTransform.localRotation = Quaternion.identity;
        }

        float waktuPilihan = timerSoal;
        Pertanyaan p = daftarPertanyaan[indexSoalAktif];

        foreach (Button btn in tombolPilihan) btn.interactable = false;

        bool apakahBenar = (pilihanPemain == p.indexJawabanBenar);

        if (apakahBenar)
        {
            jumlahBenar++;

            // Jawaban benar: HP Boss berkurang saat serangan alat musik kena (lihat AlurSerangan)
            TerapkanVisualTombol(pilihanPemain, spriteBenar, warnaBenar);

            Debug.Log($"Benar dalam {waktuPilihan:F1} detik! {namaBoss} kesakitan.");
        }
        else
        {
            jumlahSalah++;

            // Jawaban salah: HANYA HP Player yang berkurang, HP Boss tetap
            UbahHpPlayer(-penaltiSalah);
            TerapkanVisualTombol(pilihanPemain, spriteSalah, warnaSalah);
            TerapkanVisualTombol(p.indexJawabanBenar, spriteBenar, warnaBenar);

            // Jawaban salah -> boss HAPPY (senang jahat)
            SetEkspresi(EkspresiMusuh.Happy);

            Debug.Log($"Salah! HP {namaPlayer} berkurang.");
        }

        UpdateUIStatus();

        if (apakahBenar) StartCoroutine(AlurSerangan(waktuPilihan));
        else StartCoroutine(ResetEkspresiDanLanjutSoal());
    }

    // Ubah HP player dan jaga tetap di rentang 0..max (efek damage muncul kalau HP berkurang)
    void UbahHpPlayer(int delta)
    {
        int sebelum = currentHpPlayer;
        currentHpPlayer = Mathf.Clamp(currentHpPlayer + delta, 0, maxHpPlayer);

        int hilang = sebelum - currentHpPlayer;
        if (hilang > 0) EfekKenaDamage(false, hilang);
    }

    // Kurangi HP boss (efek damage ikut muncul)
    void UbahHpBoss(int jumlah)
    {
        int sebelum = currentHpBoss;
        currentHpBoss = Mathf.Max(0, currentHpBoss - jumlah);

        int hilang = sebelum - currentHpBoss;
        if (hilang > 0) EfekKenaDamage(true, hilang);
    }

    // Makin cepat menjawab, makin tinggi level alat musiknya
    int TentukanLevelAlatMusik(float waktuPilihan)
    {
        float sisa = 1f - Mathf.Clamp01(waktuPilihan / batasWaktuJawab);

        if (sisa >= sisaUntukLevel3) return 3;  // Geso-geso
        if (sisa >= sisaUntukLevel2) return 2;  // Sarone
        return 1;                               // Angklung
    }

    // Mainkan suara alat musik sesuai level (1 = Angklung, 2 = Sarone, 3 = Geso-geso)
    void MainkanSuaraAlatMusik(int level)
    {
        int i = level - 1;
        if (sumberSuara == null || suaraAlatMusik == null) return;
        if (i < 0 || i >= suaraAlatMusik.Length || suaraAlatMusik[i] == null) return;

        // Ikut slider 'Sound Effects' terakhir yang diatur pemain (scene ini tidak punya slider sendiri)
        sumberSuara.PlayOneShot(suaraAlatMusik[i], volumeSuaraAlatMusik * AudioManager.VolumeSFXEfektif);
    }

    IEnumerator MainkanSuaraDenganJeda(int level)
    {
        if (jedaSuaraAlatMusik > 0f) yield return new WaitForSeconds(jedaSuaraAlatMusik);
        MainkanSuaraAlatMusik(level);
    }

    // Animasi serangan dulu, baru HP boss berkurang & boss marah, lalu lanjut soal
    IEnumerator AlurSerangan(float waktuPilihan)
    {
        int level = TentukanLevelAlatMusik(waktuPilihan);

        System.Action saatKena = () =>
        {
            UbahHpBoss(DamageBossPerBenar);
            SetEkspresi(EkspresiMusuh.Marah);
        };

        Sprite sprite = (spriteAlatMusik != null && spriteAlatMusik.Length >= level) ? spriteAlatMusik[level - 1] : null;

        if (sprite != null && imageIkonAlatMusik != null && imageKarakter != null && imageMusuh != null)
        {
            TextMeshProUGUI contohTeks = teksNamaBoss != null ? teksNamaBoss : teksSoal;

            // Suara alat musik berbunyi bersamaan dengan animasi serangan
            StartCoroutine(MainkanSuaraDenganJeda(level));

            yield return seranganAlatMusik.Mainkan(level, imageIkonAlatMusik, sprite, imageKarakter,
                                                   imageMusuh, contohTeks, saatKena);
        }
        else
        {
            Debug.LogWarning("Animasi serangan dilewati: cek Image Ikon Alat Musik, Image Karakter, Image Musuh, dan 3 Sprite Alat Musik di Inspector.");
            MainkanSuaraAlatMusik(level);
            saatKena();
        }

        yield return ResetEkspresiDanLanjutSoal();
    }

    void ProsesWaktuHabis()
    {
        sedangMenjawab = false;
        jumlahSalah++; // waktu habis dihitung salah
        UbahHpPlayer(-penaltiWaktuHabis);
        Debug.Log("Waktu Habis!");

        UpdateTampilanTimer(0f);

        foreach (Button btn in tombolPilihan) btn.interactable = false;

        // Tunjukkan jawaban yang benar supaya pemain belajar
        Pertanyaan p = daftarPertanyaan[indexSoalAktif];
        TerapkanVisualTombol(p.indexJawabanBenar, spriteBenar, warnaBenar);

        // Waktu habis dihitung salah -> boss HAPPY (senang jahat)
        SetEkspresi(EkspresiMusuh.Happy);

        UpdateUIStatus();
        StartCoroutine(ResetEkspresiDanLanjutSoal());
    }

    IEnumerator ResetEkspresiDanLanjutSoal()
    {
        yield return new WaitForSeconds(durasiFeedback);

        // Sembunyikan lagi ikon alat musik untuk soal berikutnya
        if (imageIkonAlatMusik != null) imageIkonAlatMusik.gameObject.SetActive(false);

        // Setelah feedback, ekspresi boss kembali DATAR
        SetEkspresiDatar();

        // HP player habis -> kalah langsung, tanpa menunggu soal habis
        if (currentHpPlayer <= 0)
        {
            StartCoroutine(SelesaiKuis(false));
            yield break;
        }

        // HP boss habis -> menang langsung
        if (currentHpBoss <= 0)
        {
            StartCoroutine(SelesaiKuis(true));
            yield break;
        }

        indexSoalAktif++;

        if (indexSoalAktif >= daftarPertanyaan.Length)
        {
            // Semua soal sudah dijawab -> menang kalau benar lebih banyak (seri dihitung kalah)
            StartCoroutine(SelesaiKuis(jumlahBenar > jumlahSalah));
        }
        else
        {
            TampilkanSoal();
        }
    }

    IEnumerator SelesaiKuis(bool menang)
    {
        if (kuisSelesai) yield break; // cegah dipanggil dua kali
        kuisSelesai = true;

        sedangMenjawab = false;
        int totalSoal = daftarPertanyaan.Length;

        Debug.Log(menang ? "Kabut Memori Musnah!" : "Pemain Kalah!");

        if (layarCutscene != null && teksCutscene != null)
        {
            yield return JalankanCutscene(menang, totalSoal);
        }
        else
        {
            // Cadangan: pesan sederhana di kotak soal kalau cutscene belum disiapkan
            for (int i = 0; i < tombolPilihan.Length; i++) tombolPilihan[i].gameObject.SetActive(false);
            if (teksTimer != null) teksTimer.text = "";

            teksSoal.text = menang
                ? $"Kabut Memori sirna!\nBenar {jumlahBenar} dari {totalSoal}."
                : $"Ingatanmu masih kabur...\nBenar {jumlahBenar} dari {totalSoal}. Ulangi dari awal.";
            teksSoal.maxVisibleCharacters = 99999;
            if (kotakSoal != null) AturUkuranKotakSoal();

            yield return new WaitForSeconds(jedaSebelumPindahScene);
        }

        if (menang)
        {
            BossIntroSequence.HapusIntroTertunda();
            AturKarakterDanGerakan(true, true);
            if (objekKabut != null) objekKabut.SetActive(false);

            if (MuseumManager.Instance != null)
            {
                MuseumManager.Instance.MenangKarnaval();
            }

            if (pindahSceneMenang) PindahScene(namaSceneMenang);
            else gameObject.SetActive(false);
        }
        else
        {
            // Kalah: tanya dulu "Ulangi?" di layar hitam cutscene.
            //  - YA    : balik ke museum dalam, BossIntroSequence otomatis memutar ulang intro boss
            //            lalu lanjut ke level boss lagi. Progres crafting/display TIDAK direset.
            //  - TIDAK : progres TIDAK direset. Intro boss ditandai "tertunda", lalu ke main menu ('namaSceneTidakUlang').
            //            Saat pemain Lanjutkan, BossIntroSequence di museum langsung memutar intro boss.
            bool ulangi = true;
            if (tampilkanPilihanUlang && layarCutscene != null && teksCutscene != null)
                yield return TanyaUlangi(pilihan => ulangi = pilihan);

            if (ulangi)
            {
                BossIntroSequence.HapusIntroTertunda();   // intro diputar lewat ulangDariKalah, bukan penanda
                if (resetProgresSaatKalah) ResetProgresMuseum();
                BossIntroSequence.ulangDariKalah = true;
                PindahScene(namaSceneKalah);
            }
            else
            {
                // Progres tetap penuh. Tandai supaya intro boss langsung main saat pemain Lanjutkan.
                // Tujuan HARUS main menu. Kalau Inspector masih berisi scene museum / kosong, pakai cadangan,
                // kalau tidak intro boss langsung main lagi di museum (penanda sudah terpasang).
                string tujuan = namaSceneTidakUlang;
                if (string.IsNullOrEmpty(tujuan) || tujuan == namaSceneKalah ||
                    tujuan.ToLower().Contains("museum"))
                {
                    Debug.LogWarning("[Kuis] 'Nama Scene Tidak Ulang' kosong / berisi scene museum ('" + tujuan +
                                     "'). Mungkin tertukar dengan 'Nama Scene Kalah'. Dipakai cadangan: " + sceneMainMenuCadangan);
                    tujuan = sceneMainMenuCadangan;
                }

                BossIntroSequence.TandaiIntroTertunda();

                if (Application.CanStreamedLevelBeLoaded(tujuan))
                {
                    Debug.Log("[Kuis] Pilih TIDAK, pindah ke: " + tujuan);
                    PindahScene(tujuan);
                }
                else
                {
                    Debug.LogWarning("[Kuis] Scene '" + tujuan + "' tidak ada di Build Profiles. Pindah ke scene index 0.");
                    SceneManager.LoadScene(0);
                }
            }
        }
    }

    // Layar memudar masuk -> teks diketik -> ditahan sebentar
    IEnumerator JalankanCutscene(bool menang, int totalSoal)
    {
        Color warnaLayar = menang ? warnaLayarMenang : warnaLayarKalah;
        Color warnaTeks = menang ? warnaTeksMenang : warnaTeksKalah;

        string isi = menang ? teksMenang : teksKalah;
        if (tampilkanSkor)
            isi += $"\n\nBenar {jumlahBenar} dari {totalSoal}";

        // Sembunyikan timer, siapkan layar dan teks
        if (teksTimer != null) teksTimer.text = "";

        teksCutscene.text = isi;
        teksCutscene.color = warnaTeks;
        teksCutscene.maxVisibleCharacters = 0;

        layarCutscene.color = new Color(warnaLayar.r, warnaLayar.g, warnaLayar.b, 0f);
        layarCutscene.gameObject.SetActive(true);

        // 1. Layar memudar masuk
        float waktu = 0f;
        while (waktu < durasiFade)
        {
            waktu += Time.deltaTime;
            float a = Mathf.Clamp01(waktu / Mathf.Max(0.01f, durasiFade));
            layarCutscene.color = new Color(warnaLayar.r, warnaLayar.g, warnaLayar.b, a);
            yield return null;
        }
        layarCutscene.color = new Color(warnaLayar.r, warnaLayar.g, warnaLayar.b, 1f);

        yield return new WaitForSeconds(0.5f);

        // 2. Ketik teks (spasi / klik = lewati)
        teksCutscene.ForceMeshUpdate();
        TMP_TextInfo info = teksCutscene.textInfo;
        int total = info.characterCount;
        float jedaHuruf = 1f / Mathf.Max(1f, kecepatanKetikCutscene);
        float sisaJeda = 0f;
        int tampil = 0;

        sedangKetik = true;
        lewatiKetik = false;
        while (tampil < total && !lewatiKetik)
        {
            sisaJeda -= Time.deltaTime;
            while (sisaJeda <= 0f && tampil < total)
            {
                tampil++;
                char huruf = info.characterInfo[tampil - 1].character;
                sisaJeda += jedaHuruf;
                if (huruf == '.') sisaJeda += jedaTitikCutscene; // titik-titik terasa menggantung
            }
            teksCutscene.maxVisibleCharacters = tampil;
            yield return null;
        }
        teksCutscene.maxVisibleCharacters = 99999;
        sedangKetik = false;

        // 3. Tahan sebentar sebelum pindah scene
        yield return new WaitForSeconds(menang ? durasiTahanCutscene : durasiTahanKalah);
    }

    // Layar hitam yang sama dengan cutscene: teks kalah memudar, lalu muncul "Ulangi?" + tombol Ya / Tidak.
    // Semua dibuat lewat kode, jadi tidak perlu aset atau objek baru di scene.
    IEnumerator TanyaUlangi(System.Action<bool> hasil)
    {
        // 1. Teks kalah memudar keluar
        yield return FadeTeksCutscene(1f, 0f, durasiFadePilihan);

        // 2. Ganti jadi pertanyaan (masih transparan)
        teksCutscene.text = teksPertanyaanUlang;
        teksCutscene.maxVisibleCharacters = 99999;
        teksCutscene.alpha = 0f;

        // 3. Wadah + tombol dibuat di bawah layar cutscene
        GameObject wadah = new GameObject("PilihanUlangi", typeof(RectTransform), typeof(CanvasGroup));
        wadah.transform.SetParent(layarCutscene.transform, false);
        RectTransform rtWadah = wadah.GetComponent<RectTransform>();
        rtWadah.anchorMin = Vector2.zero;
        rtWadah.anchorMax = Vector2.one;
        rtWadah.offsetMin = Vector2.zero;
        rtWadah.offsetMax = Vector2.zero;
        CanvasGroup grup = wadah.GetComponent<CanvasGroup>();
        grup.alpha = 0f;

        int pilihan = -1; // 1 = Ya, 0 = Tidak
        Button tombolYa = BuatTombolUlang(wadah.transform, teksTombolYa,
                                          new Vector2(-posisiTombolUlang.x, posisiTombolUlang.y));
        Button tombolTidak = BuatTombolUlang(wadah.transform, teksTombolTidak,
                                             new Vector2(posisiTombolUlang.x, posisiTombolUlang.y));
        tombolYa.onClick.AddListener(() => pilihan = 1);
        tombolTidak.onClick.AddListener(() => pilihan = 0);

        // Pastikan kursor terlihat supaya tombol bisa diklik
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        // 4. Pertanyaan dan tombol memudar masuk
        float waktu = 0f;
        while (waktu < durasiFadePilihan)
        {
            waktu += Time.deltaTime;
            float a = Mathf.Clamp01(waktu / Mathf.Max(0.01f, durasiFadePilihan));
            teksCutscene.alpha = a;
            grup.alpha = a;
            yield return null;
        }
        teksCutscene.alpha = 1f;
        grup.alpha = 1f;

        // 5. Tunggu pemain memilih
        while (pilihan < 0) yield return null;

        // Cegah klik ganda
        tombolYa.interactable = false;
        tombolTidak.interactable = false;
        Destroy(wadah);

        hasil(pilihan == 1);
    }

    IEnumerator FadeTeksCutscene(float dari, float ke, float durasi)
    {
        float waktu = 0f;
        while (waktu < durasi)
        {
            waktu += Time.deltaTime;
            teksCutscene.alpha = Mathf.Lerp(dari, ke, Mathf.Clamp01(waktu / Mathf.Max(0.01f, durasi)));
            yield return null;
        }
        teksCutscene.alpha = ke;
    }

    // Tombol polos (kotak putih transparan + teks) tanpa aset; hover/klik lewat ColorBlock bawaan Button
    Button BuatTombolUlang(Transform induk, string label, Vector2 posisi)
    {
        GameObject go = new GameObject("Tombol_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(induk, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = ukuranTombolUlang;
        rt.anchoredPosition = posisi;

        Image img = go.GetComponent<Image>();
        img.color = Color.white;   // warna sebenarnya diatur ColorBlock di bawah

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = new Color(1f, 1f, 1f, 0.12f);
        cb.highlightedColor = new Color(1f, 1f, 1f, 0.35f);
        cb.pressedColor = new Color(1f, 1f, 1f, 0.55f);
        cb.selectedColor = new Color(1f, 1f, 1f, 0.12f);
        cb.disabledColor = new Color(1f, 1f, 1f, 0.05f);
        cb.fadeDuration = 0.1f;
        btn.colors = cb;

        GameObject lg = new GameObject("Label", typeof(RectTransform));
        lg.transform.SetParent(go.transform, false);
        TextMeshProUGUI t = lg.AddComponent<TextMeshProUGUI>();
        t.font = teksCutscene.font;
        t.text = label;
        t.alignment = TextAlignmentOptions.Center;
        t.color = warnaTeksKalah;
        t.fontSize = Mathf.Max(8f, teksCutscene.fontSize * 0.8f);
        t.raycastTarget = false;
        RectTransform rtl = t.rectTransform;
        rtl.anchorMin = Vector2.zero;
        rtl.anchorMax = Vector2.one;
        rtl.offsetMin = Vector2.zero;
        rtl.offsetMax = Vector2.zero;

        return btn;
    }

    // Buang penanda sisa saat testing di Editor (PlayerPrefs tetap tersimpan antar sesi Play)
    [ContextMenu("Hapus penanda intro tertunda")]
    void MenuHapusIntroTertunda()
    {
        BossIntroSequence.HapusIntroTertunda();
        Debug.Log("[Kuis] Penanda intro tertunda dihapus.");
    }

    // Reset progress crafting supaya pemain mengulang dari awal
    void ResetProgresMuseum()
    {
        if (MuseumManager.Instance == null) return;

        MuseumManager.Instance.sudahCraftingAngklung = false;
        MuseumManager.Instance.sudahCraftingGesoGeso = false;
        MuseumManager.Instance.sudahCraftingSarone = false;
    }

    void PindahScene(string namaScene)
    {
        if (string.IsNullOrEmpty(namaScene))
        {
            Debug.LogError("Nama scene tujuan belum diisi di Inspector (Memory Fog Quiz > Hasil Akhir Kuis).");
            return;
        }
        SceneManager.LoadScene(namaScene);
    }

    // ================== TIMER ==================

    // Isi bar & angka timer. Animasi "pop" tiap ganti detik dijalankan di AnimasiTimer()
    void UpdateTampilanTimer(float sisa)
    {
        sisaTampil = sisa;

        float persen = Mathf.Clamp01(sisa / batasWaktuJawab);
        bool genting = sisa > 0f && sisa <= batasGenting;
        float denyut = genting ? sisa - Mathf.Floor(sisa) : 0f; // 1 -> 0 tiap detik

        // Ganti detik -> picu animasi pop
        int detik = Mathf.CeilToInt(sisa);
        if (detik != detikTerakhir)
        {
            detikTerakhir = detik;
            punchTimer = 1f;
        }

        if (sliderTimer != null) sliderTimer.value = sisa;

        if (fillTimer != null)
        {
            // Aman (biru) -> tengah (kuning) -> genting (merah)
            Color warna = persen > 0.5f
                ? Color.Lerp(warnaBarTengah, warnaBarAman, (persen - 0.5f) * 2f)
                : Color.Lerp(warnaBarGenting, warnaBarTengah, persen * 2f);
            if (genting) warna = Color.Lerp(warnaBarGenting, Color.white, denyut * 0.5f);

            fillTimer.color = warna;
            fillTimer.enabled = sisa > 0f;
        }

        if (teksTimer != null)
        {
            teksTimer.text = detik.ToString();
            teksTimer.color = sisa <= batasGenting ? Color.yellow : Color.white;
        }
    }

    // Angka membal tiap ganti detik; di detik genting lebih besar, bergoyang, dan bar ikut bergetar
    void AnimasiTimer()
    {
        bool genting = sedangMenjawab && sisaTampil > 0f && sisaTampil <= batasGenting;

        if (rtSliderTimer != null)
        {
            Vector2 getar = (genting && goyangBarGenting > 0f) ? Random.insideUnitCircle * goyangBarGenting : Vector2.zero;
            rtSliderTimer.anchoredPosition = posAsliSliderTimer + getar;
        }

        if (teksTimer == null) return;

        if (punchTimer > 0f)
            punchTimer = Mathf.Max(0f, punchTimer - Time.deltaTime / Mathf.Max(0.01f, durasiPunchTimer));

        float kekuatan = skalaPunchTimer * (genting ? 1.6f : 1f);
        float skala = 1f + kekuatan * punchTimer * punchTimer;   // besar -> mengecil halus ke ukuran normal
        float miring = genting ? Mathf.Sin(Time.time * 50f) * 5f * punchTimer : 0f;

        teksTimer.rectTransform.localScale = skalaAsliTeksTimer * skala;
        teksTimer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, miring);
    }

    // ================== HP ==================

    void UpdateUIStatus()
    {
        // Nilai bar & angka HP dianimasikan di AnimasiBarHp(), di sini cukup pastikan batas maksimalnya benar
        if (sliderHpBoss != null) sliderHpBoss.maxValue = maxHpBoss;
        if (sliderHpPlayer != null) sliderHpPlayer.maxValue = maxHpPlayer;
    }

    // Bar menyusut halus + angka HP ikut menghitung turun
    void AnimasiBarHp()
    {
        float t = 1f - Mathf.Exp(-kecepatanHp * Time.deltaTime);

        tampilHpBoss = GeserHp(tampilHpBoss, currentHpBoss, t);
        tampilHpPlayer = GeserHp(tampilHpPlayer, currentHpPlayer, t);

        if (sliderHpBoss != null) sliderHpBoss.value = tampilHpBoss;
        if (sliderHpPlayer != null) sliderHpPlayer.value = tampilHpPlayer;

        // Teks hanya diperbarui kalau angkanya berubah (hemat alokasi string)
        int angkaBoss = Mathf.CeilToInt(tampilHpBoss);
        if (angkaBoss != teksHpBossTerakhir)
        {
            teksHpBossTerakhir = angkaBoss;
            if (teksHpBoss != null) teksHpBoss.text = $"{angkaBoss}/{maxHpBoss}";
        }

        int angkaPlayer = Mathf.CeilToInt(tampilHpPlayer);
        if (angkaPlayer != teksHpPlayerTerakhir)
        {
            teksHpPlayerTerakhir = angkaPlayer;
            if (teksHpPlayer != null) teksHpPlayer.text = $"{angkaPlayer}/{maxHpPlayer}";
        }
    }

    float GeserHp(float sekarang, float target, float t)
    {
        float baru = Mathf.Lerp(sekarang, target, t);
        return Mathf.Abs(baru - target) < 0.05f ? target : baru;
    }

    // Gabungan efek saat HP berkurang: goyang, kilat putih di bar, dan angka "-20" melayang naik
    void EfekKenaDamage(bool kenaBoss, int jumlah)
    {
        if (kenaBoss)
        {
            if (sliderHpBoss != null) Goyang(sliderHpBoss.transform as RectTransform);
            KilatBar(fillHpBoss, warnaAsliFillBoss);
            MunculkanTeksDamage(teksHpBoss, "-" + jumlah, warnaTeksDamageBoss);
        }
        else
        {
            RectTransform sasaran = panelPlayer != null
                ? panelPlayer
                : (sliderHpPlayer != null ? sliderHpPlayer.transform as RectTransform : null);
            Goyang(sasaran);
            KilatBar(fillHpPlayer, warnaAsliFillPlayer);
            MunculkanTeksDamage(teksHpPlayer, "-" + jumlah, warnaTeksDamagePlayer);
        }
    }

    // Satu animasi per objek: kalau masih jalan, dihentikan dulu supaya tidak tumpang tindih
    void JalankanSatu(Component kunci, IEnumerator rutin)
    {
        Coroutine lama;
        if (animAktif.TryGetValue(kunci, out lama) && lama != null) StopCoroutine(lama);
        animAktif[kunci] = StartCoroutine(rutin);
    }

    void Goyang(RectTransform rt)
    {
        if (rt == null) return;
        if (!posAsliGoyang.ContainsKey(rt)) posAsliGoyang[rt] = rt.anchoredPosition;
        JalankanSatu(rt, RutinGoyang(rt));
    }

    IEnumerator RutinGoyang(RectTransform rt)
    {
        Vector2 asli = posAsliGoyang[rt];
        float waktu = 0f;
        while (waktu < durasiGoyang)
        {
            if (rt == null) yield break;
            waktu += Time.deltaTime;
            float redam = 1f - Mathf.Clamp01(waktu / Mathf.Max(0.01f, durasiGoyang)); // getaran makin lemah
            rt.anchoredPosition = asli + Random.insideUnitCircle * kekuatanGoyang * redam;
            yield return null;
        }
        if (rt != null) rt.anchoredPosition = asli;
    }

    void KilatBar(Image fill, Color warnaAsli)
    {
        if (fill == null) return;
        JalankanSatu(fill, RutinKilat(fill, warnaAsli));
    }

    IEnumerator RutinKilat(Image fill, Color warnaAsli)
    {
        float waktu = 0f;
        while (waktu < durasiFlashBar)
        {
            if (fill == null) yield break;
            waktu += Time.deltaTime;
            fill.color = Color.Lerp(warnaFlashBar, warnaAsli, waktu / Mathf.Max(0.01f, durasiFlashBar));
            yield return null;
        }
        if (fill != null) fill.color = warnaAsli;
    }

    // Menggandakan teks HP (tanpa aset baru), lalu dinaikkan sambil memudar
    void MunculkanTeksDamage(TextMeshProUGUI acuan, string isi, Color warna)
    {
        if (acuan == null) return;

        TextMeshProUGUI t = Instantiate(acuan, acuan.transform.parent);
        t.gameObject.name = "TeksDamage";
        t.text = isi;
        t.color = warna;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.maxVisibleCharacters = 99999;
        t.rectTransform.SetAsLastSibling();

        StartCoroutine(RutinTeksDamage(t));
    }

    IEnumerator RutinTeksDamage(TextMeshProUGUI t)
    {
        RectTransform rt = t.rectTransform;
        Vector2 posAwal = rt.anchoredPosition;
        Vector3 skalaAwal = rt.localScale;
        float waktu = 0f;

        while (waktu < durasiTeksDamage)
        {
            if (t == null) yield break;

            waktu += Time.deltaTime;
            float n = Mathf.Clamp01(waktu / Mathf.Max(0.01f, durasiTeksDamage));

            // Naik cepat di awal lalu melambat
            rt.anchoredPosition = posAwal + Vector2.up * jarakNaikTeksDamage * (1f - (1f - n) * (1f - n));

            // Muncul kecil -> membal besar -> mengendap
            float skala = n < 0.2f ? Mathf.Lerp(0.5f, 1.4f, n / 0.2f) : Mathf.Lerp(1.4f, 1f, (n - 0.2f) / 0.8f);
            rt.localScale = skalaAwal * skala;

            // Memudar di 40% terakhir
            Color c = t.color;
            c.a = n < 0.6f ? 1f : 1f - (n - 0.6f) / 0.4f;
            t.color = c;

            yield return null;
        }

        if (t != null) Destroy(t.gameObject);
    }
}
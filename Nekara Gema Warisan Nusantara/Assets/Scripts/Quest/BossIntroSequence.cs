using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Pasang di objek kosong "BossIntro" di scene museum.
//
// URUTAN:
//  1. Pemain berhenti, HUD (minimap dll) disembunyikan, guide "Tunggu... ada yang aneh.",
//     tanda "?" di atas Ujang (tanda bicara NPCDialog)
//  2. Dialog Ujang (di dialog box)
//  3. Gempa makin kuat, kabut ungu menyusup, layar menggelap
//  4. Fade hitam -> kamera pindah ke posisi panggung, Ujang + Kabut Memori diposisikan
//  5. Fade masuk -> Kabut Memori muncul -> dialog Kabut Memori (kamera cut bergantian per pembicara)
//  6. Fade hitam -> pindah ke scene pertanyaan
//
// Semua efek (kabut, vignette, sprite Kabut Memori, layar hitam) dibuat lewat kode,
// jadi tidak perlu isi Image / Sprite / Particle apa pun di Inspector.
//
// PERUBAHAN di versi ini (zoom halus SEKALI ke Kabut):
//  - Saat dialog pertama Kabut Memori, kamera bergerak halus (easing) dari shot lebar ke close-up Kabut,
//    bukan cut. Itu satu-satunya gerakan kamera; shot sesudahnya cut statis seperti biasa.
//  - Atur lewat grup 'Zoom Halus Ke Kabut (sekali)' di Inspector.
//
// Perubahan sebelumnya (shot bergantian):
//  - Grup 'Shot Bergantian': saat dialog Kabut Memori, kamera langsung CUT (tanpa gerak) ke
//    close-up pembicara. Kabut ngomong -> shot Kabut, Ujang ngomong -> shot Ujang.
//    Baris berturut-turut dari pembicara yang sama tetap satu shot.
//  - Karena kamera lebih dekat, bubble dialog otomatis tampil lebih besar di layar.
//  - Shot lebar (kamera manual) tetap dipakai saat Kabut Memori baru muncul.
//
// Perubahan sebelumnya (ulang setelah kalah):
//  - 'ulangDariKalah' (static): diisi MemoryFogQuiz saat pemain kalah. Begitu scene museum dimuat,
//    intro boss otomatis diputar ulang dari awal (mulai dari layar hitam lalu fade masuk),
//    dan di akhir intro langsung lanjut ke scene pertanyaan seperti biasa.
//
// Perubahan sebelumnya (musik):
//  - Field 'namaBGM' + 'mulaiMusikSaatGempa': musik dimulai lewat AudioManager (DontDestroyOnLoad),
//    dan TIDAK dihentikan saat pindah ke scene pertanyaan, jadi lagunya lanjut.
//  - Pakai nama yang SAMA dengan BGM scene pertanyaan supaya tidak restart (lihat catatan di AudioManager).
//
// Perubahan sebelumnya (perbaikan Kabut Memori yang tampil hitam / tanpa sprite):
//  - Prefab boss dibuat di bawah induk nonaktif, jadi OnEnable/Start script boss tidak jalan.
//  - Collider & Rigidbody prefab dimatikan.
//  - Kalau prefab tidak punya sprite sama sekali, otomatis jatuh ke Sprite, lalu ke gumpalan buatan.
//  - Warna prefab yang terlalu gelap direset ke putih (opsi 'perbaikiWarnaGelap').
//  - Warna & alpha diterapkan di LateUpdate, jadi tidak ditimpa Animator.
//  - Material efek dicari dari beberapa shader (URP Unlit dulu).
//  - Timescale dipastikan 1 saat cutscene.
//  - Log diagnostik per renderer + peringatan kalau komponen ini dobel di scene.
[DefaultExecutionOrder(1000)]
public class BossIntroSequence : MonoBehaviour
{
    // Diisi MemoryFogQuiz saat pemain kalah: begitu museum dimuat, intro boss langsung diputar ulang
    public static bool ulangDariKalah;

    // Penanda "intro boss tertunda" (disimpan di PlayerPrefs, jadi tetap ada setelah game ditutup).
    // Diisi MemoryFogQuiz saat pemain pilih TIDAK lalu keluar ke main menu. Begitu pemain Lanjutkan dan
    // museum dimuat, intro boss langsung diputar. Penanda dihapus saat intro selesai & pindah ke kuis.
    public const string KunciIntroTertunda = "BossIntro_Tertunda";

    public static bool IntroTertunda
    {
        get { return PlayerPrefs.GetInt(KunciIntroTertunda, 0) == 1; }
    }

    public static void TandaiIntroTertunda()
    {
        PlayerPrefs.SetInt(KunciIntroTertunda, 1);
        PlayerPrefs.Save();   // penting untuk build WebGL
    }

    public static void HapusIntroTertunda()
    {
        if (!PlayerPrefs.HasKey(KunciIntroTertunda)) return;
        PlayerPrefs.DeleteKey(KunciIntroTertunda);
        PlayerPrefs.Save();
    }

    // Penanda hanya dipercaya kalau progres memang sudah sampai tahap boss.
    // Mencegah intro boss ikut main saat pemain memulai game BARU dengan penanda sisa.
    static bool ProgresBossLengkap()
    {
        bool adaSumber = false;

        if (MuseumManager.Instance != null)
        {
            adaSumber = true;
            if (MuseumManager.Instance.sudahCraftingAngklung &&
                MuseumManager.Instance.sudahCraftingGesoGeso &&
                MuseumManager.Instance.sudahCraftingSarone) return true;
        }

        if (GameProgress.Instance != null)
        {
            adaSumber = true;
            if (GameProgress.Instance.CheckpointSelesai >= 3) return true;
        }

        return !adaSumber;   // tidak ada sumber progres sama sekali: percaya penanda
    }

    [Header("Scene Tujuan")]
    public string namaSceneBoss = "07_Pertanyaan";

    [Header("Ulang Setelah Kalah")]
    [Tooltip("Jeda singkat (layar masih hitam) sebelum intro otomatis jalan, supaya script museum lain selesai inisialisasi dulu")]
    public float jedaMulaiOtomatis = 0.3f;

    [Header("Dialog (NPCDialog dengan 'Dikendalikan Script Lain' dicentang)")]
    public NPCDialog npcDialog;

    [Tooltip("Dialog Ujang di awal, sebelum gempa (tampil di dialog box)")]
    public NPCDialog.DialogData[] dialogAwal = new NPCDialog.DialogData[]
    {
        new NPCDialog.DialogData { apakahPlayerYangNgomong = true, isiPesan = "Eh? Kok tiba-tiba sunyi begini... Ada yang aneh." },
    };

    [Tooltip("Dialog Kabut Memori di panggung boss")]
    public NPCDialog.DialogData[] dialog = new NPCDialog.DialogData[]
    {
        new NPCDialog.DialogData { apakahPlayerYangNgomong = false, isiPesan = "Hahaha... akhirnya kamu berhasil mengumpulkan semuanya, ya." },
        new NPCDialog.DialogData { apakahPlayerYangNgomong = true,  isiPesan = "Siapa kamu? Apa yang terjadi dengan museum ini?" },
        new NPCDialog.DialogData { apakahPlayerYangNgomong = false, isiPesan = "Aku Kabut Memori. Aku menyelimuti ingatan orang-orang tentang kebudayaan mereka, sampai tak ada lagi yang ingat." },
        new NPCDialog.DialogData { apakahPlayerYangNgomong = false, isiPesan = "Angklung, Sarone, GesoGeso... kamu kira menaruhnya di etalase saja cukup untuk menghidupkan kembali suaranya?" },
        new NPCDialog.DialogData { apakahPlayerYangNgomong = false, isiPesan = "Jangan harap kamu bisa mengembalikan suara alat musik tradisional Indonesia. Selama aku ada, dunia akan terus melupakannya!" },
        new NPCDialog.DialogData { apakahPlayerYangNgomong = true,  isiPesan = "Aku tidak akan menyerah. Suara-suara itu harus terdengar lagi!" },
        new NPCDialog.DialogData { apakahPlayerYangNgomong = false, isiPesan = "Kalau begitu, buktikan. Jawab pertanyaanku... kalau kamu memang masih mengenal budayamu sendiri." },
    };

    [Header("Guide")]
    [Tooltip("Teks guide saat pemain berhenti. Kosongkan kalau tidak mau.")]
    public string pesanGuide = "Tunggu... ada yang aneh.";

    [Header("Pemain (dibekukan selama cutscene)")]
    [Tooltip("Tarik script gerak pemain (dan script input lain) ke sini. WAJIB diisi, kalau kosong pemain masih bisa jalan.")]
    public Behaviour[] matikanSaatCutscene;

    [Header("HUD (disembunyikan sejak awal cutscene)")]
    [Tooltip("Minimap, health bar, tombol, dll. Disembunyikan begitu cutscene mulai (saat tanda '?' muncul) dan tetap hilang sampai selesai. JANGAN masukkan Canvas yang berisi dialog box.")]
    [FormerlySerializedAs("sembunyikanSaatPanggung")]
    public GameObject[] sembunyikanHUD;

    [Header("Kamera Panggung (manual)")]
    [Tooltip("Centang = kamera adegan boss memakai posisi & ukuran di bawah ini (tidak dihitung otomatis).")]
    public bool pakaiKameraManual = true;
    [Tooltip("Posisi kamera di adegan boss (X, Y).")]
    public Vector2 posisiKameraPanggung = new Vector2(-0.98f, 1.51f);
    [Tooltip("Orthographic Size kamera di adegan boss (dipakai kalau 'Pakai Kamera Manual' dicentang).")]
    public float ukuranKameraManual = 3.79f;

    [Header("Shot Bergantian (cut langsung, tanpa gerak)")]
    [Tooltip("Centang = saat dialog Kabut Memori, kamera cut langsung ke pembicara. Tidak dicentang = kamera diam di shot lebar.")]
    public bool pakaiShotBergantian = true;
    [Tooltip("Geseran kamera dari posisi Kabut Memori saat Kabut bicara (Y positif = kamera naik, biar bubble masuk frame).")]
    public Vector2 offsetShotKabut = new Vector2(0f, 0.6f);
    [Tooltip("Orthographic Size saat shot Kabut. Makin kecil = makin dekat (bubble makin besar).")]
    public float ukuranShotKabut = 2.6f;
    [Tooltip("Geseran kamera dari posisi Ujang saat Ujang bicara.")]
    public Vector2 offsetShotUjang = new Vector2(0f, 0.8f);
    [Tooltip("Orthographic Size saat shot Ujang.")]
    public float ukuranShotUjang = 2.2f;

    [Header("Zoom Halus Ke Kabut (sekali)")]
    [Tooltip("Centang = di dialog pertama Kabut, kamera bergerak halus dari shot lebar ke close-up Kabut (bukan cut). Shot sesudahnya tetap cut statis.")]
    public bool zoomKeKabut = true;
    [Tooltip("Lama gerakan zoom (detik). Dialog Kabut mulai bersamaan dengan zoom.")]
    public float durasiZoomKeKabut = 1.5f;

    [Header("Panggung Boss")]
    [Tooltip("Dipakai kalau 'Pakai Kamera Manual' dimatikan. Pusat kamera adegan dialog.")]
    public Transform titikPanggung;
    [Tooltip("Posisi Ujang di adegan boss. Tarik objek TitikUjang ke sini. Kosong = dihitung dari 'Posisi Ujang Di Layar'.")]
    public Transform titikUjang;
    [Tooltip("Centang = saat adegan boss dibuat TIRUAN sprite Ujang tepat di Titik Ujang, dan Ujang asli disembunyikan. Paling aman: tiruan tidak bisa ditarik script gerak / kamera / fisika mana pun.")]
    public bool pakaiTiruanUjang = true;
    [Tooltip("Tambahan urutan render tiruan Ujang (0 = sama seperti sprite aslinya). Naikkan kalau Ujang tertutup efek gelap.")]
    public int tambahUrutanTiruan = 0;
    [Tooltip("Opsional: objek tampilan Ujang yang BUKAN anak Player (mis. Visual_Display). Ikut dipindah ke titik panggung bersama Player. Isi kalau sprite Ujang tidak ikut pindah.")]
    public Transform[] ikutPemain;
    [Tooltip("Posisi Kabut Memori (isi dengan objek TitikKabut, tempat tanda bicara Kabut). Kosong = dihitung dari 'Posisi Kabut Di Layar'.")]
    public Transform titikKabut;
    [Tooltip("Dipakai kalau 'Titik Ujang' kosong. X = bagian dari lebar layar, Y = bagian dari tinggi layar (negatif = ke bawah).")]
    public Vector2 posisiUjangDiLayar = new Vector2(0f, -0.37f);
    [Tooltip("Dipakai kalau 'Titik Kabut' kosong. Posisi pusat Kabut Memori dari tengah layar (positif = ke atas).")]
    public Vector2 posisiKabutDiLayar = new Vector2(0f, 0.08f);
    [Tooltip("Lebar Kabut Memori sebagai bagian dari lebar layar. 0.47 = hampir setengah layar, seperti di scene pertanyaan.")]
    [Range(0.1f, 1f)] public float lebarKabutDiLayar = 0.47f;
    [Tooltip("Dipakai kalau 'Pakai Kamera Manual' dimatikan. 0 = otomatis 1.35x ukuran kamera sekarang.")]
    public float ukuranKameraPanggung = 0f;
    [Tooltip("Opsional: script kamera yang dimatikan (follow, Cinemachine Brain, dll). Kalau kosong, semua script di Main Camera dimatikan otomatis.")]
    public Behaviour[] matikanKamera;

    [Header("Bubble Kabut Memori (posisi dikunci di adegan boss)")]
    [Tooltip("Tarik Textbox_NPC (TitikKabut > TandaBicara > Canvas > Textbox_NPC). Kosong = posisi bubble tidak diatur script.")]
    public RectTransform bubbleKabut;
    [Tooltip("Anchored Position bubble (Pos X, Pos Y di Rect Transform).")]
    public Vector2 posisiBubbleKabut = new Vector2(-87.2f, -589f);

    [Header("Gempa")]
    [Tooltip("Hening sebelum dialog Ujang, setelah tanda '?' selesai")]
    public float jedaSebelumGempa = 1.0f;
    [Tooltip("Lama gempa makin kuat")]
    public float durasiGempa = 3.5f;
    [Tooltip("Lama gempa mereda")]
    public float durasiReda = 1.2f;
    [Tooltip("Kekuatan goyang kamera (unit dunia). 0.1 = sedang, 0.2 = kuat")]
    public float kekuatanGempa = 0.12f;
    public AudioSource sfxGempa;           // opsional

    [Header("Kabut & Suasana Gelap")]
    [Range(0f, 1f)] public float alphaKabutMaks = 0.55f;
    [Tooltip("Kabut mulai masuk saat gempa mencapai bagian ini (0.4 = 40%)")]
    [Range(0f, 0.9f)] public float mulaiKabutPada = 0.4f;
    public Color warnaKabut = new Color(0.42f, 0.30f, 0.60f, 1f);
    [Tooltip("Seberapa gelap sudut layar (vignette)")]
    [Range(0f, 1f)] public float kegelapanTepi = 0.8f;
    [Tooltip("Global Light 2D scene museum. Kosong = dicari otomatis.")]
    public Light2D globalLight;
    [Tooltip("Intensitas Global Light saat kabut penuh, dikali intensitas aslinya. 1 = tidak menggelap.")]
    [Range(0f, 1f)] public float intensitasCahayaMin = 0.35f;
    public Color warnaCahayaKabut = new Color(0.55f, 0.45f, 0.85f, 1f);
    [Tooltip("Sorting Layer efek. Kalau kabut tertutup sesuatu, isi dengan layer paling atas.")]
    public string sortingLayerEfek = "Default";
    public AudioSource sfxKabut;           // opsional

    // SFX lokal scene ini ikut slider 'Sound Effects' terakhir yang diatur pemain
    float volAsliGempa = -1f, volAsliKabut = -1f;
    void MainkanSFXLokal(AudioSource s, ref float volAsli)
    {
        if (volAsli < 0f) volAsli = s.volume;
        s.volume = volAsli * AudioManager.VolumeSFXEfektif;
        s.Play();
    }

    [Header("Kabut Memori (boss)")]
    [Tooltip("Sprite boss yang sama dengan di scene pertanyaan (tarik dari Project). Kosong = gumpalan buatan sementara.")]
    public Sprite spriteKabutMemori;
    [Tooltip("Kalau boss beranimasi: tarik PREFAB boss (dari Project, bukan dari scene). Dipakai menggantikan Sprite di atas. Semua script di salinannya dimatikan.")]
    public GameObject prefabKabutMemori;
    [Tooltip("Pengali ukuran tambahan. Ukuran utama diatur 'Lebar Kabut Di Layar'.")]
    public float skalaKabutMemori = 1f;
    [Tooltip("Kalau warna renderer di prefab hampir hitam (RGB < 0.2), paksa jadi putih supaya sprite tidak tampil siluet hitam.")]
    public bool perbaikiWarnaGelap = true;
    [Tooltip("Tulis info tiap renderer Kabut Memori ke Console (untuk mencari penyebab kalau masih bermasalah).")]
    public bool logDiagnostik = true;

    [Header("Tanda '?' di atas Ujang (pakai tanda bicara NPCDialog, sama seperti dialog lain)")]
    public bool tampilkanTanya = true;
    public NPCDialog.DialogData[] dialogTanya = new NPCDialog.DialogData[]
    {
        new NPCDialog.DialogData { apakahPlayerYangNgomong = true, isiPesan = "?" },
    };
    [Tooltip("Tanda '?' lanjut sendiri setelah sekian detik")]
    public float durasiTanya = 1.2f;

    [Header("Transisi")]
    public float jedaHening = 0.6f;
    public float durasiFadeHitam = 1.2f;
    public float durasiFadeMasuk = 1.0f;

    [Header("Musik")]
    [Tooltip("Nama BGM di Daftar BGM AudioManager (harus SAMA persis dengan 'Nama Suara'). Pakai nama yang sama dengan BGM scene pertanyaan supaya lagunya lanjut. Kosong = tidak memutar musik.")]
    public string namaBGM = "07_Pertanyaan";
    [Tooltip("Centang = musik mulai saat gempa. Tidak dicentang = musik mulai saat Kabut Memori muncul (setelah fade masuk).")]
    public bool mulaiMusikSaatGempa = false;

    // ---------- state ----------
    bool sedangJalan;
    bool dialogBerjalan;
    bool kunciBubbleAktif;
    bool mulaiDariHitam;           // true kalau intro dimulai otomatis setelah pemain kalah di kuis boss
    float kekuatanSekarang;
    Vector3 offsetGoyang;

    // geseran kamera yang sedang diterapkan saat render
    Transform kameraDigeser;
    Vector3 offsetTerapan;

    // efek
    bool efekSiap;
    Camera kamera;
    Material materialEfek;
    Sprite puffLembut, puffBerawan1, puffBerawan2, spriteVignette;

    Transform akarKabut;
    readonly List<SpriteRenderer> puff = new List<SpriteRenderer>();
    readonly List<float> puffX = new List<float>();
    readonly List<float> puffY = new List<float>();
    readonly List<float> puffSkala = new List<float>();
    readonly List<float> puffAlpha = new List<float>();
    readonly List<float> puffKec = new List<float>();
    readonly List<float> puffFase = new List<float>();
    SpriteRenderer vignette;
    float progresKabut;

    float intensitasAsli = 1f;
    Color warnaAsli = Color.white;

    Image layarHitam;

    // Kabut Memori
    Transform kabutMemori;
    float munculKabutMemori;
    float skalaDasarKabut = 1f;
    Vector3 posDasarKabut;
    float tinggiLayarPanggung = 8f;
    readonly List<bool> kmGoyang = new List<bool>();
    readonly List<SpriteRenderer> kmSr = new List<SpriteRenderer>();
    readonly List<Vector3> kmPos = new List<Vector3>();
    readonly List<Vector3> kmSkala = new List<Vector3>();
    readonly List<float> kmFase = new List<float>();
    readonly List<float> kmAlpha = new List<float>();
    readonly List<bool> kmMata = new List<bool>();
    readonly List<Color> kmWarna = new List<Color>();

    // Posisi fokus tiap pembicara di panggung (dipakai shot bergantian)
    Vector3 posUjangPanggung;
    Vector3 posKabutPanggung;

    // Ujang (pemain) dikunci di titik panggung selama adegan boss, supaya script lain
    // (gerak, batas area, follow, dll) tidak bisa menariknya kembali ke posisi terakhirnya.
    Transform pemainPanggung;
    Rigidbody2D pemainRbPanggung;
    bool kunciPemainAktif;
    bool kunciPemainDilaporkan;
    Vector3[] ikutOffset;
    readonly List<Transform> semuaPemain = new List<Transform>();
    readonly List<Rigidbody2D> semuaPemainRb = new List<Rigidbody2D>();
    GameObject tiruanUjang;
    readonly List<SpriteRenderer> tiruanSr = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> sumberSr = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> srDisembunyikan = new List<SpriteRenderer>();

    // Zoom halus ke Kabut (sekali)
    Coroutine zoomShotCo;
    bool zoomKabutSudahDipakai;

    // =====================================
    // AWAL & GOYANG KAMERA (dipasang hanya saat render, jadi script kamera tidak terganggu)
    // =====================================

    // Cegah flag nyangkut antar sesi Play kalau Domain Reload dimatikan di Project Settings
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatik()
    {
        ulangDariKalah = false;
    }

    void Awake()
    {
        BossIntroSequence[] semua = FindObjectsByType<BossIntroSequence>(FindObjectsSortMode.None);
        if (semua.Length > 1)
            Debug.LogWarning("[BossIntro] Ada " + semua.Length + " komponen BossIntroSequence di scene. Cukup satu! Hapus yang lain di Edit mode.", this);
    }

    // Intro langsung diputar otomatis kalau:
    //  - pemain baru saja kalah di kuis boss lalu pilih YA (ulangDariKalah), atau
    //  - pemain pilih TIDAK, keluar ke main menu, lalu Lanjutkan (penanda intro tertunda)
    void Start()
    {
        bool dariTertunda = false;

        if (!ulangDariKalah && IntroTertunda)
        {
            if (ProgresBossLengkap())
            {
                dariTertunda = true;
            }
            else
            {
                Debug.Log("[BossIntro] Penanda intro tertunda ada, tapi progres belum sampai tahap boss. Penanda dibuang.");
                HapusIntroTertunda();
            }
        }

        if (!ulangDariKalah && !dariTertunda) return;

        ulangDariKalah = false;
        mulaiDariHitam = true;
        Debug.Log(dariTertunda
            ? "[BossIntro] Lanjut dari main menu setelah pilih TIDAK, intro boss diputar otomatis."
            : "[BossIntro] Pemain kalah di kuis boss, intro boss diulang otomatis.");
        Mulai(null);   // tidak ada badge yang perlu ditunggu
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += SebelumRender;
        RenderPipelineManager.endCameraRendering += SesudahRender;
    }

    void OnDisable()
    {
        BersihkanTiruanUjang();

        RenderPipelineManager.beginCameraRendering -= SebelumRender;
        RenderPipelineManager.endCameraRendering -= SesudahRender;

        if (kameraDigeser != null)
        {
            kameraDigeser.position -= offsetTerapan;
            kameraDigeser = null;
        }
    }

    void SebelumRender(ScriptableRenderContext ctx, Camera cam)
    {
        if (offsetGoyang == Vector3.zero || cam != Camera.main) return;

        kameraDigeser = cam.transform;
        offsetTerapan = offsetGoyang;
        kameraDigeser.position += offsetTerapan;
    }

    void SesudahRender(ScriptableRenderContext ctx, Camera cam)
    {
        if (kameraDigeser == null) return;

        kameraDigeser.position -= offsetTerapan;
        kameraDigeser = null;
    }

    void Update()
    {
        offsetGoyang = kekuatanSekarang > 0f
            ? (Vector3)(Random.insideUnitCircle * kekuatanSekarang)
            : Vector3.zero;

        // NPCDialog yang dikendalikan script lain tidak baca input sendiri
        if (dialogBerjalan && npcDialog != null &&
            (Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0)))
            npcDialog.TekanLanjut();

        AnimasiKabut();
        AnimasiKabutMemori();
    }

    // Jalan paling akhir (DefaultExecutionOrder 1000) supaya posisi bubble tidak ditimpa script lain,
    // dan warna Kabut Memori tidak ditimpa Animator (Animator jalan sebelum LateUpdate).
    void LateUpdate()
    {
        if (kunciBubbleAktif && bubbleKabut != null)
            bubbleKabut.anchoredPosition = posisiBubbleKabut;

        // Jaga Ujang tetap di titik panggung (kalau ada script lain yang menggesernya, kembalikan)
        if (kunciPemainAktif && pemainPanggung != null &&
            (pemainPanggung.position - posUjangPanggung).sqrMagnitude > 0.0001f)
        {
            if (!kunciPemainDilaporkan)
            {
                kunciPemainDilaporkan = true;
                Debug.LogWarning("[BossIntro] Ada script lain yang menggeser Ujang saat adegan boss (posisi " + pemainPanggung.position +
                                 ", seharusnya " + posUjangPanggung + "). Dikembalikan otomatis tiap frame.");
            }
            for (int i = 0; i < semuaPemain.Count; i++)
            {
                if (semuaPemain[i] == null) continue;
                semuaPemain[i].position = posUjangPanggung;
                if (semuaPemainRb[i] != null) semuaPemainRb[i].position = posUjangPanggung;
            }
            if (semuaPemain.Count == 0)
            {
                pemainPanggung.position = posUjangPanggung;
                if (pemainRbPanggung != null) pemainRbPanggung.position = posUjangPanggung;
            }
        }

        // Tiruan Ujang: posisi dikunci, sprite mengikuti animasi Ujang asli
        if (tiruanUjang != null)
        {
            tiruanUjang.transform.position = posUjangPanggung;
            for (int i = 0; i < tiruanSr.Count; i++)
            {
                if (tiruanSr[i] == null || sumberSr[i] == null) continue;
                tiruanSr[i].sprite = sumberSr[i].sprite;
                tiruanSr[i].flipX = sumberSr[i].flipX;
                tiruanSr[i].flipY = sumberSr[i].flipY;
                tiruanSr[i].color = sumberSr[i].color;
            }
        }
        if (kunciPemainAktif && ikutPemain != null && ikutOffset != null)
        {
            for (int i = 0; i < ikutPemain.Length && i < ikutOffset.Length; i++)
                if (ikutPemain[i] != null) ikutPemain[i].position = posUjangPanggung + ikutOffset[i];
        }

        TerapkanWarnaKabutMemori();
    }

    // Dipanggil MuseumDisplaySlot (GesoGeso) setelah progress bar selesai.
    // 'tungguBadgeDitutup' = panel badge yang harus ditutup dulu sebelum cutscene mulai.
    public void Mulai(PopUpAnimasi tungguBadgeDitutup = null)
    {
        if (sedangJalan) return;
        sedangJalan = true;
        StartCoroutine(Urutan(tungguBadgeDitutup));
    }

    // Tes tanpa harus memajang ulang: saat Play, klik titik tiga di komponen > "Tes Intro Boss"
    [ContextMenu("Tes Intro Boss")]
    void TesIntro()
    {
        Mulai(null);
    }

    // Tes alur setelah kalah (mulai dari layar hitam lalu fade masuk): saat Play, klik titik tiga > "Tes Intro Setelah Kalah"
    [ContextMenu("Tes Intro Setelah Kalah")]
    void TesIntroSetelahKalah()
    {
        mulaiDariHitam = true;
        Mulai(null);
    }

    // Buang penanda sisa saat testing di Editor (PlayerPrefs tetap tersimpan antar sesi Play)
    [ContextMenu("Hapus penanda intro tertunda")]
    void MenuHapusIntroTertunda()
    {
        HapusIntroTertunda();
        Debug.Log("[BossIntro] Penanda intro tertunda dihapus.");
    }

    // =====================================
    // MUSIK
    // =====================================

    // Musik dimainkan lewat AudioManager (objek DontDestroyOnLoad), jadi tetap jalan setelah pindah scene.
    // Jangan hentikan musik sebelum SceneManager.LoadScene.
    void MainkanBGM()
    {
        if (string.IsNullOrEmpty(namaBGM)) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayBGM(namaBGM);   // sesuaikan nama method dengan AudioManager-mu
        else
            Debug.LogWarning("[BossIntro] AudioManager.Instance tidak ditemukan, musik tidak diputar.");
    }

    // =====================================
    // URUTAN UTAMA
    // =====================================

    IEnumerator Urutan(PopUpAnimasi badge)
    {
        // 0. Tunggu panel badge benar-benar terbuka (maks 1.5 dtk), lalu tunggu sampai ditutup pemain
        if (badge != null)
        {
            float tungguBuka = 0f;
            while (badge != null && !badge.gameObject.activeInHierarchy && tungguBuka < 1.5f)
            {
                tungguBuka += Time.unscaledDeltaTime;
                yield return null;
            }

            bool aktif = badge != null && badge.gameObject.activeInHierarchy;
            Debug.Log("[BossIntro] badge aktif setelah menunggu " + tungguBuka.ToString("F2") + " dtk = " + aktif);

            while (badge != null && badge.gameObject.activeInHierarchy)
                yield return null;
        }
        Debug.Log("[BossIntro] badge sudah tertutup, intro mulai");

        // Cutscene memakai Time.deltaTime. Kalau ada popup/pause yang lupa mengembalikan timescale, cutscene bakal macet.
        if (Time.timeScale < 0.01f)
        {
            Debug.LogWarning("[BossIntro] Time.timeScale = 0 saat intro mulai, dikembalikan ke 1.");
            Time.timeScale = 1f;
        }

        Coba(SiapkanEfek, "SiapkanEfek");

        // Setelah kalah: museum langsung tertutup hitam (belum sempat terlihat), lalu jeda singkat
        // supaya script museum lain selesai inisialisasi sebelum pemain dibekukan.
        if (mulaiDariHitam)
        {
            SetAlphaHitam(1f);
            yield return new WaitForSeconds(jedaMulaiOtomatis);
        }

        GameObject pemain = GameObject.FindGameObjectWithTag("Player");
        if (pemain == null) pemain = GameObject.Find("Player");
        if (pemain == null)
            Debug.LogWarning("[BossIntro] Objek Player tidak ditemukan (tag 'Player' / nama 'Player'). Ujang tidak bisa dipindah ke panggung.");

        // 1. Pemain berhenti, HUD disembunyikan, guide, lalu tanda "?" (tanda bicara NPCDialog, lanjut otomatis)
        BekukanPemain(pemain);
        SembunyikanHUD();
        TampilkanGuide(pesanGuide);

        // Setelah kalah: layar memudar masuk dari hitam, baru adegan dimulai
        if (mulaiDariHitam)
        {
            yield return StartCoroutine(FadeLayar(1f, 0f, durasiFadeMasuk));
            mulaiDariHitam = false;
        }

        if (tampilkanTanya)
            yield return StartCoroutine(JalankanDialog(dialogTanya, durasiTanya));

        yield return new WaitForSeconds(jedaSebelumGempa);

        // 2. Ujang bicara (pemain tekan E / klik untuk lanjut)
        yield return StartCoroutine(JalankanDialog(dialogAwal, 0f));

        TampilkanGuide("");
        yield return new WaitForSeconds(0.3f);

        // 3. Gempa makin kuat, kabut menyusup, makin gelap
        if (sfxGempa != null) MainkanSFXLokal(sfxGempa, ref volAsliGempa);
        if (mulaiMusikSaatGempa) Coba(MainkanBGM, "MainkanBGM");

        bool kabutMulai = false;
        float t = 0f;
        while (t < durasiGempa)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, durasiGempa));

            kekuatanSekarang = kekuatanGempa * Mathf.Lerp(0.2f, 1f, p);

            float pk = Mathf.Clamp01((p - mulaiKabutPada) / Mathf.Max(0.01f, 1f - mulaiKabutPada));
            if (pk > 0f && !kabutMulai)
            {
                kabutMulai = true;
                if (sfxKabut != null) MainkanSFXLokal(sfxKabut, ref volAsliKabut);
            }
            TerapkanSuasana(pk);

            yield return null;
        }
        TerapkanSuasana(1f);

        // 4. Gempa mereda
        t = 0f;
        while (t < durasiReda)
        {
            t += Time.deltaTime;
            kekuatanSekarang = kekuatanGempa * (1f - Mathf.Clamp01(t / Mathf.Max(0.01f, durasiReda)));
            yield return null;
        }
        kekuatanSekarang = 0f;
        if (sfxGempa != null) sfxGempa.Stop();

        yield return new WaitForSeconds(0.4f);

        // 5. Fade hitam, lalu pindah ke "panggung" boss (kamera, Ujang, Kabut Memori)
        yield return StartCoroutine(FadeLayar(0f, 1f, durasiFadeHitam));

        Coba(() => PindahKePanggung(pemain), "PindahKePanggung");
        yield return new WaitForSeconds(jedaHening);

        yield return StartCoroutine(FadeLayar(1f, 0f, durasiFadeMasuk));

        // Musik mulai saat Kabut Memori muncul (kalau tidak dimulai saat gempa)
        if (!mulaiMusikSaatGempa) Coba(MainkanBGM, "MainkanBGM");

        yield return StartCoroutine(MunculkanKabutMemori(1.2f));
        yield return new WaitForSeconds(0.5f);

        // 6. Dialog Kabut Memori (kamera cut bergantian ke pembicara)
        yield return StartCoroutine(JalankanDialogBergantian(dialog));

        // 7. Layar menggelap, lalu pindah ke scene boss (musik JANGAN dihentikan, lanjut di scene pertanyaan)
        yield return StartCoroutine(FadeLayar(0f, 1f, durasiFadeHitam));

        // Intro tuntas: penanda dibuang. (Kalau pemain keluar di tengah intro, penanda tetap ada
        // sehingga intro diputar lagi saat Lanjutkan.)
        HapusIntroTertunda();

        SceneManager.LoadScene(namaSceneBoss);
    }

    // otomatisSetelah > 0: dialog lanjut sendiri setelah sekian detik (dipakai untuk tanda "?")
    IEnumerator JalankanDialog(NPCDialog.DialogData[] data, float otomatisSetelah)
    {
        if (npcDialog == null || data == null || data.Length == 0)
        {
            Debug.LogWarning("[BossIntro] NPCDialog / dialog kosong, dialog dilewati.");
            yield break;
        }

        bool selesai = false;
        bool gagal = false;
        dialogBerjalan = true;

        try
        {
            npcDialog.MulaiDialog(data, () => selesai = true);
        }
        catch (System.Exception e)
        {
            gagal = true;
            Debug.LogError("[BossIntro] NPCDialog.MulaiDialog error, dialog dilewati: " + e);
        }

        if (gagal)
        {
            dialogBerjalan = false;
            yield break;
        }

        if (otomatisSetelah > 0f)
        {
            float t = 0f;
            while (!selesai && t < otomatisSetelah)
            {
                t += Time.deltaTime;
                yield return null;
            }
            if (!selesai) npcDialog.TekanLanjut();
        }

        while (!selesai) yield return null;
        dialogBerjalan = false;
    }

    // Jalankan dialog per giliran bicara; kamera cut langsung tiap pembicaranya ganti.
    // Baris berturut-turut dari pembicara yang sama dijadikan satu potongan (satu shot).
    IEnumerator JalankanDialogBergantian(NPCDialog.DialogData[] data)
    {
        if (data == null || data.Length == 0) yield break;

        zoomKabutSudahDipakai = false;

        int i = 0;
        while (i < data.Length)
        {
            bool ujang = data[i].apakahPlayerYangNgomong;

            int j = i;
            while (j < data.Length && data[j].apakahPlayerYangNgomong == ujang) j++;

            NPCDialog.DialogData[] potongan = new NPCDialog.DialogData[j - i];
            System.Array.Copy(data, i, potongan, 0, j - i);

            PotongShot(ujang);
            yield return StartCoroutine(JalankanDialog(potongan, 0f));

            i = j;
        }
    }

    // Buat tiruan sprite Ujang di titik panggung, lalu sembunyikan Ujang asli.
    // Dipakai karena posisi Ujang asli bisa ditarik lagi oleh script gerak / kamera / fisika.
    void BuatTiruanUjang(GameObject pemain, Vector3 posPanggung)
    {
        BersihkanTiruanUjang();

        SpriteRenderer[] asli = pemain.GetComponentsInChildren<SpriteRenderer>(false);
        int dipakai = 0;
        foreach (SpriteRenderer sr in asli) if (sr != null && sr.enabled && sr.sprite != null) dipakai++;
        if (dipakai == 0)
        {
            Debug.LogWarning("[BossIntro] Tiruan Ujang tidak dibuat: tidak ada SpriteRenderer aktif di dalam '" + pemain.name + "'.");
            return;
        }

        tiruanUjang = new GameObject("UjangPanggung (tiruan BossIntro)");
        tiruanUjang.transform.position = posPanggung;
        Vector3 akar = pemain.transform.position;

        foreach (SpriteRenderer sr in asli)
        {
            if (sr == null || !sr.enabled || sr.sprite == null) continue;

            GameObject g = new GameObject(sr.gameObject.name);
            g.transform.SetParent(tiruanUjang.transform, false);
            g.transform.localPosition = sr.transform.position - akar;
            g.transform.rotation = sr.transform.rotation;
            g.transform.localScale = sr.transform.lossyScale;

            SpriteRenderer t = g.AddComponent<SpriteRenderer>();
            t.sprite = sr.sprite;
            t.color = sr.color;
            t.flipX = sr.flipX;
            t.flipY = sr.flipY;
            t.sharedMaterial = sr.sharedMaterial;
            t.sortingLayerID = sr.sortingLayerID;
            t.sortingOrder = sr.sortingOrder + tambahUrutanTiruan;
            t.maskInteraction = sr.maskInteraction;

            tiruanSr.Add(t);
            sumberSr.Add(sr);

            sr.enabled = false; // Ujang asli disembunyikan supaya tidak ada dua Ujang
            srDisembunyikan.Add(sr);
        }

        Debug.Log("[BossIntro] Tiruan Ujang dibuat di " + posPanggung + " (" + tiruanSr.Count + " sprite). Ujang asli disembunyikan.");
    }

    void BersihkanTiruanUjang()
    {
        foreach (SpriteRenderer sr in srDisembunyikan)
            if (sr != null) sr.enabled = true;
        srDisembunyikan.Clear();
        tiruanSr.Clear();
        sumberSr.Clear();
        if (tiruanUjang != null) Destroy(tiruanUjang);
        tiruanUjang = null;
    }

    // Laporan diagnosa: di mana sprite Ujang sebenarnya berada (lihat di Console)
    IEnumerator LaporPemainNanti(GameObject pemain)
    {
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(1f);
        if (pemain != null) LaporPemain(pemain, "1 detik kemudian");
    }

    void LaporPemain(GameObject pemain, string kapan)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("[BossIntro] DIAGNOSA Ujang (" + kapan + "). Titik panggung Ujang = " + posUjangPanggung);

        GameObject[] semua = GameObject.FindGameObjectsWithTag("Player");
        sb.AppendLine("Objek ber-tag Player: " + semua.Length);
        foreach (GameObject g in semua)
            sb.AppendLine("  - " + g.name + " pos=" + g.transform.position + " aktif=" + g.activeInHierarchy +
                          (g == pemain ? "  <== dipakai script" : ""));

        SpriteRenderer[] srs = pemain.GetComponentsInChildren<SpriteRenderer>(true);
        sb.AppendLine("SpriteRenderer di dalam Player: " + srs.Length);
        foreach (SpriteRenderer sr in srs)
            sb.AppendLine("  - " + sr.name + " pusat=" + sr.bounds.center + " aktif=" + sr.enabled + "/" + sr.gameObject.activeInHierarchy +
                          " alpha=" + sr.color.a.ToString("0.00") + " layer=" + sr.sortingLayerName + "/" + sr.sortingOrder);

        // Objek lain di scene yang namanya mirip tampilan pemain (mis. Visual_Display)
        foreach (SpriteRenderer sr in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr.transform.IsChildOf(pemain.transform)) continue;
            string n = sr.transform.root.name.ToLowerInvariant();
            if (n.Contains("visual") || n.Contains("ujang") || n.Contains("player") || n.Contains("pemain"))
                sb.AppendLine("  [di luar Player] " + sr.transform.root.name + "/" + sr.name + " pusat=" + sr.bounds.center +
                              " aktif=" + sr.enabled + "/" + sr.gameObject.activeInHierarchy +
                              " layer=" + sr.sortingLayerName + "/" + sr.sortingOrder);
        }
        Debug.Log(sb.ToString());
    }

    // Cut langsung ke shot pembicara, tanpa gerakan kamera
    void PotongShot(bool ujangYangBicara)
    {
        if (!pakaiShotBergantian || kamera == null) return;

        // Cut langsung memotong zoom shot sebelumnya kalau masih berjalan
        if (zoomShotCo != null)
        {
            StopCoroutine(zoomShotCo);
            zoomShotCo = null;
        }

        Vector3 fokus = ujangYangBicara ? posUjangPanggung : posKabutPanggung;
        Vector2 off = ujangYangBicara ? offsetShotUjang : offsetShotKabut;
        float ukuran = ujangYangBicara ? ukuranShotUjang : ukuranShotKabut;

        Vector3 posTarget = new Vector3(fokus.x + off.x, fokus.y + off.y, kamera.transform.position.z);

        // Shot Kabut yang PERTAMA: bergerak halus dari shot lebar ke close-up. Sisanya cut langsung.
        if (!ujangYangBicara && zoomKeKabut && !zoomKabutSudahDipakai && durasiZoomKeKabut > 0.01f)
        {
            zoomKabutSudahDipakai = true;
            zoomShotCo = StartCoroutine(ZoomKeKabut(kamera.transform.position, kamera.orthographicSize,
                                                    posTarget, ukuran, durasiZoomKeKabut));
            return;
        }

        kamera.transform.position = posTarget;
        kamera.orthographicSize = ukuran;
    }

    // Gerakan kamera halus (posisi + zoom) dengan easing: pelan di awal & akhir
    IEnumerator ZoomKeKabut(Vector3 posDari, float ukuranDari, Vector3 posKe, float ukuranKe, float durasi)
    {
        float t = 0f;
        while (t < durasi)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.01f, durasi)));
            if (kamera != null)
            {
                kamera.transform.position = Vector3.Lerp(posDari, posKe, k);
                kamera.orthographicSize = Mathf.Lerp(ukuranDari, ukuranKe, k);
            }
            yield return null;
        }

        if (kamera != null)
        {
            kamera.transform.position = posKe;
            kamera.orthographicSize = ukuranKe;
        }
        zoomShotCo = null;
    }

    // Jalankan langkah yang berisiko error; kalau error, tampilkan lengkap di Console dan intro tetap lanjut
    void Coba(System.Action aksi, string nama)
    {
        try
        {
            aksi();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[BossIntro] ERROR di " + nama + ": " + e);
        }
    }

    float UkuranPanggung(Camera c)
    {
        if (pakaiKameraManual) return ukuranKameraManual;
        if (ukuranKameraPanggung > 0f) return ukuranKameraPanggung;
        return c != null ? c.orthographicSize * 1.35f : 7f;
    }

    // Pilih objek BossIntro di Hierarchy: Scene view menampilkan posisi panggung
    // (cyan = Ujang, magenta = Kabut Memori, kuning = bingkai kamera adegan dialog)
    void OnDrawGizmosSelected()
    {
        Camera c = Camera.main;
        float ukuran = UkuranPanggung(c);
        float aspek = c != null ? c.aspect : 16f / 9f;

        Vector3 pusat, pu, pk;
        HitungPanggung(GameObject.FindGameObjectWithTag("Player"), ukuran, aspek, out pusat, out pu, out pk);

        float tinggi = ukuran * 2f;
        float lebar = tinggi * aspek;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(pu, tinggi * 0.04f);
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(pk, new Vector3(lebar * lebarKabutDiLayar, tinggi * 0.35f, 0.1f));
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(pusat, new Vector3(lebar, tinggi, 0.1f));

        // Bingkai shot bergantian (hijau = shot Kabut, oranye = shot Ujang)
        if (pakaiShotBergantian)
        {
            Vector3 fk = pk + (Vector3)offsetShotKabut;
            float tk = ukuranShotKabut * 2f;
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(fk, new Vector3(tk * aspek, tk, 0.1f));

            Vector3 fu = pu + (Vector3)offsetShotUjang;
            float tu = ukuranShotUjang * 2f;
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 1f);
            Gizmos.DrawWireCube(fu, new Vector3(tu * aspek, tu, 0.1f));
        }
    }

    void TampilkanGuide(string pesan)
    {
        if (UIManager.Instance != null)
            UIManager.Instance.TampilkanPesan(pesan);
    }

    // =====================================
    // HUD
    // =====================================

    void SembunyikanHUD()
    {
        if (sembunyikanHUD == null) return;

        foreach (GameObject g in sembunyikanHUD)
            if (g != null) g.SetActive(false);
    }

    // =====================================
    // PEMAIN
    // =====================================

    void BekukanPemain(GameObject pemain)
    {
        if (matikanSaatCutscene == null || matikanSaatCutscene.Length == 0)
            Debug.LogWarning("[BossIntro] 'Matikan Saat Cutscene' kosong: pemain masih bisa jalan selama cutscene. Tarik script gerak pemain ke field itu.");

        if (matikanSaatCutscene != null)
        {
            foreach (Behaviour b in matikanSaatCutscene)
                if (b != null) b.enabled = false;
        }

        if (pemain == null) return;

        Rigidbody2D rb = pemain.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        // Reset animasi jalan supaya tidak "jalan di tempat" saat berhenti
        Animator anim = pemain.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            foreach (AnimatorControllerParameter p in anim.parameters)
            {
                string n = p.name.ToLower();
                bool gerak = n.Contains("speed") || n.Contains("move") || n.Contains("walk")
                          || n.Contains("run") || n.Contains("jalan") || n.Contains("kecepatan");
                if (!gerak) continue;

                if (p.type == AnimatorControllerParameterType.Float) anim.SetFloat(p.name, 0f);
                else if (p.type == AnimatorControllerParameterType.Bool) anim.SetBool(p.name, false);
            }
        }
    }

    // =====================================
    // PANGGUNG BOSS
    // =====================================

    // Mode manual : kamera di 'Posisi Kamera Panggung', Kabut di 'Titik Kabut', Ujang di 'Titik Ujang'.
    // Mode otomatis: posisi dihitung sebagai bagian dari ukuran layar.
    void HitungPanggung(GameObject pemain, float ukuran, float aspek,
                        out Vector3 pusat, out Vector3 posUjang, out Vector3 posKabutMemori)
    {
        float tinggi = ukuran * 2f;
        float lebar = tinggi * aspek;
        float zUjang = pemain != null ? pemain.transform.position.z : 0f;

        Vector3 oU = new Vector3(posisiUjangDiLayar.x * lebar, posisiUjangDiLayar.y * tinggi, 0f);
        Vector3 oK = new Vector3(posisiKabutDiLayar.x * lebar, posisiKabutDiLayar.y * tinggi, 0f);

        if (pakaiKameraManual)
            pusat = new Vector3(posisiKameraPanggung.x, posisiKameraPanggung.y, 0f);
        else if (titikKabut != null)
            pusat = titikKabut.position - oK;      // kamera diatur supaya Kabut Memori jatuh di posisi layarnya
        else if (titikPanggung != null)
            pusat = titikPanggung.position;
        else
            pusat = pemain != null ? pemain.transform.position : Vector3.zero;

        posUjang = titikUjang != null ? titikUjang.position : pusat + oU;
        posKabutMemori = titikKabut != null ? titikKabut.position : pusat + oK;

        pusat.z = 0f;
        posUjang.z = zUjang;
        posKabutMemori.z = 0f;
    }

    void PindahKePanggung(GameObject pemain)
    {
        if (kamera == null) kamera = Camera.main;
        float ukuran = UkuranPanggung(kamera);
        float aspek = kamera != null ? kamera.aspect : 16f / 9f;

        Vector3 pusat, posUjang, posKabutMemori;
        HitungPanggung(pemain, ukuran, aspek, out pusat, out posUjang, out posKabutMemori);
        Debug.Log("[BossIntro] panggung: pusat=" + pusat + " ujang=" + posUjang + " kabut=" + posKabutMemori + " ukuranKamera=" + ukuran);

        // Simpan posisi fokus tiap pembicara untuk shot bergantian
        posUjangPanggung = posUjang;
        posKabutPanggung = posKabutMemori;

        // Pemain pindah ke posisi panggung.
        // SEMUA objek ber-tag Player ikut dipindah, supaya kalau ada lebih dari satu
        // (mis. pemain bawaan scene + pemain yang terbawa DontDestroyOnLoad) tidak ada yang tertinggal.
        if (pemain != null)
        {
            Vector3 posSebelum = pemain.transform.position;

            semuaPemain.Clear();
            semuaPemainRb.Clear();
            foreach (GameObject g in GameObject.FindGameObjectsWithTag("Player"))
            {
                if (g == null) continue;
                Rigidbody2D rbx = g.GetComponent<Rigidbody2D>();
                g.transform.position = posUjang;
                if (rbx != null)
                {
                    rbx.position = posUjang;
                    rbx.linearVelocity = Vector2.zero;
                    rbx.simulated = false; // jangan terdorong collider selama adegan
                }
                semuaPemain.Add(g.transform);
                semuaPemainRb.Add(rbx);
            }
            if (!semuaPemain.Contains(pemain.transform))
            {
                pemain.transform.position = posUjang;
                semuaPemain.Add(pemain.transform);
                semuaPemainRb.Add(pemain.GetComponent<Rigidbody2D>());
            }
            Physics2D.SyncTransforms();

            // Kunci di titik panggung (dijaga tiap frame di LateUpdate)
            pemainPanggung = pemain.transform;
            pemainRbPanggung = pemain.GetComponent<Rigidbody2D>();
            kunciPemainAktif = true;
            kunciPemainDilaporkan = false;

            // Tiruan Ujang: kebal dari script gerak, kamera, fisika, dan parenting apa pun
            if (pakaiTiruanUjang) BuatTiruanUjang(pemain, posUjang);

            // Objek tampilan yang bukan anak Player ikut dipindah dengan jarak yang sama terhadap Player
            if (ikutPemain != null)
            {
                ikutOffset = new Vector3[ikutPemain.Length];
                for (int i = 0; i < ikutPemain.Length; i++)
                {
                    if (ikutPemain[i] == null) continue;
                    ikutOffset[i] = ikutPemain[i].position - posSebelum;
                    ikutPemain[i].position = posUjang + ikutOffset[i];
                }
            }

            Debug.Log("[BossIntro] Ujang ('" + pemain.name + "') dipindah ke panggung: " + posSebelum + " -> " + posUjang + ".");
            LaporPemain(pemain, "sesudah pindah");
            StartCoroutine(LaporPemainNanti(pemain));
        }
        else
        {
            Debug.LogWarning("[BossIntro] Ujang tidak dipindah ke panggung karena objek Player tidak ditemukan.");
        }

        // Kamera: lepas dari script follow, pindah ke tengah panggung
        if (kamera != null)
        {
            if (matikanKamera != null && matikanKamera.Length > 0)
            {
                foreach (Behaviour b in matikanKamera)
                    if (b != null) b.enabled = false;
            }
            else
            {
                foreach (MonoBehaviour mb in kamera.GetComponents<MonoBehaviour>())
                {
                    if (mb == null) continue;
                    if (mb.GetType().Name == "UniversalAdditionalCameraData") continue;
                    mb.enabled = false;
                }
            }

            // Kalau kamera anak dari pemain, lepas supaya tidak ikut
            if (pemain != null && kamera.transform.IsChildOf(pemain.transform))
                kamera.transform.SetParent(null, true);

            kamera.transform.position = new Vector3(pusat.x, pusat.y, kamera.transform.position.z);
            kamera.orthographicSize = ukuran;
        }

        // Bubble Kabut dikunci ke posisi yang diinginkan (dijaga tiap frame di LateUpdate)
        kunciBubbleAktif = true;

        BuatKabutMemori(posKabutMemori, ukuran * 2f * aspek);
    }

    // =====================================
    // FADE HITAM
    // =====================================

    IEnumerator FadeLayar(float dari, float ke, float durasi)
    {
        float t = 0f;
        while (t < durasi)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.01f, durasi)));
            SetAlphaHitam(Mathf.Lerp(dari, ke, k));
            yield return null;
        }
        SetAlphaHitam(ke);
    }

    void SetAlphaHitam(float a)
    {
        if (layarHitam == null) return;
        Color c = layarHitam.color;
        c.a = a;
        layarHitam.color = c;
    }

    // =====================================
    // PERSIAPAN EFEK (semua dibuat lewat kode)
    // =====================================

    // Hapus sisa objek efek yang tertinggal (mis. Fade Hitam dobel). Hanya dijalankan kalau komponen ini cuma satu di scene.
    void BersihkanSisaEfek()
    {
        if (FindObjectsByType<BossIntroSequence>(FindObjectsSortMode.None).Length > 1) return;

        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c != null && c.gameObject.name == "BossIntro_FadeHitam")
                Destroy(c.gameObject);
        }

        foreach (Transform tr in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tr != null && tr.gameObject.name == "BossIntro_Kabut")
                Destroy(tr.gameObject);
        }
    }

    // Material tanpa pencahayaan. Coba beberapa shader sampai ada yang ketemu.
    static Material BuatMaterialEfek()
    {
        string[] daftar =
        {
            "Universal Render Pipeline/2D/Sprite-Unlit-Default",
            "Sprites/Default",
            "UI/Default",
        };

        foreach (string nama in daftar)
        {
            Shader sh = Shader.Find(nama);
            if (sh != null) return new Material(sh);
        }

        Debug.LogError("[BossIntro] Tidak ada shader sprite yang ditemukan, efek memakai material bawaan.");
        return null;
    }

    void SiapkanEfek()
    {
        if (efekSiap) return;
        efekSiap = true;

        BersihkanSisaEfek();
        kamera = Camera.main;

        // Layar hitam fullscreen (di atas semua UI)
        GameObject cvGo = new GameObject("BossIntro_FadeHitam");
        Canvas cv = cvGo.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 32000;
        GameObject imgGo = new GameObject("Hitam");
        imgGo.transform.SetParent(cvGo.transform, false);
        layarHitam = imgGo.AddComponent<Image>();
        layarHitam.color = new Color(0f, 0f, 0f, 0f);
        layarHitam.raycastTarget = false;
        RectTransform rt = layarHitam.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        // Material tanpa pencahayaan (supaya kabut & boss tetap terlihat di tempat gelap)
        materialEfek = BuatMaterialEfek();

        // Sprite buatan
        puffLembut = BuatPuff(128, 0f, 0f);
        puffBerawan1 = BuatPuff(128, 3.7f, 0.9f);
        puffBerawan2 = BuatPuff(128, 11.3f, 0.9f);
        spriteVignette = BuatVignette(128);

        // Cahaya global
        if (globalLight == null)
        {
            foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (l.lightType == Light2D.LightType.Global) { globalLight = l; break; }
            }
        }
        if (globalLight != null)
        {
            intensitasAsli = globalLight.intensity;
            warnaAsli = globalLight.color;
        }

        // Kabut: gumpalan besar yang menempel di kamera dan melayang pelan
        if (kamera == null)
        {
            Debug.LogWarning("[BossIntro] Camera.main tidak ditemukan, kabut tidak dibuat.");
            return;
        }

        akarKabut = new GameObject("BossIntro_Kabut").transform;
        akarKabut.SetParent(kamera.transform, false);
        akarKabut.localPosition = new Vector3(0f, 0f, 5f);
        akarKabut.localRotation = Quaternion.identity;

        int jumlah = 10;
        for (int i = 0; i < jumlah; i++)
        {
            Sprite sp = (i % 2 == 0) ? puffBerawan1 : puffBerawan2;
            SpriteRenderer s = TambahSprite(akarKabut, sp, Vector3.zero, Vector3.one, warnaKabut, 500);
            s.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

            puff.Add(s);
            puffX.Add(Mathf.Lerp(-0.55f, 0.55f, (i + 0.5f) / jumlah) + Random.Range(-0.08f, 0.08f));
            puffY.Add(Random.Range(-0.45f, 0.45f));
            puffSkala.Add(Random.Range(0.8f, 1.3f));
            puffAlpha.Add(Random.Range(0.55f, 1f));
            puffKec.Add(Random.Range(0.15f, 0.35f) * (Random.value < 0.5f ? -1f : 1f));
            puffFase.Add(Random.Range(0f, 6.28f));
        }

        // Vignette: sudut layar gelap
        vignette = TambahSprite(akarKabut, spriteVignette, Vector3.zero, Vector3.one, new Color(0f, 0f, 0f, 0f), 560);

        TerapkanSuasana(0f);
        AnimasiKabut();
    }

    SpriteRenderer TambahSprite(Transform induk, Sprite sp, Vector3 posLokal, Vector3 skalaLokal, Color warna, int urutan)
    {
        GameObject go = new GameObject(sp != null ? sp.name : "Efek");
        go.transform.SetParent(induk, false);
        go.transform.localPosition = posLokal;
        go.transform.localScale = skalaLokal;

        SpriteRenderer s = go.AddComponent<SpriteRenderer>();
        s.sprite = sp;
        s.color = warna;
        if (materialEfek != null) s.sharedMaterial = materialEfek;
        s.sortingLayerName = sortingLayerEfek;
        s.sortingOrder = urutan;
        return s;
    }

    // =====================================
    // KABUT & SUASANA
    // =====================================

    void TerapkanSuasana(float p)
    {
        progresKabut = p;

        if (globalLight != null)
        {
            globalLight.intensity = intensitasAsli * Mathf.Lerp(1f, intensitasCahayaMin, p);
            globalLight.color = Color.Lerp(warnaAsli, warnaCahayaKabut, p);
        }
    }

    void AnimasiKabut()
    {
        if (akarKabut == null || kamera == null) return;

        float tinggi = kamera.orthographicSize * 2f;
        float lebar = tinggi * kamera.aspect;
        float t = Time.time;

        for (int i = 0; i < puff.Count; i++)
        {
            SpriteRenderer s = puff[i];
            if (s == null) continue;

            float x = (puffX[i] + Mathf.Sin(t * puffKec[i] + puffFase[i]) * 0.10f) * lebar;
            float y = (puffY[i] + Mathf.Cos(t * puffKec[i] * 0.7f + puffFase[i]) * 0.06f) * tinggi;
            float sk = puffSkala[i] * tinggi;

            s.transform.localPosition = new Vector3(x, y, 0f);
            s.transform.localScale = new Vector3(sk * 1.3f, sk, 1f);

            Color c = warnaKabut;
            c.a = alphaKabutMaks * progresKabut * puffAlpha[i] * (0.85f + 0.15f * Mathf.Sin(t * 0.9f + puffFase[i]));
            s.color = c;
        }

        if (vignette != null)
        {
            vignette.transform.localPosition = Vector3.zero;
            vignette.transform.localScale = new Vector3(lebar * 1.25f, tinggi * 1.25f, 1f);
            vignette.color = new Color(0f, 0f, 0f, kegelapanTepi * progresKabut);
        }
    }

    // =====================================
    // KABUT MEMORI (boss)
    // =====================================

    void BuatKabutMemori(Vector3 pos, float lebarLayar)
    {
        if (kabutMemori != null) return;

        // Pastikan material ada, walau SiapkanEfek gagal di tengah jalan
        if (materialEfek == null) materialEfek = BuatMaterialEfek();
        if (puffLembut == null)
        {
            puffLembut = BuatPuff(128, 0f, 0f);
            puffBerawan1 = BuatPuff(128, 3.7f, 0.9f);
            puffBerawan2 = BuatPuff(128, 11.3f, 0.9f);
        }

        kabutMemori = new GameObject("KabutMemori").transform;
        kabutMemori.position = pos;
        posDasarKabut = pos;

        kmGoyang.Clear(); kmSr.Clear(); kmPos.Clear(); kmSkala.Clear();
        kmFase.Clear(); kmAlpha.Clear(); kmMata.Clear(); kmWarna.Clear();

        float lebarAsli = 5f; // lebar gumpalan buatan (unit dunia); dipakai untuk menyesuaikan ke 'Lebar Kabut Di Layar'
        bool berhasil = false;

        // Urutan percobaan: prefab -> sprite -> gumpalan buatan.
        // Kalau yang di atas tidak menghasilkan sprite, otomatis turun ke berikutnya.
        if (prefabKabutMemori != null)
            berhasil = BuatDariPrefab(pos, ref lebarAsli);

        if (!berhasil && spriteKabutMemori != null)
            berhasil = BuatDariSprite(ref lebarAsli);

        if (!berhasil)
        {
            Debug.LogWarning("[BossIntro] Prefab/Sprite Kabut Memori kosong atau tidak punya sprite, memakai gumpalan buatan.");
            BuatGumpalanBuatan();
            lebarAsli = 5f;
        }

        // Sesuaikan ukuran: lebar boss = 'Lebar Kabut Di Layar' x lebar layar
        skalaDasarKabut = (lebarKabutDiLayar * lebarLayar) / Mathf.Max(0.01f, lebarAsli);
        tinggiLayarPanggung = lebarLayar / Mathf.Max(0.1f, kamera != null ? kamera.aspect : 16f / 9f);

        munculKabutMemori = 0f;
        AnimasiKabutMemori();
        TerapkanWarnaKabutMemori();

        Debug.Log("[BossIntro] Kabut Memori dibuat di " + pos + ", bagian = " + kmSr.Count
                  + ", lebarAsli = " + lebarAsli.ToString("F2") + ", skala = " + skalaDasarKabut.ToString("F2"));

        if (logDiagnostik)
        {
            foreach (SpriteRenderer sr in kabutMemori.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Debug.Log("[BossIntro] SR '" + sr.name + "': sprite=" + (sr.sprite != null ? sr.sprite.name : "NULL")
                          + ", color=" + sr.color
                          + ", shader=" + (sr.sharedMaterial != null ? sr.sharedMaterial.shader.name : "NULL")
                          + ", layer=" + sr.sortingLayerName + "/" + sr.sortingOrder
                          + ", enabled=" + sr.enabled, sr);
            }

            foreach (Animator an in kabutMemori.GetComponentsInChildren<Animator>(true))
                Debug.Log("[BossIntro] Animator di Kabut Memori: " + an.name
                          + ", controller=" + (an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "NULL"), an);
        }
    }

    // Boss beranimasi: salin prefab, matikan script bossnya (cuma dipakai untuk tampilan).
    // Return false kalau prefab tidak punya sprite sama sekali.
    bool BuatDariPrefab(Vector3 pos, ref float lebarAsli)
    {
        // Dibuat di bawah induk nonaktif, jadi OnEnable/Start script boss tidak sempat jalan
        GameObject holder = new GameObject("KabutMemori_Holder");
        holder.SetActive(false);

        GameObject inst = Instantiate(prefabKabutMemori, holder.transform);

        foreach (MonoBehaviour mb in inst.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null) mb.enabled = false;

        foreach (Collider2D col in inst.GetComponentsInChildren<Collider2D>(true))
            if (col != null) col.enabled = false;

        foreach (Rigidbody2D rb in inst.GetComponentsInChildren<Rigidbody2D>(true))
            if (rb != null) rb.simulated = false;

        // Ada sprite? (langsung di SpriteRenderer, atau akan diisi Animator)
        bool adaSprite = false;
        foreach (SpriteRenderer sr in inst.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr != null && sr.sprite != null) { adaSprite = true; break; }

        if (!adaSprite)
        {
            foreach (Animator an in inst.GetComponentsInChildren<Animator>(true))
                if (an != null && an.runtimeAnimatorController != null) { adaSprite = true; break; }
        }

        if (!adaSprite)
        {
            Debug.LogWarning("[BossIntro] Prefab Kabut Memori tidak punya sprite maupun Animator. Pastikan yang ditarik adalah prefab visual bosnya.");
            Destroy(inst);
            Destroy(holder);
            return false;
        }

        // Aktifkan dan pindahkan ke objek Kabut Memori
        inst.SetActive(true);
        inst.transform.SetParent(kabutMemori, false);
        inst.transform.localPosition = Vector3.zero;
        Destroy(holder);

        // Paksa Animator menghitung frame pertama sekarang supaya sprite & ukuran sudah benar
        foreach (Animator an in inst.GetComponentsInChildren<Animator>(true))
        {
            if (an == null) continue;
            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            an.Update(0f);
        }

        SpriteRenderer[] srs = inst.GetComponentsInChildren<SpriteRenderer>(true);

        // Hitung lebar & pusat visual (hanya renderer yang punya sprite)
        bool adaBounds = false;
        Bounds b = new Bounds(pos, Vector3.zero);
        foreach (SpriteRenderer sr in srs)
        {
            if (sr == null || sr.sprite == null) continue;
            if (!adaBounds) { b = sr.bounds; adaBounds = true; }
            else b.Encapsulate(sr.bounds);
        }

        if (adaBounds && b.size.x > 0.05f)
        {
            lebarAsli = b.size.x;
            inst.transform.position += pos - b.center;   // pusat visual tepat di posisi boss
        }

        foreach (SpriteRenderer sr in srs)
        {
            if (sr == null) continue;

            Color c = sr.color;
            if (perbaikiWarnaGelap && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 0.2f)
                c = new Color(1f, 1f, 1f, c.a);
            if (c.a < 0.01f) c.a = 1f;
            sr.color = c;

            sr.sortingLayerName = sortingLayerEfek;
            sr.sortingOrder = 550 + sr.sortingOrder;
            if (materialEfek != null) sr.sharedMaterial = materialEfek;   // tanpa pencahayaan, tetap terlihat walau gelap

            DaftarBagian(sr, sr.transform.localPosition, sr.transform.localScale, 0f, c.a, false, false);
        }

        return true;
    }

    // Boss statis: satu sprite
    bool BuatDariSprite(ref float lebarAsli)
    {
        if (spriteKabutMemori == null) return false;

        Vector3 geser = -spriteKabutMemori.bounds.center;   // pusat visual sprite di titik boss
        SpriteRenderer s = TambahSprite(kabutMemori, spriteKabutMemori, geser, Vector3.one, Color.white, 550);
        lebarAsli = Mathf.Max(0.01f, spriteKabutMemori.bounds.size.x);
        DaftarBagian(s, geser, Vector3.one, 0f, 1f, false, false);
        return true;
    }

    // Cadangan kalau tidak ada prefab/sprite: gumpalan gelap + mata menyala
    void BuatGumpalanBuatan()
    {
        Color gelap = new Color(0.22f, 0.14f, 0.34f, 0.95f);
        Color aura = new Color(warnaKabut.r, warnaKabut.g, warnaKabut.b, 0.45f);
        Color mataWarna = new Color(1f, 0.85f, 0.45f, 1f);
        Color glowMata = new Color(1f, 0.7f, 0.3f, 0.35f);

        // aura besar
        Vector3 skAura = Vector3.one * 6.5f;
        DaftarBagian(TambahSprite(kabutMemori, puffLembut, Vector3.zero, skAura, aura, 548),
                     Vector3.zero, skAura, 0f, aura.a, false);

        // badan: gumpalan gelap
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI * 2f;
            Vector3 p = new Vector3(Mathf.Cos(a) * 0.8f, Mathf.Sin(a) * 0.7f + 0.1f, 0f);
            float sk = Random.Range(2.2f, 3.2f);
            Vector3 skala = new Vector3(sk, sk, 1f);
            Sprite sp = (i % 2 == 0) ? puffBerawan1 : puffBerawan2;
            SpriteRenderer s = TambahSprite(kabutMemori, sp, p, skala, gelap, 550);
            s.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            DaftarBagian(s, p, skala, Random.Range(0f, 6.28f), gelap.a, false);
        }

        // ekor kabut di bawah
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = new Vector3(-0.9f + 0.9f * i, -1.3f - 0.15f * (i % 2), 0f);
            Vector3 skala = new Vector3(1.3f, 2.2f, 1f);
            SpriteRenderer s = TambahSprite(kabutMemori, puffBerawan1, p, skala, gelap, 549);
            DaftarBagian(s, p, skala, Random.Range(0f, 6.28f), gelap.a, false);
        }

        // mata menyala (+ cahaya di sekitarnya)
        for (int sisi = -1; sisi <= 1; sisi += 2)
        {
            Vector3 p = new Vector3(0.5f * sisi, 0.35f, 0f);

            Vector3 skGlow = new Vector3(1.8f, 1.2f, 1f);
            DaftarBagian(TambahSprite(kabutMemori, puffLembut, p, skGlow, glowMata, 551),
                         p, skGlow, 0f, glowMata.a, true);

            Vector3 skMata = new Vector3(0.8f, 0.45f, 1f);
            DaftarBagian(TambahSprite(kabutMemori, puffLembut, p, skMata, mataWarna, 552),
                         p, skMata, 0f, mataWarna.a, true);
        }
    }

    void DaftarBagian(SpriteRenderer s, Vector3 pos, Vector3 skala, float fase, float alpha, bool mata, bool goyang = true)
    {
        kmGoyang.Add(goyang);
        kmSr.Add(s);
        kmPos.Add(pos);
        kmSkala.Add(skala);
        kmFase.Add(fase);
        kmAlpha.Add(alpha);
        kmMata.Add(mata);
        kmWarna.Add(s != null ? s.color : Color.white);   // simpan warna asli supaya RGB tidak ikut berubah
    }

    IEnumerator MunculkanKabutMemori(float durasi)
    {
        float t = 0f;
        while (t < durasi)
        {
            t += Time.deltaTime;
            munculKabutMemori = Mathf.Clamp01(t / Mathf.Max(0.01f, durasi));
            yield return null;
        }
        munculKabutMemori = 1f;
    }

    // Posisi, ukuran, goyang, kedip (warna diurus TerapkanWarnaKabutMemori di LateUpdate)
    void AnimasiKabutMemori()
    {
        if (kabutMemori == null) return;

        float t = Time.time;
        float m = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(munculKabutMemori));

        kabutMemori.localScale = Vector3.one * skalaDasarKabut * skalaKabutMemori * Mathf.Lerp(0.6f, 1f, m);
        kabutMemori.position = posDasarKabut + new Vector3(0f, Mathf.Sin(t * 0.9f) * 0.012f * tinggiLayarPanggung, 0f);

        // kedip sebentar tiap 3.5 detik
        float kedip = Mathf.Repeat(t, 3.5f) > 3.35f ? 0.1f : 1f;

        for (int i = 0; i < kmSr.Count; i++)
        {
            SpriteRenderer s = kmSr[i];
            if (s == null) continue;

            if (kmGoyang[i])
            {
                float f = kmFase[i];
                Vector3 goyang = new Vector3(Mathf.Sin(t * 0.8f + f) * 0.18f, Mathf.Cos(t * 0.6f + f) * 0.15f, 0f);
                s.transform.localPosition = kmPos[i] + goyang;
            }

            if (kmMata[i])
            {
                Vector3 sk = kmSkala[i];
                sk.y *= kedip;
                s.transform.localScale = sk;
            }
        }
    }

    // Dipanggil di LateUpdate: berjalan setelah Animator, jadi alpha/warna tidak ditimpa
    void TerapkanWarnaKabutMemori()
    {
        if (kabutMemori == null) return;

        float m = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(munculKabutMemori));

        for (int i = 0; i < kmSr.Count; i++)
        {
            SpriteRenderer s = kmSr[i];
            if (s == null) continue;

            Color c = kmWarna[i];
            c.a = kmAlpha[i] * m;
            s.color = c;
        }
    }

    // =====================================
    // SPRITE BUATAN (gradien lembut + noise)
    // =====================================

    static Sprite BuatPuff(int ukuran, float seed, float noise)
    {
        Texture2D tex = new Texture2D(ukuran, ukuran, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] px = new Color[ukuran * ukuran];
        float c = (ukuran - 1) * 0.5f;

        for (int y = 0; y < ukuran; y++)
        {
            for (int x = 0; x < ukuran; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                float f = Mathf.Clamp01(1f - d);
                f = f * f * (3f - 2f * f);

                float n1 = Mathf.PerlinNoise(seed + x * 3f / ukuran, seed + y * 3f / ukuran);
                float n2 = Mathf.PerlinNoise(seed + 50f + x * 7f / ukuran, seed + 50f + y * 7f / ukuran);
                float n = (n1 * 0.65f + n2 * 0.35f) * 1.5f;

                float a = f * Mathf.Lerp(1f, n, noise);
                px[y * ukuran + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, ukuran, ukuran), new Vector2(0.5f, 0.5f), ukuran);
    }

    static Sprite BuatVignette(int ukuran)
    {
        Texture2D tex = new Texture2D(ukuran, ukuran, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] px = new Color[ukuran * ukuran];
        float c = (ukuran - 1) * 0.5f;

        for (int y = 0; y < ukuran; y++)
        {
            for (int x = 0; x < ukuran; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.35f) / 0.65f));
                px[y * ukuran + x] = new Color(0f, 0f, 0f, a);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, ukuran, ukuran), new Vector2(0.5f, 0.5f), ukuran);
    }
}
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [System.Serializable]
    public struct SoundItem
    {
        public string namaSuara;
        public AudioClip clipAudio;

        [Tooltip("Penyesuaian kerasnya klip ini (dB) untuk menyamakan kerasnya antar lagu/suara. 0 = tidak diubah, -6 = kira-kira setengah keras, -12 = kira-kira seperempat.")]
        [Range(-30f, 6f)] public float penyesuaianDb;
    }

    [Header("Daftar SFX")]
    public List<SoundItem> daftarSFX = new List<SoundItem>();

    [Header("Daftar BGM")]
    public List<SoundItem> daftarBGM = new List<SoundItem>();

    [Header("Pengaturan Fade")]
    public float fadeDuration = 2f;

    [Header("Volume Default (pertama kali main di laptop baru)")]
    [Range(0f, 1f)] public float defaultBGM = 0.5f;
    [Range(0f, 1f)] public float defaultSFX = 0.8f;

    [Header("Kurva Volume")]
    [Tooltip("Slider Unity itu linear, jadi di angka kecil suara masih terasa keras. Eksponen ini membuat slider lebih halus di volume kecil. 1 = linear (lama), 2 = disarankan, 3 = lebih curam lagi.")]
    [Range(1f, 4f)] public float eksponenVolume = 2f;

    [Header("Debug")]
    public bool logPerubahanVolume = false;

    private const string KEY_BGM = "BGMVolume";
    private const string KEY_SFX = "SFXVolume";
    private const float FALLBACK_BGM = 0.5f;
    private const float FALLBACK_SFX = 0.8f;

    // Dipanggil setiap volume berubah / scene berpindah, supaya slider dan
    // AudioSource lain di scene (narasi, video) ikut mengikuti volume yang sama.
    public static event System.Action SaatVolumeBerubah;

    private AudioSource sfxSource;
    private AudioSource bgmSource;
    private AudioSource loopSource;

    private Dictionary<AudioClip, float> posisiBGM = new Dictionary<AudioClip, float>();

    private string sceneSekarang;
    private Coroutine fadeCoroutine;

    private float bgmVolume = 0.5f;
    private float sfxVolume = 0.8f;

    // Pengali SEMENTARA untuk BGM (mis. dikecilkan saat video intro).
    // Tidak mengubah volume pilihan pemain dan tidak disimpan. Kembali ke 1 otomatis saat pindah scene.
    private float bgmPengali = 1f;
    // Penyesuaian kerasnya klip yang sedang diputar (dari 'Penyesuaian Db' di daftar BGM / SFX)
    private float gainKlipBGM = 1f;
    private float gainLoop = 1f;

    private float BGMEfektif { get { return Kurva(bgmVolume) * bgmPengali * gainKlipBGM; } }
    private float SFXEfektif { get { return Kurva(sfxVolume); } }
    private float LoopEfektif { get { return SFXEfektif * gainLoop; } }

    // 0 dB = tidak berubah, -6 dB = kira-kira setengah amplitudo
    private static float DbKeGain(float db)
    {
        return Mathf.Pow(10f, db / 20f);
    }

    // Nilai slider (0-1) diubah ke volume sebenarnya. Dengan eksponen 2: slider 0.5 -> 0.25, slider 0.2 -> 0.04.
    private float Kurva(float v)
    {
        return Mathf.Pow(Mathf.Clamp01(v), Mathf.Max(1f, eksponenVolume));
    }

    // Referensi Rigidbody Player untuk Footstep
    private Rigidbody2D playerRb;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
#if UNITY_EDITOR
            Debug.Log("[Audio] AudioManager duplikat di scene '" + SceneManager.GetActiveScene().name + "' dihancurkan (pakai yang lama).");
#endif
            Destroy(gameObject);
            return;
        }

        AudioSource[] sources = GetComponents<AudioSource>();

        if (sources.Length > 0)
            sfxSource = sources[0];
        else
            sfxSource = gameObject.AddComponent<AudioSource>();

        if (sources.Length > 1)
            bgmSource = sources[1];
        else
            bgmSource = gameObject.AddComponent<AudioSource>();

        if (sources.Length > 2)
            loopSource = sources[2];
        else
            loopSource = gameObject.AddComponent<AudioSource>();

        sfxSource.playOnAwake = false;
        bgmSource.playOnAwake = false;
        loopSource.playOnAwake = false;

        // Muat volume tersimpan (per laptop). Kalau belum ada, pakai default.
        bgmVolume = PlayerPrefs.GetFloat(KEY_BGM, defaultBGM);
        sfxVolume = PlayerPrefs.GetFloat(KEY_SFX, defaultSFX);

        sfxSource.volume = SFXEfektif;
        loopSource.volume = LoopEfektif;
        bgmSource.volume = BGMEfektif;

#if UNITY_EDITOR
        Debug.Log("[Audio] AudioManager DIBUAT di scene '" + SceneManager.GetActiveScene().name + "': BGM=" + bgmVolume.ToString("0.00") +
                  ", SFX=" + sfxVolume.ToString("0.00") + " (tersimpan di PlayerPrefs: " + PlayerPrefs.HasKey(KEY_BGM) + ")");
#endif

        SceneManager.sceneLoaded += GantiScene;
    }

#if UNITY_EDITOR
    // Dipanggil saat nilai di Inspector diubah. Saat Play mode, 'Penyesuaian Db' musik yang sedang main langsung terdengar.
    void OnValidate()
    {
        if (!Application.isPlaying || bgmSource == null || string.IsNullOrEmpty(sceneSekarang)) return;

        SoundItem s = daftarBGM.Find(x => x.namaSuara == sceneSekarang);
        if (s.clipAudio == null) return;

        gainKlipBGM = DbKeGain(s.penyesuaianDb);
        if (fadeCoroutine == null) bgmSource.volume = BGMEfektif;
    }
#endif

    void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= GantiScene;
            Instance = null;
        }
    }

    // Mendeteksi perpindahan scene dan otomatis putar BGM sesuai nama scene
    void GantiScene(Scene scene, LoadSceneMode mode)
    {
        string namaSceneBaru = scene.name;

        // Reset pencarian player setiap pindah scene
        playerRb = null;

        // Pengecilan sementara tidak ikut ke scene berikutnya (scene yang butuh akan memanggilnya lagi di Start)
        bgmPengali = 1f;

        // Volume yang diatur pemain harus tetap sama di scene baru
        // (juga menyimpannya lagi kalau PlayerPrefs sempat dihapus, mis. saat New Game)
        TerapkanVolumeSekarang();

        // Fade-out akhir game (SceneTimer) menurunkan volume master ke 0. Kalau tidak dikembalikan,
        // scene tanpa pengaturan suara (mis. Credit) akan senyap. Script scene yang mau mengaturnya
        // sendiri tetap menang karena Start() berjalan setelah ini.
        AudioListener.volume = 1f;

#if UNITY_EDITOR
        StartCoroutine(LaporSuaraAktif(namaSceneBaru, 2f));
#endif

        if (sceneSekarang == namaSceneBaru)
            return;

        SoundItem sound = daftarBGM.Find(s => s.namaSuara == namaSceneBaru);

        if (sound.clipAudio == null)
        {
            Debug.LogWarning("BGM scene '" + namaSceneBaru + "' tidak ditemukan di daftar BGM!");
            return;
        }

        if (bgmSource.clip == sound.clipAudio && bgmSource.isPlaying)
        {
            sceneSekarang = namaSceneBaru;
            gainKlipBGM = DbKeGain(sound.penyesuaianDb);
            if (fadeCoroutine == null) bgmSource.volume = BGMEfektif;
            return;
        }

        if (bgmSource.clip != null)
        {
            posisiBGM[bgmSource.clip] = bgmSource.time;
        }

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        bgmSource.Stop();
        PlayBGM(namaSceneBaru);
    }

    // Memutar BGM berdasarkan nama scene/string
    public void PlayBGM(string nama)
    {
        SoundItem sound = daftarBGM.Find(s => s.namaSuara == nama);

        if (sound.clipAudio == null)
        {
            Debug.LogWarning("BGM '" + nama + "' tidak ditemukan!");
            return;
        }

        sceneSekarang = nama;
        gainKlipBGM = DbKeGain(sound.penyesuaianDb);

        bgmSource.clip = sound.clipAudio;
        bgmSource.loop = true;

        if (posisiBGM.ContainsKey(sound.clipAudio))
            bgmSource.time = posisiBGM[sound.clipAudio];
        else
            bgmSource.time = 0;

        // Hentikan fade lama (kalau ada) supaya tidak bentrok
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        bgmSource.volume = 0;
        bgmSource.Play();

        fadeCoroutine = StartCoroutine(FadeIn());
    }

    // Fade in BGM. Target dibaca dari bgmVolume terbaru.
    IEnumerator FadeIn()
    {
        float waktu = 0;

        if (fadeDuration <= 0)
        {
            bgmSource.volume = BGMEfektif;
            fadeCoroutine = null;
            yield break;
        }

        while (waktu < fadeDuration)
        {
            waktu += Time.unscaledDeltaTime;

            bgmSource.volume = Mathf.Lerp(0, BGMEfektif, waktu / fadeDuration);

            yield return null;
        }

        bgmSource.volume = BGMEfektif;
        fadeCoroutine = null;
    }

    // SFX sekali putar
    public void PlaySFX(string nama)
    {
#if UNITY_EDITOR
        // DIAGNOSA: tunjukkan script mana yang memutar SFX ini (klik baris di Console, lihat tumpukan di bawahnya)
        Debug.Log("[Audio] PlaySFX '" + nama + "' di scene '" + SceneManager.GetActiveScene().name + "'\n" + System.Environment.StackTrace);
#endif
        SoundItem sound = daftarSFX.Find(s => s.namaSuara == nama);

        if (sound.clipAudio != null)
        {
            sfxSource.PlayOneShot(sound.clipAudio, DbKeGain(sound.penyesuaianDb));
        }
        else
        {
            Debug.LogWarning("SFX '" + nama + "' tidak ditemukan!");
        }
    }

    // SFX berulang (contoh: suara langkah kaki)
    public void PlayLoopSFX(string nama)
    {
        SoundItem sound = daftarSFX.Find(s => s.namaSuara == nama);

        if (sound.clipAudio == null)
        {
            Debug.LogWarning("SFX Loop '" + nama + "' tidak ditemukan!");
            return;
        }

        // Kalau clip yang sama sedang berputar, jangan di-restart
        if (loopSource.isPlaying && loopSource.clip == sound.clipAudio)
            return;

        loopSource.Stop();
        loopSource.clip = sound.clipAudio;
        loopSource.loop = true;
        gainLoop = DbKeGain(sound.penyesuaianDb);
        loopSource.volume = LoopEfektif;
        loopSource.Play();
    }

    // Menghentikan SFX looping
    public void StopLoopSFX()
    {
        if (loopSource != null && loopSource.isPlaying)
            loopSource.Stop();
    }

    // ===== PENGATURAN VOLUME =====

    public void SetBGMVolume(float volume)
    {
        if (logPerubahanVolume)
            Debug.Log("SetBGMVolume: " + volume + "\n" + System.Environment.StackTrace);

        bgmVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(KEY_BGM, bgmVolume);
        PlayerPrefs.Save();

#if UNITY_EDITOR
        Debug.Log("[Audio] Slider BGM diubah ke " + bgmVolume.ToString("0.00") + " (scene '" + SceneManager.GetActiveScene().name + "')");
#endif
        if (SaatVolumeBerubah != null) SaatVolumeBerubah();

        if (bgmSource == null) return;

        // Kalau sedang fade-in, hentikan supaya tidak menimpa nilai dari slider
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        bgmSource.volume = BGMEfektif;
    }

    public void SetSFXVolume(float volume)
    {
        if (logPerubahanVolume)
            Debug.Log("SetSFXVolume: " + volume + "\n" + System.Environment.StackTrace);

        sfxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(KEY_SFX, sfxVolume);
        PlayerPrefs.Save();

#if UNITY_EDITOR
        Debug.Log("[Audio] Slider SFX diubah ke " + sfxVolume.ToString("0.00") + " (scene '" + SceneManager.GetActiveScene().name + "')");
#endif
        if (SaatVolumeBerubah != null) SaatVolumeBerubah();

        if (sfxSource != null)
            sfxSource.volume = SFXEfektif;

        if (loopSource != null)
            loopSource.volume = LoopEfektif;
    }

    public float GetBGMVolume() { return bgmVolume; }
    public float GetSFXVolume() { return sfxVolume; }

    // Kecilkan / bisukan BGM SEMENTARA tanpa menimpa volume pilihan pemain.
    // 1 = normal (sesuai slider), 0.2 = 20% dari volume slider, 0 = hening.
    // Pakai ini (BUKAN SetBGMVolume) untuk efek sementara seperti video intro.
    public void SetBGMPengaliSementara(float pengali)
    {
        bgmPengali = Mathf.Clamp01(pengali);
        if (bgmSource != null && fadeCoroutine == null)
            bgmSource.volume = BGMEfektif;
    }

    public void ResetBGMPengali()
    {
        SetBGMPengaliSementara(1f);
    }

    // ===== AKSES VOLUME DARI MANA SAJA =====
    // Tetap jalan walau AudioManager belum ada di scene ini (mis. di Main Menu):
    // nilainya dibaca/disimpan lewat PlayerPrefs, lalu dipakai AudioManager saat muncul.

    public static float VolumeBGMSekarang
    {
        get { return Instance != null ? Instance.bgmVolume : PlayerPrefs.GetFloat(KEY_BGM, FALLBACK_BGM); }
    }

    public static float VolumeSFXSekarang
    {
        get { return Instance != null ? Instance.sfxVolume : PlayerPrefs.GetFloat(KEY_SFX, FALLBACK_SFX); }
    }

    // Volume "sebenarnya" (sudah lewat kurva volume) untuk suara di LUAR AudioManager,
    // mis. AudioSource milik script lain. Kalikan dengan volume aslinya.
    public static float VolumeSFXEfektif
    {
        get
        {
            if (Instance != null) return Instance.SFXEfektif;
            return Mathf.Pow(Mathf.Clamp01(PlayerPrefs.GetFloat(KEY_SFX, FALLBACK_SFX)), 2f);
        }
    }

    public static float VolumeBGMEfektif
    {
        get
        {
            if (Instance != null) return Instance.Kurva(Instance.bgmVolume);
            return Mathf.Pow(Mathf.Clamp01(PlayerPrefs.GetFloat(KEY_BGM, FALLBACK_BGM)), 2f);
        }
    }

    public static void UbahVolumeBGM(float volume)
    {
        if (Instance != null)
        {
            Instance.SetBGMVolume(volume);
            return;
        }

        PlayerPrefs.SetFloat(KEY_BGM, Mathf.Clamp01(volume));
        PlayerPrefs.Save();
        if (SaatVolumeBerubah != null) SaatVolumeBerubah();
    }

    public static void UbahVolumeSFX(float volume)
    {
        if (Instance != null)
        {
            Instance.SetSFXVolume(volume);
            return;
        }

        PlayerPrefs.SetFloat(KEY_SFX, Mathf.Clamp01(volume));
        PlayerPrefs.Save();
        if (SaatVolumeBerubah != null) SaatVolumeBerubah();
    }

#if UNITY_EDITOR
    // ---- PANEL DIAGNOSA DI LAYAR (hanya di Editor) ----
    bool hudTampil = false;
    float hudWaktu;
    string hudTeks = "";

    string BuatTeksHud()
    {
        string t = "AUDIO  (F8 sembunyikan | F9 laporkan ke Console)" +
                   "\nScene: " + SceneManager.GetActiveScene().name +
                   "   AudioListener.volume: " + AudioListener.volume.ToString("0.00") + (AudioListener.pause ? " PAUSE" : "");

        if (bgmSource != null)
        {
            t += "\nBGM  slider " + bgmVolume.ToString("0.00") + "  ->  volume sumber " + bgmSource.volume.ToString("0.000") +
                 "  | klip: " + (bgmSource.clip != null ? bgmSource.clip.name : "-") +
                 "  | gain klip " + gainKlipBGM.ToString("0.00") + "  | pengali " + bgmPengali.ToString("0.00") +
                 (fadeCoroutine != null ? "  | FADE-IN" : "");
        }
        if (sfxSource != null)
            t += "\nSFX  slider " + sfxVolume.ToString("0.00") + "  ->  volume sumber " + sfxSource.volume.ToString("0.000");

        foreach (AudioSource a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (a == null || !a.isPlaying || a == bgmSource || a == sfxSource || a == loopSource) continue;
            t += "\nLAIN (tidak ikut slider): " + JalurObjek(a.transform) + "  volume " + a.volume.ToString("0.00");
        }
        return t;
    }

    void OnGUI()
    {
        if (!hudTampil || string.IsNullOrEmpty(hudTeks)) return;

        float skala = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(skala, skala, 1f));

        GUIStyle gaya = new GUIStyle(GUI.skin.box);
        gaya.alignment = TextAnchor.UpperLeft;
        gaya.fontSize = 12;
        gaya.wordWrap = false;
        gaya.normal.textColor = Color.white;

        Vector2 ukuran = gaya.CalcSize(new GUIContent(hudTeks));
        GUI.Box(new Rect(8f, 8f, ukuran.x + 16f, ukuran.y + 12f), hudTeks, gaya);
    }

    // DIAGNOSA (hanya di Editor): daftar semua suara yang sedang main beserta volumenya.
    // Otomatis 2 detik setelah pindah scene, atau tekan F9 kapan saja.
    IEnumerator LaporSuaraAktif(string namaScene, float tunda)
    {
        if (tunda > 0f) yield return new WaitForSecondsRealtime(tunda);

        string laporan = "[Audio] Suara yang sedang main di '" + namaScene + "' (AudioListener.volume=" + AudioListener.volume.ToString("0.00") +
                         ", BGM slider=" + bgmVolume.ToString("0.00") + ", SFX slider=" + sfxVolume.ToString("0.00") + "):";
        int jumlah = 0;

        foreach (AudioSource a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (a == null || !a.isPlaying) continue;
            jumlah++;

            string ket;
            if (a == bgmSource) ket = "  <- BGM AudioManager";
            else if (a == sfxSource) ket = "  <- SFX AudioManager";
            else if (a == loopSource) ket = "  <- Loop AudioManager";
            else ket = "  <- BUKAN dari AudioManager (tidak ikut slider)";

            laporan += "\n   - " + JalurObjek(a.transform) + " | klip: " + (a.clip != null ? a.clip.name : "-") +
                       " | volume: " + a.volume.ToString("0.00") + (a.mute ? " | MUTE" : "") + ket;
        }

        foreach (VideoPlayer vp in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
        {
            if (vp == null || !vp.isPlaying) continue;
            jumlah++;
            laporan += "\n   - VideoPlayer " + JalurObjek(vp.transform) + " | mode audio: " + vp.audioOutputMode;
        }

        if (jumlah == 0) laporan += "\n   (tidak ada AudioSource atau video yang sedang main)";
        Debug.Log(laporan);
    }

    static string JalurObjek(Transform t)
    {
        string jalur = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            jalur = t.name + "/" + jalur;
        }
        return jalur;
    }
#endif

    void TerapkanVolumeSekarang()
    {
#if UNITY_EDITOR
        Debug.Log("[Audio] Pindah scene ke '" + SceneManager.GetActiveScene().name + "': BGM=" + bgmVolume.ToString("0.00") + ", SFX=" + sfxVolume.ToString("0.00"));
#endif

        PlayerPrefs.SetFloat(KEY_BGM, bgmVolume);
        PlayerPrefs.SetFloat(KEY_SFX, sfxVolume);
        PlayerPrefs.Save();

        if (sfxSource != null) sfxSource.volume = SFXEfektif;
        if (loopSource != null) loopSource.volume = LoopEfektif;
        if (bgmSource != null && fadeCoroutine == null) bgmSource.volume = BGMEfektif;

        if (SaatVolumeBerubah != null) SaatVolumeBerubah();
    }

    // Cek gerakan Player untuk suara langkah kaki otomatis
    void Update()
    {
#if UNITY_EDITOR
        // DIAGNOSA: tekan F9 kapan saja (mis. saat terdengar terlalu keras) untuk melihat semua suara yang sedang main
        if (Input.GetKeyDown(KeyCode.F9))
            StartCoroutine(LaporSuaraAktif(SceneManager.GetActiveScene().name, 0f));

        // Panel diagnosa di layar Game: F8 untuk tampil / sembunyi
        if (Input.GetKeyDown(KeyCode.F8)) hudTampil = !hudTampil;
        if (hudTampil && Time.unscaledTime - hudWaktu > 0.25f)
        {
            hudWaktu = Time.unscaledTime;
            hudTeks = BuatTeksHud();
        }
#endif
        // Cari referensi player jika belum ada atau hancur karena ganti scene
        if (playerRb == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerRb = player.GetComponent<Rigidbody2D>();
            }
            return;
        }

        if (playerRb.linearVelocity.sqrMagnitude > 0.05f)
        {
            PlayLoopSFX("Footstep");
        }
        else
        {
            StopLoopSFX();
        }
    }
}
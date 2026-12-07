using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [System.Serializable]
    public struct SoundItem
    {
        public string namaSuara;
        public AudioClip clipAudio;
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

    [Header("Debug")]
    public bool logPerubahanVolume = false;

    private const string KEY_BGM = "BGMVolume";
    private const string KEY_SFX = "SFXVolume";

    private AudioSource sfxSource;
    private AudioSource bgmSource;
    private AudioSource loopSource;

    private Dictionary<AudioClip, float> posisiBGM = new Dictionary<AudioClip, float>();

    private string sceneSekarang;
    private Coroutine fadeCoroutine;

    private float bgmVolume = 0.5f;
    private float sfxVolume = 0.8f;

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

        sfxSource.volume = sfxVolume;
        loopSource.volume = sfxVolume;
        bgmSource.volume = bgmVolume;

        SceneManager.sceneLoaded += GantiScene;
    }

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
            bgmSource.volume = bgmVolume;
            fadeCoroutine = null;
            yield break;
        }

        while (waktu < fadeDuration)
        {
            waktu += Time.unscaledDeltaTime;

            bgmSource.volume = Mathf.Lerp(0, bgmVolume, waktu / fadeDuration);

            yield return null;
        }

        bgmSource.volume = bgmVolume;
        fadeCoroutine = null;
    }

    // SFX sekali putar
    public void PlaySFX(string nama)
    {
        SoundItem sound = daftarSFX.Find(s => s.namaSuara == nama);

        if (sound.clipAudio != null)
        {
            sfxSource.PlayOneShot(sound.clipAudio);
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
        loopSource.volume = sfxVolume;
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

        if (bgmSource == null) return;

        // Kalau sedang fade-in, hentikan supaya tidak menimpa nilai dari slider
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        bgmSource.volume = bgmVolume;
    }

    public void SetSFXVolume(float volume)
    {
        if (logPerubahanVolume)
            Debug.Log("SetSFXVolume: " + volume + "\n" + System.Environment.StackTrace);

        sfxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(KEY_SFX, sfxVolume);
        PlayerPrefs.Save();

        if (sfxSource != null)
            sfxSource.volume = sfxVolume;

        if (loopSource != null)
            loopSource.volume = sfxVolume;
    }

    public float GetBGMVolume() { return bgmVolume; }
    public float GetSFXVolume() { return sfxVolume; }

    // Cek gerakan Player untuk suara langkah kaki otomatis
    void Update()
    {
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
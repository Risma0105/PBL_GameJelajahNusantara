using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [Header("Panels")]
    public GameObject panelMainMenu;
    public GameObject panelLoading;
    public GameObject uiGameObj;

    [Header("Loading Component")]
    public Slider sliderLoading;
    public float durasiLoading = 2.5f;

    [Header("Sprite Tombol (UI Image)")]
    public Image tombolPlayImage;
    public Sprite spriteMulai;
    public Sprite spriteResume;

    [Header("Tutorial Awal (hanya jika belum ada progress)")]
    [Tooltip("Tarik objek yang berisi komponen SpotlightTutorial (id: menu). Komponen itu harus aktif sejak awal scene dan 'Mulai Otomatis'-nya dimatikan.")]
    public SpotlightTutorial tutorialMenu;
    [Tooltip("Jeda setelah menu muncul sebelum tutorial mulai (detik).")]
    public float jedaTutorial = 0.5f;

    private static bool sudahPernahLoadingAwal = false;

    void Awake()
    {
        // Awake jalan sebelum semua Start, jadi tutorial dipastikan TIDAK mulai sendiri saat loading.
        // Kita yang memanggilnya setelah panel menu tampil.
        if (tutorialMenu != null) tutorialMenu.mulaiOtomatis = false;
    }

    void Start()
    {
        PerbaruiSpriteTombol();

        if (!sudahPernahLoadingAwal)
        {
            sudahPernahLoadingAwal = true;

            if (panelLoading != null) panelLoading.SetActive(true);
            if (panelMainMenu != null) panelMainMenu.SetActive(false);
            if (uiGameObj != null) uiGameObj.SetActive(false);

            StartCoroutine(JalankanLoadingAwal());
        }
        else
        {
            if (panelLoading != null) panelLoading.SetActive(false);
            if (panelMainMenu != null) panelMainMenu.SetActive(true);
            if (uiGameObj != null) uiGameObj.SetActive(true);

            StartCoroutine(MulaiTutorialMenu());
        }
    }

    IEnumerator JalankanLoadingAwal()
    {
        float timer = 0f;

        while (timer < durasiLoading)
        {
            timer += Time.deltaTime;
            if (sliderLoading != null)
            {
                sliderLoading.value = timer / durasiLoading;
            }
            yield return null;
        }

        if (panelLoading != null) panelLoading.SetActive(false);
        if (panelMainMenu != null) panelMainMenu.SetActive(true);
        if (uiGameObj != null) uiGameObj.SetActive(true);

        // Menu sudah tampil -> baru mulai tutorial
        StartCoroutine(MulaiTutorialMenu());
    }

    // Tutorial hanya untuk pemain yang belum punya progress
    IEnumerator MulaiTutorialMenu()
    {
        if (tutorialMenu == null)
        {
            Debug.LogWarning("[MainMenu] Kolom 'Tutorial Menu' belum diisi, tutorial tidak jalan.");
            yield break;
        }

        // Centang 'Abaikan Riwayat' di komponen tutorial = paksa tampil (untuk testing)
        bool sudahAdaProgress = PlayerPrefs.GetInt("GameSudahDimulai", 0) == 1;
        if (sudahAdaProgress && !tutorialMenu.abaikanRiwayat)
        {
            Debug.Log("[MainMenu] Tutorial dilewati: sudah ada progress (GameSudahDimulai = 1). Untuk testing: centang 'Abaikan Riwayat' atau Edit > Clear All PlayerPrefs.");
            yield break;
        }

        yield return new WaitForSecondsRealtime(jedaTutorial);
        tutorialMenu.Mulai();
    }

    void PerbaruiSpriteTombol()
    {
        if (tombolPlayImage != null)
        {
            bool sudahPernahMain = PlayerPrefs.GetInt("GameSudahDimulai", 0) == 1;

            if (sudahPernahMain && spriteResume != null)
            {
                tombolPlayImage.sprite = spriteResume;
            }
            else if (!sudahPernahMain && spriteMulai != null)
            {
                tombolPlayImage.sprite = spriteMulai;
            }
        }
    }

    // Fungsi saat tombol Start / Resume diklik di Main Menu
    public void TombolPlay()
    {
        bool sudahPernahMain = PlayerPrefs.GetInt("GameSudahDimulai", 0) == 1;

        if (sudahPernahMain)
        {
            // --- JIKA RESUME: Ambil nama scene terakhir yang terekam ---
            string sceneTerakhir = PlayerPrefs.GetString("SceneTerakhir", "08_Prolog");

            if (sceneTerakhir == "00_MainMenu" || string.IsNullOrEmpty(sceneTerakhir))
            {
                sceneTerakhir = "08_Prolog";
            }

            Debug.Log("▶️ Melanjutkan permainan ke scene: " + sceneTerakhir);
            SceneManager.LoadScene(sceneTerakhir);
        }
        else
        {
            // --- JIKA START BARU: putar video intro dulu, baru prolog ---
            // Volume hasil atur pemain jangan ikut terhapus
            float simpanBGM = PlayerPrefs.GetFloat("BGMVolume", -1f);
            float simpanSFX = PlayerPrefs.GetFloat("SFXVolume", -1f);

            PlayerPrefs.DeleteAll();   // hapus data lama (bahan terambil, dll)

            if (simpanBGM >= 0f) PlayerPrefs.SetFloat("BGMVolume", simpanBGM);
            if (simpanSFX >= 0f) PlayerPrefs.SetFloat("SFXVolume", simpanSFX);

            PlayerPrefs.SetInt("GameSudahDimulai", 1);
            PlayerPrefs.SetString("SceneTerakhir", "08_Prolog");
            PlayerPrefs.Save();

            SceneManager.LoadScene("09_VideoIntro");
        }
    }
}
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class GameSettingsManager : MonoBehaviour
{
    [Header("Panel Settings Utama")]
    public GameObject panelSettings;

    [Header("Tombol Pause / Resume")]
    public TMP_Text teksTombolPause;

    [Header("Volume Awal (kalau pemain belum pernah mengatur)")]
    [Range(0f, 1f)] public float volumeAwal = 0.5f;

    private bool isGamePaused = false;

    void Start()
    {
        // Pastikan panel settings tertutup
        if (panelSettings != null)
            panelSettings.SetActive(false);

        // Pastikan game berjalan saat awal
        Time.timeScale = 1f;
        isGamePaused = false;

        if (teksTombolPause != null)
            teksTombolPause.text = "Pause";

        SiapkanVolume();
    }

    // Terapkan volume tersimpan dan sambungkan slider
    void SiapkanVolume()
    {
        AudioListener.volume = 1f;

        float bgm = PlayerPrefs.GetFloat("VolumeBGM", volumeAwal);
        float sfx = PlayerPrefs.GetFloat("VolumeSFX", volumeAwal);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetBGMVolume(bgm);
            AudioManager.Instance.SetSFXVolume(sfx);
        }

        PasangSlider("BGM", bgm, AturVolumeBGM);
        PasangSlider("SFX", sfx, AturVolumeSFX);
    }

    // Cari slider berdasarkan nama object di dalam panel settings
    void PasangSlider(string nama, float nilai, UnityEngine.Events.UnityAction<float> aksi)
    {
        if (panelSettings == null) return;

        Transform t = panelSettings.transform.Find(nama);
        Slider slider = t != null ? t.GetComponent<Slider>() : null;

        if (slider == null)
        {
            Debug.LogWarning("Slider '" + nama + "' tidak ditemukan di panel settings!");
            return;
        }

        slider.SetValueWithoutNotify(nilai);
        slider.onValueChanged.AddListener(aksi);
    }

    // 1. Membuka Panel Settings
    public void TogglePanelSettings()
    {
        if (panelSettings != null)
            panelSettings.SetActive(!panelSettings.activeSelf);
    }

    // 2. Pause dan Resume Game
    public void PauseGameTotal()
    {
        isGamePaused = !isGamePaused;
        Time.timeScale = isGamePaused ? 0f : 1f;

        if (teksTombolPause != null)
            teksTombolPause.text = isGamePaused ? "Resume" : "Pause";
    }

    // 3. Kembali ke Home
    public void KembaliKePlayerHub(string namaSceneHub)
    {
        Time.timeScale = 1f;
        isGamePaused = false;

        SceneManager.LoadScene(namaSceneHub);
    }

    // 4. Mengatur Volume Musik
    public void AturVolumeBGM(float volume)
    {
        PlayerPrefs.SetFloat("VolumeBGM", volume);

        if (AudioManager.Instance != null)
            AudioManager.Instance.SetBGMVolume(volume);
    }

    // 5. Mengatur Volume Efek Suara
    public void AturVolumeSFX(float volume)
    {
        PlayerPrefs.SetFloat("VolumeSFX", volume);

        if (AudioManager.Instance != null)
            AudioManager.Instance.SetSFXVolume(volume);
    }
}
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class GameSettingManager : MonoBehaviour
{
    [Header("Panel Settings Utama")]
    public GameObject panelSettings;

    [Header("Tombol Pause / Resume")]
    public TMP_Text teksTombolPause;

    [Header("Slider Volume (opsional)")]
    [Tooltip("Boleh dikosongkan. Slider di dalam Panel Settings yang belum punya komponen VolumeSlider akan dipasangi otomatis (ditebak dari nama / teks labelnya: BGM, Music, Sound, SFX, Effect).")]
    public Slider sliderBGM;
    public Slider sliderSFX;

    private bool isGamePaused = false;

    void Awake()
    {
        PasangSliderVolume();
    }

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

        // Volume master penuh. Volume musik & efek SENGAJA tidak diatur di sini:
        // itu tugas AudioManager (satu-satunya tempat penyimpanan volume) dan
        // komponen VolumeSlider yang menempel di tiap slider (BGM / SFX).
        AudioListener.volume = 1f;
    }

    // ===== PEMASANGAN SLIDER VOLUME =====
    // Setiap slider volume butuh komponen VolumeSlider supaya posisinya sama dengan volume tersimpan.
    // Kalau lupa dipasang di sebuah scene, slider akan tampil di posisi bawaan (0) walau suaranya benar.
    // Fungsi ini memasangnya otomatis supaya tidak perlu dilakukan satu per satu di tiap scene.
    void PasangSliderVolume()
    {
        if (sliderBGM != null) PastikanVolumeSlider(sliderBGM, VolumeSlider.Tipe.BGM);
        if (sliderSFX != null) PastikanVolumeSlider(sliderSFX, VolumeSlider.Tipe.SFX);

        if (panelSettings == null) return;

        foreach (Slider s in panelSettings.GetComponentsInChildren<Slider>(true))
        {
            if (s == null || s.GetComponent<VolumeSlider>() != null) continue;

            int tebakan = TebakTipe(s);
            if (tebakan == 1)
                PastikanVolumeSlider(s, VolumeSlider.Tipe.BGM);
            else if (tebakan == 2)
                PastikanVolumeSlider(s, VolumeSlider.Tipe.SFX);
#if UNITY_EDITOR
            else
                Debug.LogWarning("[GameSettings] Slider '" + s.name + "' di Panel Settings belum punya VolumeSlider dan tipenya tidak bisa ditebak. " +
                                 "Tambahkan komponen VolumeSlider ke slider itu secara manual, atau isi kolom Slider BGM / Slider SFX.", s);
#endif
        }
    }

    void PastikanVolumeSlider(Slider s, VolumeSlider.Tipe tipe)
    {
        VolumeSlider vs = s.GetComponent<VolumeSlider>();
        bool baru = (vs == null);
        if (baru) vs = s.gameObject.AddComponent<VolumeSlider>();

        vs.AturTipe(tipe);

#if UNITY_EDITOR
        if (baru)
            Debug.Log("[GameSettings] VolumeSlider dipasang otomatis pada '" + s.name + "' sebagai " + tipe + " (scene '" + SceneManager.GetActiveScene().name + "').", s);
#endif
    }

    // 0 = tidak tahu, 1 = BGM, 2 = SFX
    int TebakTipe(Slider s)
    {
        // 1) dari nama objek slider, 2) dari nama + semua teks di induk langsungnya (biasanya baris berisi label)
        int hasil = TebakDariTeks(s.name);
        if (hasil != 0) return hasil;

        Transform induk = s.transform.parent;
        if (induk == null || (panelSettings != null && induk.gameObject == panelSettings))
            return 0;

        string gabungan = induk.name;
        foreach (TMP_Text t in induk.GetComponentsInChildren<TMP_Text>(true))
            gabungan += " " + t.text;

        return TebakDariTeks(gabungan);
    }

    // Hanya mengembalikan 1 / 2 kalau salah satu jenis saja yang cocok. Kalau keduanya cocok, dianggap ambigu.
    int TebakDariTeks(string teks)
    {
        string t = (teks ?? "").ToLowerInvariant();

        bool bgm = t.Contains("bgm") || t.Contains("music") || t.Contains("musik") || t.Contains("lagu");
        bool sfx = t.Contains("sfx") || t.Contains("sound") || t.Contains("effect") || t.Contains("efek") || t.Contains("suara");

        if (bgm && !sfx) return 1;
        if (sfx && !bgm) return 2;
        return 0;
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

    // 4 & 5. Dipertahankan kalau masih ada tombol/slider yang memanggilnya dari Inspector.
    // Keduanya hanya meneruskan ke AudioManager (tidak menyimpan volume sendiri lagi).
    public void AturVolumeBGM(float volume)
    {
        AudioManager.UbahVolumeBGM(volume);
    }

    public void AturVolumeSFX(float volume)
    {
        AudioManager.UbahVolumeSFX(volume);
    }
}
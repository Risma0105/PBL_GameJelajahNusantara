using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour
{
    public enum Tipe { BGM, SFX }

    [SerializeField] Tipe tipe = Tipe.BGM;

    Slider slider;
    bool terpasang;

    // Dipakai GameSettingsManager kalau komponen ini dipasang otomatis lewat kode
    public void AturTipe(Tipe tipeBaru)
    {
        tipe = tipeBaru;
        if (slider != null) Sinkron();
    }

    void Awake()
    {
        slider = GetComponent<Slider>();

        // Volume selalu 0-1 dan halus. Kalau 'Whole Numbers' tercentang di Inspector,
        // nilai 0.40 dibulatkan jadi 0 dan handle terlihat mentok di kiri.
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
    }

    void OnEnable()
    {
        if (slider == null) slider = GetComponent<Slider>();

        Pasang();
        AudioManager.SaatVolumeBerubah += Sinkron;
    }

    void Start()
    {
        // Jaga-jaga kalau AudioManager baru siap setelah OnEnable
        Sinkron();
    }

    void OnDisable()
    {
        AudioManager.SaatVolumeBerubah -= Sinkron;

        if (slider != null)
            slider.onValueChanged.RemoveListener(OnSliderBerubah);
        terpasang = false;
    }

    void Pasang()
    {
        if (terpasang) return;

        Sinkron();
        slider.onValueChanged.AddListener(OnSliderBerubah);
        terpasang = true;
    }

    // Samakan posisi slider dengan volume yang tersimpan, TANPA memicu event
    // (jadi membuka slider tidak menimpa volume yang sudah diatur)
    void Sinkron()
    {
        if (slider == null) return;

        float v = (tipe == Tipe.BGM)
            ? AudioManager.VolumeBGMSekarang
            : AudioManager.VolumeSFXSekarang;

        slider.SetValueWithoutNotify(v);

#if UNITY_EDITOR
        Debug.Log("[VolumeSlider] '" + name + "' (" + tipe + ") disinkronkan ke " + v.ToString("0.00") +
                  " | nilai slider sekarang: " + slider.value.ToString("0.00") +
                  " (min " + slider.minValue + ", max " + slider.maxValue + ")" +
                  " | AudioManager ada: " + (AudioManager.Instance != null));
#endif
    }

    void OnSliderBerubah(float v)
    {
        // Tetap tersimpan walau AudioManager belum ada di scene ini (mis. Main Menu)
        if (tipe == Tipe.BGM)
            AudioManager.UbahVolumeBGM(v);
        else
            AudioManager.UbahVolumeSFX(v);
    }
}
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour
{
    public enum Tipe { BGM, SFX }

    [SerializeField] Tipe tipe = Tipe.BGM;

    Slider slider;
    bool terpasang;

    void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
    }

    void OnEnable()
    {
        Pasang();
    }

    void Start()
    {
        // Jaga-jaga kalau AudioManager belum siap saat OnEnable
        Pasang();
    }

    void OnDisable()
    {
        if (slider != null)
            slider.onValueChanged.RemoveListener(OnSliderBerubah);
        terpasang = false;
    }

    void Pasang()
    {
        if (terpasang || AudioManager.Instance == null) return;

        float v = (tipe == Tipe.BGM)
            ? AudioManager.Instance.GetBGMVolume()
            : AudioManager.Instance.GetSFXVolume();

        // Atur posisi slider TANPA memicu event, jadi tidak menimpa volume
        slider.SetValueWithoutNotify(v);

        slider.onValueChanged.AddListener(OnSliderBerubah);
        terpasang = true;
    }

    void OnSliderBerubah(float v)
    {
        if (AudioManager.Instance == null) return;

        if (tipe == Tipe.BGM)
            AudioManager.Instance.SetBGMVolume(v);
        else
            AudioManager.Instance.SetSFXVolume(v);
    }
}
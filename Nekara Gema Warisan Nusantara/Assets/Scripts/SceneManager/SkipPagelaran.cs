using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SkipPagelaran : MonoBehaviour
{
    [Header("Scene tujuan setelah skip")]
    public string namaSceneTujuan = "07_Pertanyaan"; // ganti persis sesuai nama scene

    [Header("Waktu tunggu sebelum skip muncul")]
    public float delaySkip = 30f;

    [Header("Opsional: teks/ikon petunjuk 'Tekan SPASI untuk lewati'")]
    public GameObject hintSkip;

    private float timer = 0f;
    private bool skipTersedia = false;
    private bool sudahSkip = false;

    void Start()
    {
        // sembunyikan petunjuk di awal
        if (hintSkip != null) hintSkip.SetActive(false);
    }

    void Update()
    {
        if (sudahSkip) return;

        // hitung mundur sampai skip tersedia
        if (!skipTersedia)
        {
            timer += Time.unscaledDeltaTime;

            if (timer >= delaySkip)
            {
                skipTersedia = true;
                if (hintSkip != null) hintSkip.SetActive(true);
            }
            return;
        }

        if (SpasiDitekan())
        {
            Skip();
        }
    }

    bool SpasiDitekan()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }

    void Skip()
    {
        sudahSkip = true;
        Time.timeScale = 1f;

        PlayerPrefs.SetString("SceneTerakhir", namaSceneTujuan);
        PlayerPrefs.Save();

        Debug.Log("⏭️ Pagelaran di-skip, lanjut ke: " + namaSceneTujuan);
        SceneManager.LoadScene(namaSceneTujuan);
    }
}
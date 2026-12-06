using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class ExitButtonQuit : MonoBehaviour
{
    [Header("Popup konfirmasi")]
    public GameObject popupExit;

    [Header("Tombol Exit (disembunyikan di build WebGL)")]
    [Tooltip("Tarik objek tombol Exit di menu utama. Di browser, Application.Quit tidak berfungsi, jadi tombol ini disembunyikan.")]
    public GameObject tombolExit;

    [Header("Objek yang disembunyikan saat popup terbuka")]
    public GameObject[] objekDisembunyikan; // isi: Player, UI_Game 1

    [Header("Jeda sebelum keluar (biar SFX sempat bunyi)")]
    public float jeda = 0.3f;

    private bool sedangKeluar = false;

    void Start()
    {
        if (popupExit != null) popupExit.SetActive(false);

#if UNITY_WEBGL && !UNITY_EDITOR
        // Di browser tidak ada "keluar dari game", jadi tombol Exit disembunyikan
        if (tombolExit != null) tombolExit.SetActive(false);
#endif
    }

    void Update()
    {
        // Esc = sama dengan klik "Tidak" saat popup terbuka
        if (popupExit != null && popupExit.activeSelf && EscDitekan())
        {
            TutupPopup();
        }
    }

    bool EscDitekan()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    void AturObjekLain(bool aktif)
    {
        if (objekDisembunyikan == null) return;

        foreach (GameObject obj in objekDisembunyikan)
        {
            if (obj != null) obj.SetActive(aktif);
        }
    }

    // Dipanggil tombol Exit di menu utama
    public void BukaPopup()
    {
        if (popupExit != null) popupExit.SetActive(true);
        AturObjekLain(false);
    }

    // Dipanggil tombol "Tidak"
    public void TutupPopup()
    {
        if (popupExit != null) popupExit.SetActive(false);
        AturObjekLain(true);
    }

    // Dipanggil tombol "Ya"
    public void Keluar()
    {
        if (sedangKeluar) return;
        sedangKeluar = true;
        StartCoroutine(KeluarRoutine());
    }

    private IEnumerator KeluarRoutine()
    {
        yield return new WaitForSecondsRealtime(jeda);

        PlayerPrefs.Save();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
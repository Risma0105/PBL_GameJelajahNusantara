using UnityEngine;
using UnityEngine.UI;

// Taruh di GameObject mana saja di scene map yang mau punya banner nama.
// Gambar, posisi, dan ukuran banner diatur di object "Image Banner" (Inspector / Scene view).
// Script cuma ngatur kapan munculnya.
// Scene tanpa banner (mis. museum): ga perlu dipasang, atau kosongkan "Image Banner".
public class BannerNamaMap : MonoBehaviour
{
    [Header("Banner scene ini")]
    public Image imageBanner;

    [Header("UI lama (boleh dikosongkan)")]
    public Image layarHitam;

    private void Awake()
    {
        // Sembunyikan dulu, nanti dimunculkan MapFadeManager
        Matikan(imageBanner);
        Matikan(layarHitam);
    }

    private void Start()
    {
        if (imageBanner != null) MapFadeManager.TampilkanBanner(imageBanner);
    }

    // Tetap ada supaya PintuPindahScene lama (BannerNamaMap.Pindah) ga perlu diubah
    public static void Pindah(string namaScene)
    {
        MapFadeManager.Pindah(namaScene);
    }

    private void Matikan(Image img)
    {
        if (img != null && img.gameObject != gameObject)
            img.gameObject.SetActive(false);
    }
}
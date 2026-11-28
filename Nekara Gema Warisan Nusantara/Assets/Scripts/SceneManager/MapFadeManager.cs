using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Transisi PERSISTEN: dibuat otomatis saat game mulai, hidup lintas scene.
// Ga perlu dipasang di scene mana pun.
//
// Alur:
//   Pindah("X")  : fade ke hitam -> load scene -> (banner kalau scene tujuan punya) -> hitam fade out
//
// Pindah scene pakai:  MapFadeManager.Pindah("NamaScene");   (atau BannerNamaMap.Pindah, sama aja)
//
// Banner yang tampil = object banner milik scene itu sendiri (gambar, posisi, ukuran ikut Inspector).
public class MapFadeManager : MonoBehaviour
{
    // ---------- Pengaturan (ubah di sini) ----------
    public static float durasiFadeKeluar = 0.4f;          // scene lama -> hitam
    public static float durasiFadeMasuk = 0.5f;           // hitam -> scene baru (tanpa banner)
    public static float durasiFadeBanner = 0.5f;          // fade in/out banner
    public static float durasiBannerTampil = 1.2f;        // banner terlihat penuh di atas hitam
    public static float durasiBannerSetelahHitam = 0.8f;  // banner nempel setelah hitam hilang
    public static float skalaAwalBanner = 0.92f;          // banner "pop" dari skala ini ke 1
    public static bool bekukanWaktu = true;               // game berhenti selama layar hitam + banner

    // ---------- Singleton ----------
    private static MapFadeManager _inst;

    public static MapFadeManager Instance
    {
        get
        {
            if (_inst == null)
            {
                var go = new GameObject("MapFadeManager");
                _inst = go.AddComponent<MapFadeManager>();
            }
            return _inst;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        var _ = Instance; // buat sebelum scene pertama dimuat
    }

    // ---------- API ----------
    public static void Pindah(string namaScene)
    {
        Instance.StartCoroutine(Instance.RutinPindah(namaScene));
    }

    // Dipanggil BannerNamaMap di scene tujuan
    public static void TampilkanBanner(Image bannerScene)
    {
        Instance.TerimaBanner(bannerScene);
    }

    // ---------- State ----------
    private Image hitam;
    private bool sedangPindah;
    private bool adaBannerPending;
    private Image bannerPending;
    private float timeScaleAwal = 1f;
    private bool membekukan;

    private void Awake()
    {
        if (_inst != null && _inst != this)
        {
            Destroy(gameObject);
            return;
        }
        _inst = this;
        DontDestroyOnLoad(gameObject);
        BuatUI();
    }

    private void OnDestroy()
    {
        PulihkanWaktu();
        if (_inst == this) _inst = null;
    }

    private void BuatUI()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32766; // tepat di bawah canvas banner

        gameObject.AddComponent<GraphicRaycaster>();

        // Layar hitam (full screen)
        var goHitam = new GameObject("Hitam", typeof(RectTransform), typeof(Image));
        goHitam.transform.SetParent(transform, false);
        hitam = goHitam.GetComponent<Image>();
        hitam.color = new Color(0, 0, 0, 0);
        hitam.raycastTarget = false;
        var rh = hitam.rectTransform;
        rh.anchorMin = Vector2.zero;
        rh.anchorMax = Vector2.one;
        rh.offsetMin = Vector2.zero;
        rh.offsetMax = Vector2.zero;
    }

    // ---------- Alur ----------
    private void TerimaBanner(Image bannerScene)
    {
        if (sedangPindah)
        {
            // Datang lewat Pindah(): hitam sudah nutup, banner dijalankan oleh RutinPindah
            bannerPending = bannerScene;
            adaBannerPending = true;
        }
        else
        {
            // Scene dimuat tanpa Pindah() (mis. tekan Play langsung di scene map)
            StartCoroutine(RutinBanner(bannerScene));
        }
    }

    private IEnumerator RutinPindah(string namaScene)
    {
        if (sedangPindah) yield break;
        sedangPindah = true;
        adaBannerPending = false;
        bannerPending = null;

        hitam.raycastTarget = true; // blok klik selama transisi
        yield return Fade(hitam, hitam.color.a, 1f, durasiFadeKeluar);

        AsyncOperation op = SceneManager.LoadSceneAsync(namaScene);
        while (!op.isDone) yield return null;

        // Kasih 2 frame supaya Start() BannerNamaMap di scene baru sempat jalan
        yield return null;
        yield return null;

        if (adaBannerPending)
            yield return RutinBanner(bannerPending);
        else
            yield return Fade(hitam, 1f, 0f, durasiFadeMasuk);

        hitam.raycastTarget = false;
        sedangPindah = false;
    }

    private IEnumerator RutinBanner(Image banner)
    {
        SetAlpha(hitam, 1f);

        // Posisi, ukuran, dan gambar TIDAK diubah, cuma dimunculkan
        banner.gameObject.SetActive(true);
        SetAlpha(banner, 0f);
        if (banner.canvas != null)
            banner.canvas.rootCanvas.sortingOrder = 32767; // di atas layar hitam
        Vector3 skalaAsli = banner.rectTransform.localScale;
        Bekukan();

        yield return null; // 1 frame hitam penuh

        StartCoroutine(Skala(banner.rectTransform, skalaAsli, skalaAwalBanner, durasiFadeBanner * 1.5f));
        yield return Fade(banner, 0f, 1f, durasiFadeBanner);
        yield return new WaitForSecondsRealtime(durasiBannerTampil);

        // Hitam hilang, banner masih nempel
        yield return Fade(hitam, 1f, 0f, durasiFadeMasuk * 1.2f);
        hitam.raycastTarget = false;
        PulihkanWaktu();

        yield return new WaitForSecondsRealtime(durasiBannerSetelahHitam);
        yield return Fade(banner, 1f, 0f, durasiFadeBanner);
        if (banner != null) banner.gameObject.SetActive(false);
    }

    // ---------- Helper ----------
    private IEnumerator Fade(Image img, float dari, float ke, float durasi)
    {
        float t = 0f;
        float dur = Mathf.Max(0.01f, durasi);
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / dur);
            SetAlpha(img, Mathf.Lerp(dari, ke, k));
            yield return null;
        }
        SetAlpha(img, ke);
    }

    // Efek "pop": dari sedikit lebih kecil ke skala asli
    private IEnumerator Skala(RectTransform rt, Vector3 skalaAsli, float mulai, float durasi)
    {
        float t = 0f;
        float dur = Mathf.Max(0.01f, durasi);
        while (t < dur && rt != null)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
            rt.localScale = skalaAsli * Mathf.Lerp(mulai, 1f, k);
            yield return null;
        }
        if (rt != null) rt.localScale = skalaAsli;
    }

    private void Bekukan()
    {
        if (!bekukanWaktu || membekukan) return;
        timeScaleAwal = Time.timeScale;
        Time.timeScale = 0f;
        membekukan = true;
    }

    private void PulihkanWaktu()
    {
        if (!membekukan) return;
        membekukan = false;
        Time.timeScale = timeScaleAwal > 0f ? timeScaleAwal : 1f;
    }

    private static void SetAlpha(Image img, float a)
    {
        if (img == null) return;
        Color c = img.color;
        c.a = a;
        img.color = c;
    }
}
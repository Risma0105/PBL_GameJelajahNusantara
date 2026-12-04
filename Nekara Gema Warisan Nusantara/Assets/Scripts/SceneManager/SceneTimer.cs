using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneTimer : MonoBehaviour
{
    [SerializeField] float durationSeconds = 300f;      // 5 menit
    [SerializeField] string nextScene = "10_CreditScene";
    [SerializeField] float fadeDuration = 2f;           // lama layar memudar ke hitam

    float timer;
    bool loading;
    float volumeAsli = 1f;

    void Update()
    {
        if (loading) return;

        timer += Time.deltaTime;

        if (timer >= durationSeconds)
        {
            loading = true;
            StartCoroutine(FadeLaluPindah());
        }
    }

    IEnumerator FadeLaluPindah()
    {
        // Layar hitam penuh di atas semua UI
        GameObject canvasObj = new GameObject("FadeCanvas", typeof(Canvas));
        canvasObj.transform.SetParent(transform, false);
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;

        GameObject imgObj = new GameObject("Hitam", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform rt = imgObj.GetComponent<RectTransform>();
        rt.SetParent(canvasObj.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Image layar = imgObj.GetComponent<Image>();
        layar.color = new Color(0f, 0f, 0f, 0f);

        volumeAsli = AudioListener.volume;

        float waktu = 0f;
        while (waktu < fadeDuration)
        {
            waktu += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(waktu / Mathf.Max(0.01f, fadeDuration));
            layar.color = new Color(0f, 0f, 0f, a);
            AudioListener.volume = Mathf.Lerp(volumeAsli, 0f, a);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.5f);   // tahan hitam sebentar
        SceneManager.LoadScene(nextScene);
    }

    void OnDestroy()
    {
        // Kembalikan volume supaya scene credit tidak sunyi
        if (loading) AudioListener.volume = volumeAsli;
    }
}
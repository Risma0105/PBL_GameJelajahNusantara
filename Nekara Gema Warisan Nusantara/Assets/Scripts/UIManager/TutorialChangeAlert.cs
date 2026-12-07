using System.Collections;
using TMPro;
using UnityEngine;

public class TutorialChangeAlert : MonoBehaviour
{
    [SerializeField] private TMP_Text tutorialText;      // teks di kotak bawah minimap
    [SerializeField] private RectTransform box;          // kotak/panelnya
    [SerializeField] private GameObject newBadge;        // titik/ikon "!" kecil (opsional)
    [SerializeField] private AudioSource audioSource;    // opsional
    [SerializeField] private AudioClip alertClip;        // opsional
    [SerializeField] private float popScale = 1.15f;
    [SerializeField] private float popDuration = 0.25f;
    [SerializeField] private float badgeDuration = 3f;

    private string lastText;
    private Vector3 baseScale;
    private Coroutine popRoutine, badgeRoutine;

    private void Awake()
    {
        baseScale = box.localScale;
        lastText = tutorialText.text;
        if (newBadge != null) newBadge.SetActive(false);
    }

    private void Update()
    {
        if (tutorialText.text == lastText) return;
        lastText = tutorialText.text;

        // abaikan saat teks dikosongkan
        if (string.IsNullOrWhiteSpace(lastText)) return;

        Notify();
    }

    private void Notify()
    {
        if (popRoutine != null) StopCoroutine(popRoutine);
        popRoutine = StartCoroutine(Pop());

        if (newBadge != null)
        {
            if (badgeRoutine != null) StopCoroutine(badgeRoutine);
            badgeRoutine = StartCoroutine(ShowBadge());
        }

        if (audioSource != null && alertClip != null)
            audioSource.PlayOneShot(alertClip);
    }

    private IEnumerator Pop()
    {
        float half = popDuration * 0.5f, t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            box.localScale = Vector3.Lerp(baseScale, baseScale * popScale, t / half);
            yield return null;
        }
        t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            box.localScale = Vector3.Lerp(baseScale * popScale, baseScale, t / half);
            yield return null;
        }
        box.localScale = baseScale;
    }

    private IEnumerator ShowBadge()
    {
        newBadge.SetActive(true);
        yield return new WaitForSecondsRealtime(badgeDuration);
        newBadge.SetActive(false);
    }
}
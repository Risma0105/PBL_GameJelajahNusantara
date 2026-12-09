using System.Collections;
using UnityEngine;

/// Pemicu hint tutorial. Pasang di:
///  - GameObject kosong di scene  -> pemicu "SaatSceneMulai"
///  - GameObject + Collider2D (Is Trigger) di depan portal / dekat NPC / dekat bambu -> pemicu "PlayerMasukArea"
///  - Atau panggil Picu() dari script lain (UnityEvent, quest manager, dll.) -> pemicu "Manual"
public class TutorialStep : MonoBehaviour
{
    public enum Pemicu { SaatSceneMulai, PlayerMasukArea, Manual }

    public Pemicu pemicu = Pemicu.SaatSceneMulai;

    [Tooltip("Jeda sebelum hint muncul (detik). Pakai supaya tidak tabrakan dengan fade masuk scene / banner nama map.")]
    public float tunda = 1f;

    [Tooltip("Hint dikirim berurutan. Hint berikutnya baru muncul setelah yang sebelumnya selesai.")]
    public TutorialHint[] hints;

    bool sudahDipicu;

    void Start()
    {
        if (pemicu == Pemicu.SaatSceneMulai) Picu();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (pemicu == Pemicu.PlayerMasukArea && other.CompareTag("Player")) Picu();
    }

    public void Picu()
    {
        if (sudahDipicu) return;
        sudahDipicu = true;
        StartCoroutine(Kirim());
    }

    IEnumerator Kirim()
    {
        if (tunda > 0f) yield return new WaitForSecondsRealtime(tunda);

        TutorialHintManager manager = TutorialHintManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning($"[TutorialStep] '{name}': TutorialHintManager tidak ada di scene ini.");
            yield break;
        }

        foreach (TutorialHint h in hints) manager.Tampilkan(h);
    }
}
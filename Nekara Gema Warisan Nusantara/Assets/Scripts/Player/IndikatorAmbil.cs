using UnityEngine;

// Ditempel otomatis oleh NPCCrafting ke hasil crafting.
// Animasi idle (pop-in + goyang naik-turun + denyut) sebagai petunjuk "ini bisa diambil",
// tanpa hover.
public class IndikatorAmbil : MonoBehaviour
{
    public float tinggiGoyang = 0.12f;
    public float kecepatanGoyang = 3f;
    public float besarPulse = 0.06f;
    public float durasiMuncul = 0.4f;

    Vector3 posisiAwal, skalaAwal;
    float waktu;

    void Start()
    {
        posisiAwal = transform.position;
        skalaAwal = transform.localScale;
    }

    void Update()
    {
        waktu += Time.deltaTime;

        float p = Mathf.Clamp01(waktu / durasiMuncul);
        float pop = p < 1f ? EaseOutBack(p) : 1f;
        float pulse = 1f + Mathf.Sin(waktu * kecepatanGoyang * 1.5f) * besarPulse;

        transform.localScale = skalaAwal * pop * pulse;
        transform.position = posisiAwal + Vector3.up * (Mathf.Sin(waktu * kecepatanGoyang) * tinggiGoyang);
    }

    static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3) + c1 * Mathf.Pow(t - 1f, 2);
    }
}
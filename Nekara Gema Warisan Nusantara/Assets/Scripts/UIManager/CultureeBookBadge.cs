using UnityEngine;

// Pasang di tombol buku (objek yang SELALU aktif, jangan di panel buku-nya).
public class CultureBookBadge : MonoBehaviour
{
    [Tooltip("Tarik objek CultureBookManager (panel buku)")]
    public CultureBookManager buku;

    [Tooltip("Tarik objek titik merah (child dari tombol buku)")]
    public GameObject titikMerah;

    void OnEnable()
    {
        CultureBookManager.OnInfoBaruBerubah += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        CultureBookManager.OnInfoBaruBerubah -= Refresh;
    }

    public void Refresh()
    {
        if (titikMerah == null) return;
        titikMerah.SetActive(buku != null && buku.AdaInfoBaru());
    }
}
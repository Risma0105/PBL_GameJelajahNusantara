using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
public class MuseumDisplaySlot : MonoBehaviour
{
    [Tooltip("Harus sama dengan nama item di inventory. Contoh: angklung, gesogeso, sarone")]
    public string itemId;

    [Header("Tampilan")]
    public Color silhouetteColor = new Color(0.2f, 0.2f, 0.2f, 1f);
    public Color displayedColor = Color.white;

    [Header("Panel Badge milik alat ini")]
    public PopUpAnimasi panelBadge;

    SpriteRenderer sr;
    PlayerInventory inventory;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        inventory = FindFirstObjectByType<PlayerInventory>();
    }

    void Start()
    {
        Refresh();
    }

    public void Refresh()
    {
        sr.color = MuseumData.IsDisplayed(itemId) ? displayedColor : silhouetteColor;
    }

    void OnMouseDown()
    {
        if (MuseumData.IsDisplayed(itemId)) return;

        if (inventory == null)
            inventory = FindFirstObjectByType<PlayerInventory>();

        if (inventory == null)
        {
            Debug.LogWarning("PlayerInventory tidak ditemukan di scene museum.");
            return;
        }

        string namaAlat = NamaAlatUntukProgress();

        if (!inventory.PunyaItem(itemId))
        {
            TampilkanPesan("Kamu belum punya " + namaAlat + ".");
            return;
        }

        if (GameProgress.Instance != null && !GameProgress.Instance.BisaTaruhDisplay(namaAlat))
        {
            TampilkanPesan(namaAlat + " belum bisa dipajang sekarang.");
            return;
        }

        inventory.RemoveItem(itemId);
        MuseumData.SetDisplayed(itemId, true);
        Refresh();

        // Badge muncul setelah progress bar selesai naik
        if (GameProgress.Instance != null)
            GameProgress.Instance.BerhasilTaruhDisplay(namaAlat, MunculkanBadge);
        else
            MunculkanBadge();

        if (UIManager.Instance != null)
            UIManager.Instance.TampilkanDefault();

        Debug.Log($"🏛️ [MUSEUM]: {itemId} berhasil dipajang!");
    }

    void MunculkanBadge()
    {
        if (this == null) return; // scene keburu pindah

        if (panelBadge != null)
            panelBadge.Buka();
        else
            Debug.LogWarning("Panel Badge belum diisi di " + name);
    }

    void TampilkanPesan(string pesan)
    {
        if (UIManager.Instance != null)
            UIManager.Instance.TampilkanPesan(pesan);
    }

    string NamaAlatUntukProgress()
    {
        switch (itemId.Trim().ToLower())
        {
            case "angklung": return "Angklung";
            case "sarone":   return "Sarone";
            case "gesogeso": return "GesoGeso";
            case "suling":   return "Suling";
            default:         return itemId;
        }
    }
}
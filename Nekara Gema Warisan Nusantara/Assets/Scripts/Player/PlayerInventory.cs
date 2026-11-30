using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PlayerInventory : MonoBehaviour
{
    [Header("Daftar Item di Tas (Data)")]
    public List<string> daftarItem = new List<string>();

    [Header("Pengaturan UI Slot Inventory (4 Slot)")]
    public Image[] slotIcons;           // Tarik Slot_1 sampai Slot_4 dari Panel_Inventory
    public GameObject[] itemPrefabs;    // Tarik prefab item dari Kumpulan Bahan ke sini

    private static bool sudahDiresetDiAwal = false;

    void Awake()
    {
        // Sekali tiap game dinyalakan: hapus inventory saja, BUKAN semua data
        if (!sudahDiresetDiAwal)
        {
            PlayerPrefs.DeleteKey("SavedInventory");
            PlayerPrefs.Save();
            sudahDiresetDiAwal = true;
        }

        MuatInventaris();
    }

    void Start()
    {
        UpdateInventoryUI();
    }

    public void AddItem(string itemName)
    {
        if (PunyaItem(itemName))
        {
            Debug.Log($"⚠️ [INVENTORI]: {itemName} sudah ada di dalam tas!");
            return;
        }

        daftarItem.Add(itemName);
        SimpanInventaris();
        UpdateInventoryUI();
        Debug.Log($"🎒 [INVENTORI]: {itemName} masuk. Isi tas: {string.Join(", ", daftarItem)}");
    }

    public void RemoveItem(string itemName)
    {
        for (int i = 0; i < daftarItem.Count; i++)
        {
            if (daftarItem[i].Trim().ToLower() == itemName.Trim().ToLower())
            {
                daftarItem.RemoveAt(i);
                SimpanInventaris();
                UpdateInventoryUI();
                Debug.Log($"🎒 [INVENTORI]: {itemName} dikeluarkan dari tas.");
                return;
            }
        }
    }

    public void RefreshInventoryUI()
    {
        UpdateInventoryUI();
    }

    void UpdateInventoryUI()
    {
        if (slotIcons == null) return;

        if (daftarItem.Count > slotIcons.Length)
            Debug.LogWarning($"[INVENTORI]: Item ({daftarItem.Count}) lebih banyak dari slot ({slotIcons.Length}): {string.Join(", ", daftarItem)}");

        for (int i = 0; i < slotIcons.Length; i++)
        {
            if (slotIcons[i] == null)
            {
                Debug.LogWarning($"[INVENTORI]: Slot ke-{i + 1} belum diisi di Inspector ({name})");
                continue;
            }

            Sprite itemSprite = null;

            if (i < daftarItem.Count)
            {
                itemSprite = GetSpriteFromPrefab(daftarItem[i]);

                if (itemSprite == null)
                    Debug.LogWarning($"[INVENTORI]: Ikon '{daftarItem[i]}' tidak ketemu di itemPrefabs ({name})");
            }

            slotIcons[i].sprite = itemSprite;

            Color warna = slotIcons[i].color;
            warna.a = itemSprite != null ? 1f : 0f;
            slotIcons[i].color = warna;
        }
    }

    Sprite GetSpriteFromPrefab(string itemName)
    {
        if (itemPrefabs == null) return null;

        string dicari = itemName.Trim().ToLower();
        Sprite cadangan = null;

        foreach (GameObject prefab in itemPrefabs)
        {
            if (prefab == null) continue;

            var sr = prefab.GetComponentInChildren<SpriteRenderer>(true);
            if (sr == null) continue;

            string namaPrefab = prefab.name.Trim().ToLower();

            // Nama yang sama persis diutamakan
            if (namaPrefab == dicari) return sr.sprite;

            if (cadangan == null && namaPrefab.Contains(dicari)) cadangan = sr.sprite;
        }

        return cadangan;
    }

    public bool PunyaItem(string itemName)
    {
        foreach (string item in daftarItem)
        {
            if (item.Trim().ToLower() == itemName.Trim().ToLower())
                return true;
        }
        return false;
    }

    public void SimpanInventaris()
    {
        PlayerPrefs.SetString("SavedInventory", string.Join(",", daftarItem));
        PlayerPrefs.Save();
    }

    void MuatInventaris()
    {
        daftarItem.Clear();

        string gabungan = PlayerPrefs.GetString("SavedInventory", "");

        foreach (string item in gabungan.Split(','))
        {
            if (!string.IsNullOrEmpty(item) && !daftarItem.Contains(item))
                daftarItem.Add(item);
        }
    }
}
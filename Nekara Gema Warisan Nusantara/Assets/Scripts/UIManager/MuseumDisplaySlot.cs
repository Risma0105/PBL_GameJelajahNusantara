using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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

    [Header("Proximity Prompt (petunjuk klik kiri)")]
    [Tooltip("Tarik objek anak yang punya ProximityPrompt. Muncul hanya kalau giliran alat ini dan alatnya ada di inventory.")]
    public ProximityPrompt prompt;

    // ===== BARU (perubahan 1 dari 2): field pemicu intro boss =====
    [Header("Intro Boss")]
    [Tooltip("Centang HANYA di GesoGeso (alat terakhir).")]
    public bool pemicuIntroBoss = false;
    // ===== AKHIR BARU =====

    [Header("Debug")]
    [Tooltip("Cetak ke Console kenapa klik berhasil / ditolak.")]
    public bool debugKlik = true;

    SpriteRenderer sr;
    PlayerInventory inventory;
    Camera kamera;
    readonly List<RaycastResult> hasilUI = new List<RaycastResult>();

    float jadwalCekPrompt;
    bool promptTerkunci;
    bool sudahAturPrompt;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        inventory = FindFirstObjectByType<PlayerInventory>();
    }

    void Start()
    {
        Refresh();
        PerbaruiPrompt();
    }

    void Update()
    {
        CekKlik();

        if (prompt == null) return;
        if (Time.unscaledTime < jadwalCekPrompt) return;

        jadwalCekPrompt = Time.unscaledTime + 0.2f;
        PerbaruiPrompt();
        
    }

    public void Refresh()
    {
        sr.color = MuseumData.IsDisplayed(itemId) ? displayedColor : silhouetteColor;
    }

    // =====================================
    // KLIK (area klik = collider di objek ini, bukan harus pas di sprite)
    // =====================================

    
    void CekKlik()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        if (MuseumData.IsDisplayed(itemId)) return;

        // Klik di atas tombol UI (pause, settings, dll) tidak dihitung
        if (KursorDiAtasTombolUI()) return;

        if (!KursorDiAtasAreaKlik()) return;

        CobaPajang();
    }

    bool KursorDiAtasAreaKlik()
    {
        if (kamera == null) kamera = Camera.main;
        if (kamera == null) return false;

        Vector2 posisiDunia = kamera.ScreenToWorldPoint(Input.mousePosition);

        // OverlapPointAll: tidak terhalang collider lain yang menumpuk
        Collider2D[] kena = Physics2D.OverlapPointAll(posisiDunia);
        foreach (Collider2D c in kena)
        {
            if (c.gameObject == gameObject) return true;
        }
        return false;
    }

    bool KursorDiAtasTombolUI()
    {
        if (EventSystem.current == null) return false;

        PointerEventData data = new PointerEventData(EventSystem.current);
        data.position = Input.mousePosition;

        hasilUI.Clear();
        EventSystem.current.RaycastAll(data, hasilUI);

        foreach (RaycastResult h in hasilUI)
        {
            if (h.gameObject.GetComponentInParent<Selectable>() != null)
                return true;
        }
        return false;
    }

    // =====================================
    // PAJANG
    // =====================================

    void CobaPajang()
    {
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
            if (debugKlik) Debug.Log($"🏛️ [MUSEUM]: klik '{itemId}' ditolak: belum punya item di inventory.");
            TampilkanPesan("Kamu belum punya " + namaAlat + ".");
            return;
        }

        if (GameProgress.Instance != null && !GameProgress.Instance.BisaTaruhDisplay(namaAlat))
        {
            if (debugKlik) Debug.Log($"🏛️ [MUSEUM]: klik '{itemId}' ditolak: BisaTaruhDisplay = false (bukan giliran / animasi / gagal).");
            TampilkanPesan(namaAlat + " belum bisa dipajang sekarang.");
            return;
        }

        inventory.RemoveItem(itemId);
        MuseumData.SetDisplayed(itemId, true);
        Refresh();
        PerbaruiPrompt(); // prompt langsung hilang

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

        // ===== BARU (perubahan 2 dari 2): lanjut ke intro boss setelah badge ditutup =====
        if (pemicuIntroBoss)
        {
            BossIntroSequence intro = FindFirstObjectByType<BossIntroSequence>();
            if (intro != null) intro.Mulai(panelBadge);
            else Debug.LogWarning("BossIntroSequence tidak ada di scene museum.");
        }
        // ===== AKHIR BARU =====
    }

    // =====================================
    // PROXIMITY PROMPT
    // =====================================

    // Alat ini boleh dipajang SEKARANG? (dipakai untuk menampilkan prompt)
    bool BolehDipajangSekarang()
    {
        if (MuseumData.IsDisplayed(itemId)) return false;

        if (inventory == null)
            inventory = FindFirstObjectByType<PlayerInventory>();

        if (inventory == null || !inventory.PunyaItem(itemId)) return false;

        if (GameProgress.Instance != null &&
            !GameProgress.Instance.BisaTaruhDisplay(NamaAlatUntukProgress()))
            return false;

        return true;
    }

    void PerbaruiPrompt()
    {
        if (prompt == null) return;

        bool kunci = !BolehDipajangSekarang();
        if (sudahAturPrompt && kunci == promptTerkunci) return;

        sudahAturPrompt = true;
        promptTerkunci = kunci;
        prompt.SetTerkunci(kunci);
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
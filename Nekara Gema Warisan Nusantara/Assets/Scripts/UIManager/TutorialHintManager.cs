using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum SyaratSelesai
{
    Waktu,      // hilang sendiri setelah 'tampilMinimal' detik
    Bergerak,   // hilang setelah player benar-benar jalan
    TekanE,     // hilang setelah player menekan E
    KlikKiri,   // hilang setelah player klik kiri
    Manual      // hilang hanya kalau dipanggil Selesaikan(id) dari script lain
}

public enum IkonTombol
{
    Tidak,      // tanpa ikon (misal hint "masuk portal")
    Gerak,      // gambar WASD + panah
    TombolE,
    KlikKiri
}

[Serializable]
public class TutorialHint
{
    [Tooltip("ID unik. Dipakai untuk mencatat hint yang sudah pernah dilihat. Contoh: gerak, portal, npc, tebang, ambil_alat")]
    public string id = "gerak";
    public string judul = "Cara Bergerak";
    [TextArea(2, 4)]
    public string isi = "Tekan W A S D atau tombol panah untuk berjalan.";
    [Tooltip("Ikon tombol yang dinyalakan di panel saat hint ini tampil.")]
    public IkonTombol ikon = IkonTombol.Gerak;
    public SyaratSelesai syarat = SyaratSelesai.Bergerak;
    [Tooltip("Hint tampil minimal selama ini (detik) walau syarat sudah terpenuhi, supaya sempat dibaca.")]
    public float tampilMinimal = 1.5f;
    [Tooltip("Hint otomatis hilang setelah ini (detik). 0 = tunggu sampai syarat terpenuhi.")]
    public float tampilMaksimal = 0f;
    [Tooltip("Kalau dicentang, hint ini tidak muncul lagi setelah pernah dilihat.")]
    public bool sekaliSaja = true;
}

/// Taruh 1 di Canvas UI tiap scene. Menampilkan hint satu per satu (antrian) dengan fade in/out.
public class TutorialHintManager : MonoBehaviour
{
    public static TutorialHintManager Instance { get; private set; }

    [Header("Referensi UI")]
    [Tooltip("Root panel hint (kartu + background gelap transparan). Wajib punya CanvasGroup.")]
    public CanvasGroup panel;
    public TMP_Text teksJudul;
    public TMP_Text teksIsi;

    [Header("Ikon Tombol (child di dalam panel)")]
    [Tooltip("Image berisi sprite WASD + panah.")]
    public GameObject ikonGerak;
    [Tooltip("Objek ikon tombol E yang sudah ada.")]
    public GameObject ikonE;
    [Tooltip("Objek ikon mouse klik kiri yang sudah ada.")]
    public GameObject ikonKlikKiri;

    [Header("Animasi")]
    public float durasiFade = 0.35f;
    [Tooltip("Jeda gelap sebelum hint berikutnya muncul.")]
    public float jedaAntarHint = 0.5f;

    [Header("Syarat Bergerak")]
    [Tooltip("Jarak (unit dunia) yang harus ditempuh player supaya hint gerak dianggap selesai.")]
    public float jarakGerak = 1.5f;

    [Header("Debug / Beta Test")]
    [Tooltip("Centang supaya semua hint selalu muncul lagi walau sudah pernah dilihat.")]
    public bool abaikanRiwayat = false;

    const string KEY_RIWAYAT = "tutorial_dilihat";

    readonly Queue<TutorialHint> antrian = new Queue<TutorialHint>();
    readonly HashSet<string> dalamAntrian = new HashSet<string>();
    readonly HashSet<string> dibatalkan = new HashSet<string>();
    HashSet<string> dilihat;

    TutorialHint aktif;
    bool paksaSelesai;
    float waktuTekanGerak;
    Transform player;

    void Awake()
    {
        Instance = this;

        string simpanan = PlayerPrefs.GetString(KEY_RIWAYAT, "");
        dilihat = new HashSet<string>(simpanan.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));

        if (panel != null)
        {
            panel.alpha = 0f;
            panel.blocksRaycasts = false;   // hint tidak menghalangi klik ke dunia game
            panel.interactable = false;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        StartCoroutine(LoopAntrian());
    }

    // ===================== API publik =====================

    /// Masukkan hint ke antrian. Aman dipanggil berkali-kali: duplikat & yang sudah dilihat diabaikan.
    public void Tampilkan(TutorialHint hint)
    {
        if (hint == null || string.IsNullOrEmpty(hint.id)) return;
        if (hint.sekaliSaja && SudahDilihat(hint.id)) return;
        if (dalamAntrian.Contains(hint.id)) return;
        if (aktif != null && aktif.id == hint.id) return;

        dibatalkan.Remove(hint.id);
        antrian.Enqueue(hint);
        dalamAntrian.Add(hint.id);
    }

    /// Tutup hint dengan id ini (kalau sedang tampil) atau batalkan (kalau masih di antrian).
    /// Contoh: panggil Selesaikan("npc") saat dialog NPC benar-benar terbuka.
    public void Selesaikan(string id)
    {
        if (aktif != null && aktif.id == id) paksaSelesai = true;
        else if (dalamAntrian.Contains(id)) dibatalkan.Add(id);
    }

    public bool SudahDilihat(string id)
    {
        return !abaikanRiwayat && dilihat.Contains(id);
    }

    [ContextMenu("Reset riwayat tutorial")]
    public void ResetRiwayatInstance()
    {
        ResetRiwayat();
        dilihat.Clear();
    }

    public static void ResetRiwayat()
    {
        PlayerPrefs.DeleteKey(KEY_RIWAYAT);
        PlayerPrefs.Save();
    }

    // ===================== Internal =====================

    IEnumerator LoopAntrian()
    {
        while (true)
        {
            while (antrian.Count == 0) yield return null;

            TutorialHint hint = antrian.Dequeue();
            dalamAntrian.Remove(hint.id);

            if (dibatalkan.Remove(hint.id))
            {
                Tandai(hint);
                continue;
            }

            yield return Jalankan(hint);
            yield return new WaitForSecondsRealtime(jedaAntarHint);
        }
    }

    IEnumerator Jalankan(TutorialHint hint)
    {
        aktif = hint;
        paksaSelesai = false;
        waktuTekanGerak = 0f;

        if (teksJudul != null) teksJudul.text = hint.judul;
        if (teksIsi != null) teksIsi.text = hint.isi;
        SetIkon(ikonGerak, hint.ikon == IkonTombol.Gerak);
        SetIkon(ikonE, hint.ikon == IkonTombol.TombolE);
        SetIkon(ikonKlikKiri, hint.ikon == IkonTombol.KlikKiri);

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        Vector3 posisiAwal = player != null ? player.position : Vector3.zero;

        yield return Fade(0f, 1f);

        float t = 0f;
        bool syaratTerpenuhi = false;
        while (true)
        {
            t += Time.unscaledDeltaTime;
            if (!syaratTerpenuhi) syaratTerpenuhi = CekSyarat(hint, posisiAwal, t);

            if (syaratTerpenuhi && t >= hint.tampilMinimal) break;
            if (hint.tampilMaksimal > 0f && t >= hint.tampilMaksimal) break;
            yield return null;
        }

        yield return Fade(1f, 0f);
        Tandai(hint);
        aktif = null;
    }

    bool CekSyarat(TutorialHint hint, Vector3 posisiAwal, float t)
    {
        if (paksaSelesai) return true;

        switch (hint.syarat)
        {
            case SyaratSelesai.Waktu:
                return true; // ditahan oleh tampilMinimal
            case SyaratSelesai.Bergerak:
                // Utama: tombol gerak ditekan total >= 0.4 detik (tidak bergantung tag Player)
                if (TombolGerakDitekan()) waktuTekanGerak += Time.unscaledDeltaTime;
                if (waktuTekanGerak >= 0.4f) return true;
                // Cadangan: posisi player benar-benar berpindah
                return player != null &&
                       (player.position - posisiAwal).sqrMagnitude >= jarakGerak * jarakGerak;
            case SyaratSelesai.TekanE:
                return TekanE();
            case SyaratSelesai.KlikKiri:
                return KlikKiri();
            default:
                return false; // Manual
        }
    }

    void Tandai(TutorialHint hint)
    {
        if (!hint.sekaliSaja) return;
        if (dilihat.Add(hint.id))
        {
            PlayerPrefs.SetString(KEY_RIWAYAT, string.Join(",", dilihat));
            PlayerPrefs.Save(); // penting untuk build WebGL
        }
    }

    static void SetIkon(GameObject obj, bool aktif)
    {
        if (obj != null) obj.SetActive(aktif);
    }

    IEnumerator Fade(float dari, float ke)
    {
        if (panel == null) yield break;
        float t = 0f;
        while (t < durasiFade)
        {
            t += Time.unscaledDeltaTime;
            panel.alpha = Mathf.Lerp(dari, ke, t / durasiFade);
            yield return null;
        }
        panel.alpha = ke;
    }

    static bool TekanE()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    static bool TombolGerakDitekan()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard k = Keyboard.current;
        if (k == null) return false;
        return k.wKey.isPressed || k.aKey.isPressed || k.sKey.isPressed || k.dKey.isPressed ||
               k.upArrowKey.isPressed || k.downArrowKey.isPressed ||
               k.leftArrowKey.isPressed || k.rightArrowKey.isPressed;
#else
        return Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) ||
               Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) ||
               Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) ||
               Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow);
#endif
    }

    static bool KlikKiri()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }
}
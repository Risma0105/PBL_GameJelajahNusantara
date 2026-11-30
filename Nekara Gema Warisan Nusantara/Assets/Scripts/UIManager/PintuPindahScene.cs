using UnityEngine;

public class PintuPindahScene : MonoBehaviour
{
    [Header("Tujuan Ruangan")]
    public string namaSceneTujuan;

    [Header("Pengaturan SFX Transisi")]
    public string namaSFXPintu;

    [Header("Kunci Progress (Opsional)")]
    [Tooltip("Centang hanya untuk 3 pintu alat musik")]
    public bool pakaiProgress = false;

    [Tooltip("0 = Angklung, 1 = Sarone, 2 = GesoGeso, 3 = Pertanyaan")]
    public int urutanPintu = 0;

    public Color warnaTerkunci = new Color(0.4f, 0.4f, 0.4f, 1f);
    public string namaSFXTerkunci;

    private bool sudahTerpicu;
    private SpriteRenderer[] semuaSprite;
    private Color[] warnaAsli;
    private int statusTerakhir = -1; // -1 = belum pernah diset, 0 = terbuka, 1 = terkunci

    private void Awake()
    {
        semuaSprite = GetComponentsInChildren<SpriteRenderer>(true);
        warnaAsli = new Color[semuaSprite.Length];
        for (int i = 0; i < semuaSprite.Length; i++)
            warnaAsli[i] = semuaSprite[i].color;
    }

    private void OnEnable()
    {
        sudahTerpicu = false;
        statusTerakhir = -1;
        PerbaruiTampilan();
    }

    private void Update()
    {
        // Murah: cuma ngecek, warna baru diubah kalau statusnya berubah
        if (pakaiProgress)
            PerbaruiTampilan();
    }

    private bool TerkunciSekarang()
    {
        if (!pakaiProgress) return false;

        // Kalau GameProgress belum ada, anggap progress = 0
        int selesai = GameProgress.Instance != null ? GameProgress.Instance.CheckpointSelesai : 0;

        // Level yang sudah kelar dan level aktif terbuka, sisanya terkunci
        return urutanPintu > selesai;
    }

    private void PerbaruiTampilan()
    {
        int status = TerkunciSekarang() ? 1 : 0;
        if (status == statusTerakhir) return;
        statusTerakhir = status;

        for (int i = 0; i < semuaSprite.Length; i++)
            semuaSprite[i].color = status == 1 ? warnaTerkunci : warnaAsli[i];
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Log untuk melacak bug, hapus kalau sudah beres
        Debug.Log($"[{name}] disentuh {other.name}, sudahTerpicu={sudahTerpicu}, tujuan={namaSceneTujuan}");

        if (sudahTerpicu) return;
        if (!other.CompareTag("Player")) return;

        if (TerkunciSekarang())
        {
            if (AudioManager.Instance != null && !string.IsNullOrEmpty(namaSFXTerkunci))
                AudioManager.Instance.PlaySFX(namaSFXTerkunci);

            Debug.Log("Pintu terkunci, selesaikan alat musik sebelumnya dulu!");
            return;
        }

        if (string.IsNullOrEmpty(namaSceneTujuan))
        {
            Debug.LogWarning("Nama scene tujuan belum diisi di Inspector!");
            return;
        }

        sudahTerpicu = true;

        if (AudioManager.Instance != null && !string.IsNullOrEmpty(namaSFXPintu))
            AudioManager.Instance.PlaySFX(namaSFXPintu);

        BannerNamaMap.Pindah(namaSceneTujuan);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        // Pemain menjauh, portal boleh dipakai lagi
        if (other.CompareTag("Player"))
            sudahTerpicu = false;
    }
}
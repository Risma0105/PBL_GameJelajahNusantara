using UnityEngine;

[RequireComponent(typeof(ProximityPrompt))]
public class BahanUtama : MonoBehaviour
{
    [Header("Pengaturan Pengambilan")]
    [Tooltip("Berapa kali pemain harus berinteraksi sampai bahan didapat.")]
    public int jumlahTebasanDibutuhkan = 3;
    private int tebasanSaatIni = 0;
    private bool sudahDitebang = false;

    [Header("Teks Aksi (beda per objek)")]
    [Tooltip("Teks di atas kepala pemain, jadi \"<namaAksi> (2/3)\". Pohon: Tebang. Sapi: Ambil kulit.")]
    public string namaAksi = "Tebang";
    [Tooltip("Teks progres di bawah layar, jadi \"<teksProgres> 2/3...\". Pohon: Menebang. Sapi: Mengambil kulit.")]
    public string teksProgres = "Mengambil";
    [Tooltip("Teks di bawah layar saat selesai. Sapi: Kulit berhasil diambil!")]
    public string pesanSelesai = "Berhasil diambil!";

    [Header("Prefab Hasil Panen (Item Bahan Pengganti)")]
    public GameObject prefabItemBahan;

    private ProximityPrompt prompt;

    void Awake()
    {
        prompt = GetComponent<ProximityPrompt>();
    }

    void OnEnable()  { prompt.onTriggered.AddListener(TebasPohon); }
    void OnDisable() { prompt.onTriggered.RemoveListener(TebasPohon); }

    void TebasPohon()
    {
        if (sudahDitebang) return;

        tebasanSaatIni++;
        Debug.Log(namaAksi + " " + gameObject.name + "... Progress: " + tebasanSaatIni + "/" + jumlahTebasanDibutuhkan);

        prompt.SetActionText(namaAksi + " (" + tebasanSaatIni + "/" + jumlahTebasanDibutuhkan + ")");

        // UI progres naik dari bawah layar, turun sendiri kalau pemain berhenti
        ProgresAmbilUI.Instance.Tampilkan(tebasanSaatIni, jumlahTebasanDibutuhkan, teksProgres);

        if (tebasanSaatIni >= jumlahTebasanDibutuhkan)
            SelesaikanPenebangan();
    }

    void SelesaikanPenebangan()
    {
        sudahDitebang = true;

        // Tulisan berubah jadi pesan selesai lalu panel turun
        ProgresAmbilUI.Instance.Selesai(pesanSelesai);

        if (prefabItemBahan != null)
        {
            Vector3 posisiSpawn = prefabItemBahan.transform.position;
            GameObject itemBaru = Instantiate(prefabItemBahan, posisiSpawn, Quaternion.identity);

            GameObject kumpulanBahanObj = GameObject.Find("KumpulanBahan");
            if (kumpulanBahanObj != null)
                itemBaru.transform.SetParent(kumpulanBahanObj.transform);
        }
        else
        {
            Debug.LogError("PERINGATAN: Prefab Item Bahan belum dimasukkan di Inspector pada objek " + gameObject.name);
        }

        Destroy(gameObject); // prompt ikut hilang karena Canvas-nya anak objek ini
    }
}
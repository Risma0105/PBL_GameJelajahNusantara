using UnityEngine;

[RequireComponent(typeof(ProximityPrompt))]
public class BahanUtama : MonoBehaviour
{
    [Header("Pengaturan Tebang Pohon")]
    public int jumlahTebasanDibutuhkan = 3;
    private int tebasanSaatIni = 0;
    private bool sudahDitebang = false;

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
        Debug.Log("Memotong pohon... Progress: " + tebasanSaatIni + "/" + jumlahTebasanDibutuhkan);

        prompt.SetActionText("Tebang (" + tebasanSaatIni + "/" + jumlahTebasanDibutuhkan + ")");

        // UI progres "Mengambil 1/3" naik dari bawah layar, turun sendiri kalau pemain berhenti
        ProgresAmbilUI.Instance.Tampilkan(tebasanSaatIni, jumlahTebasanDibutuhkan);

        if (tebasanSaatIni >= jumlahTebasanDibutuhkan)
            SelesaikanPenebangan();
    }

    void SelesaikanPenebangan()
    {
        sudahDitebang = true;

        // Tulisan berubah jadi "Berhasil diambil!" lalu panel turun
        ProgresAmbilUI.Instance.Selesai();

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
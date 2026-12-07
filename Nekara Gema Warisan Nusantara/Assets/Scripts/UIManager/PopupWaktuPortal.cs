using System.Collections;
using UnityEngine;
using TMPro;

// Pasang di objek kosong "PopupWaktuPortal" di scene map (portal map).
//
// Saat map dimuat, kalau pemain BELUM pernah lihat info ini:
//  1. Gerak pemain (dan timer, kalau ditarik) dimatikan sementara
//  2. Tunggu banner nama map selesai (kalau 'Banner Map' diisi)
//  3. Pop-up info waktu muncul
//  4. Pemain menutup pop-up -> semuanya dinyalakan lagi
//  5. Ditandai sudah tampil (PlayerPrefs), jadi tidak muncul lagi di map berikutnya
//
// SETUP:
//  1. Panel pop-up (mis. Panel_InfoWaktu) NONAKTIF di scene. Objek PopupWaktuPortal tetap AKTIF.
//  2. Tarik panel itu ke 'Panel Popup'. Tarik teks judul & isi ke 'Teks Judul' & 'Teks Isi'.
//  3. Tarik script gerak pemain ke 'Matikan Saat Popup' (script timer juga, kalau sudah ada).
//  4. Tarik 'Image Banner' (dari BannerNamaMap) ke 'Banner Map'. Boleh dikosongkan.
//  5. Tombol tutup: OnClick > Panel_InfoWaktu > GameObject.SetActive (kotak kosong = false).
public class PopupWaktuPortal : MonoBehaviour
{
    [Header("Pop-up")]
    [Tooltip("Panel pop-up. Dibiarkan nonaktif di scene.")]
    public GameObject panelPopup;
    public TMP_Text teksJudul;
    public TMP_Text teksIsi;

    [Header("Isi")]
    public string judul = "Waktu Terbatas";
    [Tooltip("Jumlah hari yang dimasukkan ke {0} di teks isi.")]
    public int jumlahHari = 3;
    [TextArea(2, 4)]
    public string isi = "Kamu punya {0} hari untuk mengumpulkan bahan. Setelah itu portal menutup dan kamu kembali ke museum.";

    [Header("Pengaturan")]
    [Tooltip("Centang = pop-up hanya tampil satu kali seumur game (disimpan di PlayerPrefs).")]
    public bool tampilkanSekaliSaja = true;
    public string kunciPlayerPrefs = "PopupWaktuPortalSudahTampil";
    [Tooltip("Jeda singkat setelah banner hilang sebelum pop-up muncul.")]
    public float jedaAwal = 0.8f;

    [Header("Tunggu banner")]
    [Tooltip("Drag 'Image Banner' dari BannerNamaMap. Pop-up menunggu sampai banner hilang. Boleh kosong.")]
    public GameObject bannerMap;
    [Tooltip("Batas maksimal menunggu banner (detik), supaya tidak macet.")]
    public float batasTungguBanner = 6f;

    [Header("Dibekukan selama pop-up terbuka")]
    [Tooltip("Script gerak pemain (dan script timer kalau sudah ada). Dimatikan saat pop-up, dinyalakan lagi setelah ditutup.")]
    public Behaviour[] matikanSaatPopup;

    IEnumerator Start()
    {
        if (panelPopup == null)
        {
            Debug.LogWarning("[PopupWaktuPortal] 'Panel Popup' kosong, pop-up dilewati.");
            yield break;
        }

        if (tampilkanSekaliSaja && PlayerPrefs.GetInt(kunciPlayerPrefs, 0) == 1)
        {
            panelPopup.SetActive(false);
            yield break;
        }

        // Bekukan dulu supaya pemain tidak jalan selama menunggu
        AturAktif(false);

        // Beri waktu BannerNamaMap menampilkan banner, lalu tunggu sampai hilang
        yield return null;
        yield return null;

        if (bannerMap != null)
        {
            float t = 0f;
            while (bannerMap.activeInHierarchy && t < batasTungguBanner)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        yield return new WaitForSecondsRealtime(jedaAwal);

        if (teksJudul != null) teksJudul.text = judul;
        if (teksIsi != null) teksIsi.text = isi.Replace("{0}", jumlahHari.ToString());

        panelPopup.SetActive(true);
        yield return null;

        if (!panelPopup.activeInHierarchy)
        {
            Debug.LogWarning("[PopupWaktuPortal] Panel tidak aktif di hierarchy (induknya nonaktif?), pop-up dilewati.");
            AturAktif(true); // kembalikan gerak pemain, jangan tandai sudah tampil
            yield break;
        }

        // Tunggu sampai pemain menutup pop-up
        while (panelPopup != null && panelPopup.activeInHierarchy)
            yield return null;

        if (tampilkanSekaliSaja)
        {
            PlayerPrefs.SetInt(kunciPlayerPrefs, 1);
            PlayerPrefs.Save();
        }

        AturAktif(true);
    }

    void AturAktif(bool aktif)
    {
        if (matikanSaatPopup == null) return;

        foreach (Behaviour b in matikanSaatPopup)
            if (b != null) b.enabled = aktif;
    }

    // Untuk tes: klik titik tiga di komponen > "Reset Penanda Pop-up", lalu Play ulang
    [ContextMenu("Reset Penanda Pop-up")]
    void ResetPenanda()
    {
        PlayerPrefs.DeleteKey(kunciPlayerPrefs);
        Debug.Log("[PopupWaktuPortal] Penanda dihapus, pop-up akan tampil lagi di Play berikutnya.");
    }
}
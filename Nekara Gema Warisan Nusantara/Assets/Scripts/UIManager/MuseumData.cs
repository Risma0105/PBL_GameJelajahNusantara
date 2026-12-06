using UnityEngine;

// Static class: tidak perlu ditempel ke GameObject.
// Menyimpan status alat musik sudah dipajang atau belum, agar tetap ada
// walau scene dipindah atau game ditutup.
public static class MuseumData
{
    const string Prefix = "museum_";

    // Harus sama dengan "Item Id" di MuseumDisplaySlot (huruf kecil semua)
    static readonly string[] semuaId = { "angklung", "sarone", "gesogeso" };

    public static bool IsDisplayed(string id)
    {
        return PlayerPrefs.GetInt(Prefix + id.Trim().ToLower(), 0) == 1;
    }

    public static void SetDisplayed(string id, bool value)
    {
        PlayerPrefs.SetInt(Prefix + id.Trim().ToLower(), value ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Dipanggil CreditsScroller setelah game tamat: kosongkan semua display museum
    public static void ResetSemua()
    {
        foreach (string id in semuaId)
            PlayerPrefs.DeleteKey(Prefix + id);

        PlayerPrefs.Save();
    }
}
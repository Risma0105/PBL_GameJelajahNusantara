using System.Collections.Generic;
using UnityEngine;

/// Penanda tujuan untuk panah petunjuk. Pasang di objek tujuan (portal, NPC, etalase, pintu).
/// Kunci yang dipakai UIManager:
///   Portal_Angklung, Portal_Sarone, Portal_GesoGeso   -> portal di museum
///   Etalase_Angklung, Etalase_Sarone, Etalase_GesoGeso -> etalase di museum
///   Warga      -> Warga Lokal di map daerah
///   Pengrajin  -> pengrajin di map daerah
///   KeMuseum   -> portal/gapura pulang ke museum di map daerah
///   (bebas)    -> kunci cadangan per scene, misalnya "Keluar" untuk pintu museum dalam
public class TargetPetunjuk : MonoBehaviour
{
    [Tooltip("Harus sama persis dengan kunci di atas (huruf besar/kecil tidak masalah).")]
    public string kunci = "Pengrajin";

    [Tooltip("Geser titik yang ditunjuk, misal sedikit di atas kepala NPC.")]
    public Vector3 offset = new Vector3(0f, 0.5f, 0f);

    static readonly List<TargetPetunjuk> semua = new List<TargetPetunjuk>();

    public Vector3 Posisi => transform.position + offset;

    void OnEnable() { semua.Add(this); }
    void OnDisable() { semua.Remove(this); }

    /// Target aktif dengan kunci ini yang paling dekat dari posisi 'dari'.
    public static TargetPetunjuk Cari(string kunci, Vector3 dari)
    {
        if (string.IsNullOrEmpty(kunci)) return null;

        TargetPetunjuk terbaik = null;
        float jarakTerbaik = float.MaxValue;
        foreach (TargetPetunjuk t in semua)
        {
            if (!string.Equals(t.kunci, kunci, System.StringComparison.OrdinalIgnoreCase)) continue;
            float d = (t.Posisi - dari).sqrMagnitude;
            if (d < jarakTerbaik) { jarakTerbaik = d; terbaik = t; }
        }
        return terbaik;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(Posisi, 0.3f);
    }
}
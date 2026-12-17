using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BadgeManager : MonoBehaviour
{
    [System.Serializable]
    public class BadgeData
    {
        public string namaAlat;     // Contoh: "Angklung", "Sarone", "GesoGeso"
        public GameObject badgeObjek; // Objek GameObject badge-nya (untuk digeser kanan-kiri)
        public Image iconImage;     // Komponen Image icon badge

        // Diisi otomatis oleh script (tidak perlu diisi di Inspector)
        [System.NonSerialized] public Sprite spriteAsli;
        [System.NonSerialized] public Sprite spriteGrayscale;
    }

    [Header("Daftar Badge")]
    public List<BadgeData> listBadge = new List<BadgeData>();

    [Header("Tampilan Terkunci (Grayscale)")]
    [Tooltip("1 = abu-abu penuh, 0 = warna asli")]
    [Range(0f, 1f)] public float tingkatGrayscale = 1f;

    private int currentIndex = 0;

    // Isi harus sama persis dengan "Nama Alat" di List Badge (Inspector)
    static readonly string[] semuaNamaAlat = { "Angklung", "Sarone", "GesoGeso" };

    void Start()
    {
        PerbaruiStatusBadge();
        TampilkanBadgeIndex(currentIndex);
    }

    void OnEnable()
    {
        PerbaruiStatusBadge();
        TampilkanBadgeIndex(currentIndex);
    }

    void OnDestroy()
    {
        foreach (var badge in listBadge)
        {
            if (badge.spriteGrayscale != null)
            {
                Destroy(badge.spriteGrayscale.texture);
                Destroy(badge.spriteGrayscale);
            }
        }
    }

    // Cek status terkunci / terbuka via PlayerPrefs
    public void PerbaruiStatusBadge()
    {
        foreach (var badge in listBadge)
        {
            if (badge.iconImage == null) continue;

            // Simpan sprite asli sekali saja
            if (badge.spriteAsli == null) badge.spriteAsli = badge.iconImage.sprite;
            if (badge.spriteAsli == null) continue;

            bool sudahDidapat = PlayerPrefs.GetInt("Badge_" + badge.namaAlat, 0) == 1;

            if (sudahDidapat)
            {
                badge.iconImage.sprite = badge.spriteAsli;
            }
            else
            {
                if (badge.spriteGrayscale == null)
                    badge.spriteGrayscale = BuatSpriteGrayscale(badge.spriteAsli, tingkatGrayscale);

                badge.iconImage.sprite = badge.spriteGrayscale != null ? badge.spriteGrayscale : badge.spriteAsli;
            }
        }
    }

    // Salin sprite lalu ubah pikselnya jadi abu-abu (alpha/transparansi tetap)
    Sprite BuatSpriteGrayscale(Sprite asli, float tingkat)
    {
        Texture2D sumber = asli.texture;
        Rect r = asli.textureRect;
        int w = Mathf.RoundToInt(r.width);
        int h = Mathf.RoundToInt(r.height);

        // Baca lewat RenderTexture supaya "Read/Write Enabled" di import setting tidak perlu dicentang
        RenderTexture rt = RenderTexture.GetTemporary(sumber.width, sumber.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(sumber, rt);

        RenderTexture sebelumnya = RenderTexture.active;
        RenderTexture.active = rt;

        Texture2D hasil = new Texture2D(w, h, TextureFormat.RGBA32, false);
        hasil.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);

        RenderTexture.active = sebelumnya;
        RenderTexture.ReleaseTemporary(rt);

        Color32[] piksel = hasil.GetPixels32();
        for (int i = 0; i < piksel.Length; i++)
        {
            Color32 c = piksel[i];
            float gray = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            piksel[i] = new Color32(
                (byte)Mathf.Lerp(c.r, gray, tingkat),
                (byte)Mathf.Lerp(c.g, gray, tingkat),
                (byte)Mathf.Lerp(c.b, gray, tingkat),
                c.a);
        }
        hasil.SetPixels32(piksel);
        hasil.Apply();
        hasil.filterMode = sumber.filterMode;

        Vector2 pivot = new Vector2(asli.pivot.x / w, asli.pivot.y / h);
        return Sprite.Create(hasil, new Rect(0, 0, w, h), pivot, asli.pixelsPerUnit, 0, SpriteMeshType.FullRect, asli.border);
    }

    // Fungsi untuk Tombol Kanan (>)
    public void NextBadge()
    {
        currentIndex++;
        if (currentIndex >= listBadge.Count)
        {
            currentIndex = 0; // Balik ke awal kalau sudah mentok kanan
        }
        TampilkanBadgeIndex(currentIndex);
    }

    // Fungsi untuk Tombol Kiri (<)
    public void PrevBadge()
    {
        currentIndex--;
        if (currentIndex < 0)
        {
            currentIndex = listBadge.Count - 1; // Ke ujung akhir kalau dari awal
        }
        TampilkanBadgeIndex(currentIndex);
    }

    // Menampilkan hanya 1 badge sesuai index yang aktif, yang lain disembunyikan
    void TampilkanBadgeIndex(int index)
    {
        for (int i = 0; i < listBadge.Count; i++)
        {
            if (listBadge[i].badgeObjek != null)
            {
                listBadge[i].badgeObjek.SetActive(i == index);
            }
        }
    }

    public void BukaBadge(string namaAlat)
    {
        PlayerPrefs.SetInt("Badge_" + namaAlat, 1);
        PlayerPrefs.Save();
        PerbaruiStatusBadge();
    }

    // Dipanggil CreditsScroller setelah game tamat (tidak perlu ada BadgeManager di scene kredit)
    public static void ResetSemuaBadge()
    {
        foreach (string alat in semuaNamaAlat)
            PlayerPrefs.DeleteKey("Badge_" + alat);

        PlayerPrefs.Save();
    }

    [ContextMenu("Reset Semua Badge")]
    public void ResetBadge()
    {
        foreach (var badge in listBadge)
        {
            PlayerPrefs.DeleteKey("Badge_" + badge.namaAlat);
        }
        PlayerPrefs.Save();
        PerbaruiStatusBadge();
    }
}

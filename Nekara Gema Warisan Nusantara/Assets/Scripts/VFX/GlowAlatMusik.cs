using UnityEngine;

// Tempel di objek alat musik yang punya SpriteRenderer (misal Hasil_Angklung).
// Membuat cahaya berdenyut + kelap-kelip, semuanya lewat kode (tanpa aset).
public class GlowAlatMusik : MonoBehaviour
{
    [Header("Cahaya")]
    public Color warnaGlow = new Color(1f, 0.82f, 0.35f);
    [Range(0f, 1f)] public float terang = 0.5f;
    public float ukuran = 1.8f;             // kali ukuran alat musik
    public float kecepatanDenyut = 2.5f;

    [Header("Kelap-kelip")]
    public int jumlahBintang = 5;
    public float ukuranBintang = 0.2f;      // kali ukuran alat musik

    [Header("Urutan Gambar")]
    [Tooltip("1 = glow di depan alat musik, -1 = di belakangnya")]
    public int selisihOrder = 1;

    private SpriteRenderer alat;
    private SpriteRenderer glow;
    private SpriteRenderer[] bintang;
    private float[] waktuBintang;
    private float besar;                    // ukuran alat musik dalam satuan dunia

    private static Sprite spriteGlow;
    private static Sprite spriteBintang;

    void Start()
    {
        alat = GetComponentInChildren<SpriteRenderer>();
        if (alat == null)
        {
            Debug.LogWarning("GlowAlatMusik: objek ini tidak punya SpriteRenderer.", this);
            enabled = false;
            return;
        }

        if (spriteGlow == null) spriteGlow = BuatGlow();
        if (spriteBintang == null) spriteBintang = BuatBintang();

        besar = Mathf.Max(alat.bounds.size.x, alat.bounds.size.y);

        glow = BuatAnak("Glow", spriteGlow, selisihOrder);
        glow.transform.position = alat.bounds.center;

        bintang = new SpriteRenderer[jumlahBintang];
        waktuBintang = new float[jumlahBintang];
        for (int i = 0; i < jumlahBintang; i++)
        {
            bintang[i] = BuatAnak("Bintang", spriteBintang, Mathf.Max(selisihOrder, 0) + 1);
            waktuBintang[i] = (float)i / jumlahBintang;     // tidak muncul serempak
            PindahBintang(i);
        }
    }

    void Update()
    {
        // Denyut: terang & ukuran naik turun pelan
        float denyut = (Mathf.Sin(Time.time * kecepatanDenyut) + 1f) * 0.5f;
        Color c = warnaGlow;
        c.a = terang * Mathf.Lerp(0.55f, 1f, denyut);
        glow.color = c;
        AturUkuran(glow.transform, besar * ukuran * Mathf.Lerp(0.9f, 1.1f, denyut));

        // Bintang: membesar, mengecil, lalu pindah tempat
        for (int i = 0; i < bintang.Length; i++)
        {
            waktuBintang[i] += Time.deltaTime;
            if (waktuBintang[i] >= 1f)
            {
                waktuBintang[i] = 0f;
                PindahBintang(i);
            }
            AturUkuran(bintang[i].transform, besar * ukuranBintang * Mathf.Sin(waktuBintang[i] * Mathf.PI));
        }
    }

    void PindahBintang(int i)
    {
        Bounds b = alat.bounds;
        bintang[i].transform.position = new Vector3(Random.Range(b.min.x, b.max.x),
                                                    Random.Range(b.min.y, b.max.y),
                                                    b.center.z);
        AturUkuran(bintang[i].transform, 0f);
    }

    SpriteRenderer BuatAnak(string nama, Sprite sprite, int selisih)
    {
        GameObject go = new GameObject(nama);
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = alat.sortingLayerID;
        sr.sortingOrder = alat.sortingOrder + selisih;
        return sr;
    }

    // Ukuran dalam satuan dunia, tidak terpengaruh scale objek induk
    void AturUkuran(Transform t, float ukuranDunia)
    {
        Vector3 s = transform.lossyScale;
        t.localScale = new Vector3(ukuranDunia / Mathf.Max(0.0001f, Mathf.Abs(s.x)),
                                   ukuranDunia / Mathf.Max(0.0001f, Mathf.Abs(s.y)), 1f);
    }

    static Sprite BuatGlow()
    {
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Vector2 tengah = Vector2.one * (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float a = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), tengah) / tengah.x);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // Bintang pixel 4 sudut
    static Sprite BuatBintang()
    {
        const int n = 9;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;

        int m = n / 2;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                int dx = Mathf.Abs(x - m);
                int dy = Mathf.Abs(y - m);
                bool isi = dx == 0 || dy == 0 || (dx == 1 && dy == 1);
                tex.SetPixel(x, y, isi ? Color.white : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}
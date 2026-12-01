using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

// Animasi serangan alat musik: ikon muncul -> dimainkan Ujang -> gelombang suara menghantam boss.
// Tidak perlu dipasang manual, MemoryFogQuiz menambahkannya otomatis saat Play.
public class SeranganAlatMusik : MonoBehaviour
{
    public enum GayaMain { Goyang, Denyut, Gesek }

    [System.Serializable]
    public class DataLevel
    {
        public string nama;
        public Color warna = Color.white;
        public int jumlahGelombang = 3;
        public float skalaIkon = 1.4f;      // kali ukuran asli ikon
        public GayaMain gaya;
    }

    [Header("Urutan: Level 1, Level 2, Level 3")]
    public DataLevel[] dataLevel =
    {
        new DataLevel { nama = "Angklung",  warna = new Color(0.55f, 1f, 0.45f),  jumlahGelombang = 3, skalaIkon = 1.3f, gaya = GayaMain.Goyang },
        new DataLevel { nama = "Sarone",    warna = new Color(0.4f, 0.8f, 1f),    jumlahGelombang = 5, skalaIkon = 1.55f, gaya = GayaMain.Denyut },
        new DataLevel { nama = "Geso-geso", warna = new Color(1f, 0.82f, 0.2f),   jumlahGelombang = 8, skalaIkon = 1.8f, gaya = GayaMain.Gesek },
    };

    [Header("Posisi & Durasi")]
    [Tooltip("Posisi alat musik dihitung dari tengah karakter")]
    public Vector2 posisiPegang = new Vector2(-160f, 30f);
    public float durasiMuncul = 0.5f;
    public float durasiMain = 0.8f;
    public float durasiTerbang = 0.45f;
    public float durasiHilang = 0.25f;
    public float ukuranTeksLevel = 40f;

    private Sprite spriteCincin;

    public IEnumerator Mainkan(int level, Image ikon, Sprite spriteAlat, Image karakter, Image musuh,
                               TextMeshProUGUI contohTeks, System.Action saatKena)
    {
        level = Mathf.Clamp(level, 1, dataLevel.Length);
        DataLevel data = dataLevel[level - 1];
        if (spriteCincin == null) spriteCincin = BuatSpriteCincin();

        RectTransform rtIkon = ikon.rectTransform;
        RectTransform rtChar = karakter.rectTransform;
        Transform induk = rtIkon.parent;

        // Simpan kondisi asli supaya bisa dikembalikan
        Vector3 posIkonAsli = rtIkon.localPosition;
        Vector3 skalaIkonAsli = rtIkon.localScale;
        Quaternion rotIkonAsli = rtIkon.localRotation;
        Color warnaIkonAsli = ikon.color;
        Vector2 posCharAsli = rtChar.anchoredPosition;
        Vector3 skalaCharAsli = rtChar.localScale;

        Vector3 pusatChar = Pusat(induk, rtChar);
        Vector3 posPegang = pusatChar + (Vector3)posisiPegang;
        Vector3 skalaPenuh = skalaIkonAsli * data.skalaIkon;
        float lebarIkon = rtIkon.rect.width * data.skalaIkon;

        ikon.sprite = spriteAlat;
        ikon.preserveAspect = true;
        ikon.color = Color.white;
        rtIkon.localPosition = pusatChar;
        rtIkon.localScale = Vector3.zero;
        ikon.gameObject.SetActive(true);

        TextMeshProUGUI label = BuatLabel(contohTeks, induk, data.nama.ToUpper() + " - LEVEL " + level, data.warna);
        if (label != null)
        {
            label.rectTransform.localPosition = posPegang + Vector3.up * (lebarIkon * 0.5f + 35f);
            label.rectTransform.localScale = Vector3.zero;
        }

        // ---------- 1. MUNCUL: melompat keluar dari karakter sambil berputar ----------
        StartCoroutine(Ledakan(induk, ikon, posPegang, data.warna, lebarIkon * 2f, durasiMuncul));

        for (float w = 0f; w < durasiMuncul; w += Time.deltaTime)
        {
            float n = w / durasiMuncul;
            float halus = 1f - (1f - n) * (1f - n);

            rtIkon.localPosition = Vector3.Lerp(pusatChar, posPegang, halus) + Vector3.up * Mathf.Sin(n * Mathf.PI) * 60f;
            rtIkon.localScale = skalaPenuh * Membal(n);
            rtIkon.localRotation = Quaternion.Euler(0f, 0f, (1f - halus) * 360f);
            if (label != null) label.rectTransform.localScale = Vector3.one * Membal(n);
            yield return null;
        }
        rtIkon.localScale = skalaPenuh;
        if (label != null) label.rectTransform.localScale = Vector3.one;

        // ---------- 2. MAIN: alat musik dimainkan, gelombang suara meluncur ke boss ----------
        int jumlah = Mathf.Max(1, data.jumlahGelombang);
        float jeda = durasiMain / jumlah;
        int terkirim = 0;

        for (float w = 0f; w < durasiMain; w += Time.deltaTime)
        {
            while (terkirim < jumlah && w >= terkirim * jeda)
            {
                float sisi = (terkirim % 2 == 0) ? 1f : -1f;
                StartCoroutine(Gelombang(induk, ikon, posPegang, Pusat(induk, musuh.rectTransform), data.warna, sisi));
                terkirim++;
            }

            Vector3 geser = Vector3.zero;
            float miring = 0f;
            float skala = 1f;

            switch (data.gaya)
            {
                case GayaMain.Goyang:   // digoyang cepat
                    geser.x = Mathf.Sin(w * 45f) * 14f;
                    miring = Mathf.Sin(w * 45f) * 10f;
                    break;
                case GayaMain.Denyut:   // mengembang tiap nada
                    skala = 1f + Mathf.Abs(Mathf.Sin(w * 18f)) * 0.22f;
                    miring = Mathf.Sin(w * 9f) * 8f;
                    break;
                case GayaMain.Gesek:    // gerakan menggesek panjang
                    geser = new Vector3(Mathf.Sin(w * 22f) * 22f, Mathf.Cos(w * 11f) * 8f, 0f);
                    miring = Mathf.Sin(w * 22f) * 14f;
                    skala = 1f + Mathf.Abs(Mathf.Sin(w * 11f)) * 0.1f;
                    break;
            }

            rtIkon.localPosition = posPegang + geser;
            rtIkon.localRotation = Quaternion.Euler(0f, 0f, miring);
            rtIkon.localScale = skalaPenuh * skala;

            // Ujang ikut bergerak: melompat kecil sambil gepeng & memanjang
            float hentak = Mathf.Abs(Mathf.Sin(w * 14f));
            rtChar.anchoredPosition = posCharAsli + Vector2.up * hentak * 22f;
            rtChar.localScale = new Vector3(skalaCharAsli.x * (1.08f - hentak * 0.12f),
                                            skalaCharAsli.y * (0.92f + hentak * 0.14f),
                                            skalaCharAsli.z);
            yield return null;
        }

        rtChar.anchoredPosition = posCharAsli;
        rtChar.localScale = skalaCharAsli;
        rtIkon.localPosition = posPegang;
        rtIkon.localRotation = rotIkonAsli;
        rtIkon.localScale = skalaPenuh;

        // ---------- 3. KENA: tunggu gelombang terakhir sampai, lalu ledakan di boss ----------
        yield return new WaitForSeconds(durasiTerbang);

        StartCoroutine(Ledakan(induk, ikon, Pusat(induk, musuh.rectTransform), data.warna, 200f + 120f * level, 0.45f));
        if (saatKena != null) saatKena();

        // ---------- 4. HILANG ----------
        for (float w = 0f; w < durasiHilang; w += Time.deltaTime)
        {
            float n = w / durasiHilang;
            rtIkon.localScale = skalaPenuh * (1f - n);
            rtIkon.localPosition = posPegang + Vector3.up * n * 40f;
            if (label != null) label.alpha = 1f - n;
            yield return null;
        }

        if (label != null) Destroy(label.gameObject);

        ikon.gameObject.SetActive(false);
        ikon.color = warnaIkonAsli;
        rtIkon.localPosition = posIkonAsli;
        rtIkon.localScale = skalaIkonAsli;
        rtIkon.localRotation = rotIkonAsli;
    }

    // Satu cincin gelombang suara: terbang melengkung dari alat musik ke boss sambil membesar
    IEnumerator Gelombang(Transform induk, Image ikon, Vector3 dari, Vector3 ke, Color warna, float sisi)
    {
        Image efek = BuatEfek(spriteCincin, induk, ikon.transform.GetSiblingIndex(), warna, 100f);
        Vector3 arah = (ke - dari).normalized;
        Vector3 samping = new Vector3(-arah.y, arah.x, 0f);

        for (float w = 0f; w < durasiTerbang; w += Time.deltaTime)
        {
            float n = w / durasiTerbang;
            efek.rectTransform.localPosition = Vector3.Lerp(dari, ke, n * n) + samping * sisi * Mathf.Sin(n * Mathf.PI) * 60f;
            efek.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.2f, n);
            efek.color = new Color(warna.r, warna.g, warna.b, Mathf.Lerp(1f, 0.6f, n));
            yield return null;
        }
        Destroy(efek.gameObject);
    }

    // Cincin yang mengembang lalu memudar (saat alat musik muncul & saat boss terkena)
    IEnumerator Ledakan(Transform induk, Image ikon, Vector3 posisi, Color warna, float ukuran, float durasi)
    {
        Image efek = BuatEfek(spriteCincin, induk, ikon.transform.GetSiblingIndex(), warna, ukuran);
        efek.rectTransform.localPosition = posisi;

        for (float w = 0f; w < durasi; w += Time.deltaTime)
        {
            float n = w / durasi;
            efek.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.3f, 1f - (1f - n) * (1f - n));
            efek.color = new Color(warna.r, warna.g, warna.b, 1f - n);
            yield return null;
        }
        Destroy(efek.gameObject);
    }

    // Titik tengah sebuah UI, dalam koordinat lokal "induk"
    Vector3 Pusat(Transform induk, RectTransform rt)
    {
        return induk.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
    }

    Image BuatEfek(Sprite sprite, Transform induk, int urutan, Color warna, float ukuran)
    {
        GameObject go = new GameObject("EfekSuara", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = induk.gameObject.layer;

        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(induk, false);
        rt.SetSiblingIndex(urutan);     // tepat di belakang ikon alat musik
        rt.sizeDelta = Vector2.one * ukuran;

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = warna;
        img.raycastTarget = false;
        return img;
    }

    TextMeshProUGUI BuatLabel(TextMeshProUGUI contoh, Transform induk, string isi, Color warna)
    {
        if (contoh == null) return null;

        TextMeshProUGUI t = Instantiate(contoh, induk);
        t.gameObject.name = "LabelAlatMusik";
        t.gameObject.SetActive(true);

        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(700f, 70f);
        rt.localRotation = Quaternion.identity;
        rt.SetAsLastSibling();

        t.text = isi;
        t.color = warna;
        t.enableAutoSizing = false;
        t.fontSize = ukuranTeksLevel;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.maxVisibleCharacters = 99999;
        t.raycastTarget = false;
        return t;
    }

    // Gambar cincin bergaya pixel, dibuat lewat kode jadi tidak perlu aset baru
    Sprite BuatSpriteCincin()
    {
        const int s = 32;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Vector2 tengah = Vector2.one * (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), tengah);
                tex.SetPixel(x, y, (d <= tengah.x && d >= tengah.x - 3f) ? Color.white : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
    }

    // Membesar sedikit melebihi 1 lalu mengendap
    float Membal(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }
}
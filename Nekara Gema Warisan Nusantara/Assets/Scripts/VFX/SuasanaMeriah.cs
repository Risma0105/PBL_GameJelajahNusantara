using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

// Confetti jatuh + meriam confetti + NPC joget. Semua dibuat lewat kode, tanpa aset.
public class SuasanaMeriah : MonoBehaviour
{
    [Header("Confetti Jatuh")]
    public int jumlahJatuh = 60;
    public Vector2 kecepatanJatuh = new Vector2(100f, 220f);   // paling lambat, paling cepat

    [Header("Meriam Confetti (pojok kiri & kanan bawah)")]
    public bool pakaiMeriam = true;
    public float jedaMeriam = 6f;           // detik antar tembakan
    public int jumlahPerMeriam = 40;

    [Header("Warna")]
    public Color[] warna =
    {
        new Color(0.95f, 0.25f, 0.25f), new Color(1f, 0.8f, 0.15f), new Color(0.25f, 0.8f, 0.35f),
        new Color(0.2f, 0.6f, 1f),      new Color(0.9f, 0.4f, 0.85f), Color.white
    };

    [Header("NPC Ikut Joget (boleh kosong)")]
    public Transform[] yangIkutJoget;
    public float tinggiLompat = 0.12f;      // satuan dunia
    public float kecepatanJoget = 6f;

    class Kertas
    {
        public RectTransform rt;
        public Vector2 pos, kecepatan;
        public float fase, sudut, putar, balik;
        public bool dariMeriam;
    }

    private readonly List<Kertas> semua = new List<Kertas>();
    private GameObject kanvasObj;
    private RectTransform area;
    private Vector3[] posisiAwal;
    private float hitungMeriam = 0.5f;      // tembakan pertama sesaat setelah scene dibuka

    void Start()
    {
        BuatKanvas();

        // Confetti jatuh disebar di atas layar supaya turunnya bertahap
        for (int i = 0; i < jumlahJatuh; i++)
        {
            Kertas k = BuatKertas();
            JatuhkanDariAtas(k);
            k.pos.y += Random.Range(0f, 1080f);
        }

        if (yangIkutJoget != null)
        {
            posisiAwal = new Vector3[yangIkutJoget.Length];
            for (int i = 0; i < yangIkutJoget.Length; i++)
                if (yangIkutJoget[i] != null) posisiAwal[i] = yangIkutJoget[i].localPosition;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float setengahTinggi = area.rect.height * 0.5f;

        if (pakaiMeriam)
        {
            hitungMeriam -= dt;
            if (hitungMeriam <= 0f)
            {
                hitungMeriam = jedaMeriam;
                Tembak(-1f);
                Tembak(1f);
            }
        }

        foreach (Kertas k in semua)
        {
            if (!k.rt.gameObject.activeSelf) continue;

            if (k.dariMeriam)
            {
                // Meluncur ke atas, melambat, lalu melayang turun
                k.kecepatan.x *= Mathf.Exp(-dt);
                k.kecepatan.y = Mathf.Max(k.kecepatan.y - 1100f * dt, -220f);
            }

            k.fase += dt * 3f;
            k.pos += k.kecepatan * dt;
            k.pos.x += Mathf.Sin(k.fase) * 40f * dt;
            k.sudut += k.putar * dt;

            k.rt.anchoredPosition = k.pos;
            k.rt.localRotation = Quaternion.Euler(0f, 0f, k.sudut);
            k.rt.localScale = new Vector3(Mathf.Cos(k.fase * k.balik), 1f, 1f);   // efek kertas berbalik

            if (k.pos.y < -setengahTinggi - 40f)
            {
                if (k.dariMeriam) k.rt.gameObject.SetActive(false);     // disimpan untuk dipakai lagi
                else JatuhkanDariAtas(k);
            }
        }

        AnimasiJoget();
    }

    void BuatKanvas()
    {
        kanvasObj = new GameObject("KanvasConfetti", typeof(RectTransform));
        kanvasObj.transform.SetParent(transform, false);

        Canvas kanvas = kanvasObj.AddComponent<Canvas>();
        kanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        kanvas.sortingOrder = -1;       // di bawah UI game, tidak menghalangi klik

        CanvasScaler skala = kanvasObj.AddComponent<CanvasScaler>();
        skala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        skala.referenceResolution = new Vector2(1920f, 1080f);
        skala.matchWidthOrHeight = 0.5f;

        area = (RectTransform)kanvasObj.transform;
        Canvas.ForceUpdateCanvases();
    }

    Kertas BuatKertas()
    {
        GameObject go = new GameObject("Kertas", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(area, false);

        Image gambar = go.GetComponent<Image>();
        gambar.raycastTarget = false;
        if (warna.Length > 0) gambar.color = warna[Random.Range(0, warna.Length)];

        Kertas k = new Kertas { rt = (RectTransform)go.transform };
        k.rt.sizeDelta = new Vector2(Random.Range(9f, 15f), Random.Range(12f, 22f));
        k.fase = Random.Range(0f, 6.28f);
        k.sudut = Random.Range(0f, 360f);
        k.putar = Random.Range(-180f, 180f);
        k.balik = Random.Range(1f, 2.5f);

        semua.Add(k);
        return k;
    }

    void JatuhkanDariAtas(Kertas k)
    {
        float w = area.rect.width * 0.5f;
        k.pos = new Vector2(Random.Range(-w, w), area.rect.height * 0.5f + 30f);
        k.kecepatan = new Vector2(Random.Range(-30f, 30f), -Random.Range(kecepatanJatuh.x, kecepatanJatuh.y));
    }

    // sisi: -1 = pojok kiri, 1 = pojok kanan
    void Tembak(float sisi)
    {
        Vector2 asal = new Vector2(sisi * area.rect.width * 0.5f, -area.rect.height * 0.5f);

        for (int i = 0; i < jumlahPerMeriam; i++)
        {
            Kertas k = semua.Find(x => x.dariMeriam && !x.rt.gameObject.activeSelf);
            if (k == null)
            {
                k = BuatKertas();
                k.dariMeriam = true;
            }

            k.rt.gameObject.SetActive(true);
            k.pos = asal;
            k.rt.anchoredPosition = asal;
            k.kecepatan = new Vector2(-sisi * Random.Range(150f, 850f), Random.Range(800f, 1500f));
        }
    }

    void AnimasiJoget()
    {
        if (posisiAwal == null) return;

        for (int i = 0; i < posisiAwal.Length; i++)
        {
            if (yangIkutJoget[i] == null) continue;

            // Tiap NPC beda irama sedikit supaya tidak seragam
            float lompat = Mathf.Abs(Mathf.Sin(Time.time * kecepatanJoget + i * 0.9f)) * tinggiLompat;
            yangIkutJoget[i].localPosition = posisiAwal[i] + Vector3.up * lompat;
        }
    }
}
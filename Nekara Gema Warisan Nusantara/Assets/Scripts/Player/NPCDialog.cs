using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using TMPro;

public class NPCDialog : MonoBehaviour
{
    [Header("Nama yang Tampil di Guide")]
    public string namaTampilan = "Warga Lokal";

    [Header("Referensi Bubble Dialog")]
    public GameObject bubblePlayer;     // Tarik Textbox_MC
    public GameObject bubbleNPC;        // Tarik Textbox_NPC

    public TMP_Text teksPlayer;         // Tarik Text_Player
    public TMP_Text teksNPC;            // Tarik Text_NPC

    [Header("Fokus Kamera Dialog")]
    [Tooltip("Opsional: titik yang difokuskan kamera. Kosong = posisi NPC ini.")]
    public Transform titikFokus;

    [Header("Mode Dipakai Script Lain")]
    [Tooltip("Centang kalau dialog ini dijalankan script lain (misal NPCCrafting). Input E dan trigger bawaan dimatikan.")]
    public bool dikendalikanScriptLain = false;

    [Header("Ukuran Bubble Dinamis")]
    public Vector2 padding = new Vector2(0f, 20f); // HANYA y (atas-bawah) yang dipakai. x diabaikan, lihat paddingKiriKanan
    [Tooltip("Total ruang kosong kiri+kanan (dibagi rata). Makin kecil = makin mepet. 0 = teks menempel ke tepi.")]
    public float paddingKiriKanan = 30f;
    [Tooltip("Kelonggaran kecil di lebar teks supaya baris tidak terpotong karena pembulatan. Naikkan kalau ada kata turun.")]
    public float slackLebar = 2f;
    public float lebarMin = 40f;
    public float lebarMaks = 300f;
    public float tinggiMin = 20f;

    [Header("Efek Ketik & Animasi")]
    [Tooltip("Centang = bubble bertambah tinggi tiap baris baru. Kosong = bubble langsung tinggi penuh.")]
    public bool bubbleIkutNgetik = true;
    public float kecepatanKetik = 40f;      // huruf per detik
    public float jedaTandaBaca = 0.15f;     // jeda tambahan di . , ! ?
    [Tooltip("Makin besar makin cepat bubble membesar. 15 = santai, 30 = cepat, 60 = hampir instan")]
    public float kecepatanTumbuh = 20f;
    [Tooltip("Bubble muncul dari ukuran ini (0.6 = 60%) lalu membesar ke 100%. Isi 1 untuk mematikan pop-in.")]
    [Range(0.2f, 1f)] public float skalaAwal = 0.6f;
    [Tooltip("Berapa detik SEBELUM baris baru mulai, kotak sudah mulai naik")]
    public float waktuAntisipasi = 0.25f;

    [System.Serializable]
    public struct DialogData
    {
        public bool apakahPlayerYangNgomong; // Centang jika Player yang ngomong
        [TextArea(2, 4)]
        public string isiPesan;
    }

    [Tooltip("Dialog bawaan (dipakai kalau 'Dikendalikan Script Lain' tidak dicentang)")]
    public DialogData[] daftarPercakapan;

    [Header("Referensi UI Crafting / Progress")]
    public GameObject panelCraftingAtauBadge;

    [Header("Pengaturan Buku Budaya (Culture Book)")]
    [Tooltip("Nama alat musik yang terkait dengan NPC ini, contoh: Angklung")]
    public string namaAlatMusikTerkait = "Angklung";

    [Header("Marker Minimap")]
    [Tooltip("Marker biru (TitikMiniMap) yang baru muncul setelah ngobrol dengan Warlok")]
    public GameObject titikMiniMap;

    // ---------- state ----------
    private DialogData[] dataAktif;
    private System.Action aksiSelesai;
    private int indeksDialog = 0;

    private bool playerDekat = false;
    private bool sedangBerdialog = false;

    // State bubble yang sedang aktif
    private Coroutine ketikCoroutine;
    private bool sedangMengetik = false;
    private TMP_Text teksAktif;
    private RectTransform rtBubbleAktif;
    private float lebarAkhirAktif;
    private float tinggiAkhirAktif;

    public bool SedangBerdialog { get { return sedangBerdialog; } }

    // Penanda "pemain sudah ngobrol dengan Warga Lokal", dibaca UIManager
    public static string KunciSudahBicara(string namaScene)
    {
        return "SudahBicaraWarga_" + namaScene;
    }

    // Penanda marker minimap sudah dibuka
    public static string KunciMarker(string namaScene)
    {
        return "MarkerWarlok_" + namaScene;
    }

    void Start()
    {
        TutupSemuaBubble();
        if (panelCraftingAtauBadge != null) panelCraftingAtauBadge.SetActive(false);

        // Marker minimap: sembunyi kalau belum pernah ngobrol, tampil kalau sudah
        if (titikMiniMap != null)
        {
            string kunci = KunciMarker(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            titikMiniMap.SetActive(PlayerPrefs.GetInt(kunci, 0) == 1);
        }
    }

    void Update()
    {
        if (dikendalikanScriptLain) return;

        if (playerDekat && Input.GetKeyDown(KeyCode.E))
        {
            if (!sedangBerdialog) MulaiDialogBawaan();
            else TekanLanjut();
        }
    }

    // =====================================
    // API PUBLIK (dipanggil script lain)
    // =====================================

    // Mulai dialog dengan data sendiri. 'selesai' dipanggil saat baris terakhir ditutup.
    public void MulaiDialog(DialogData[] data, System.Action selesai)
    {
        if (data == null || data.Length == 0)
        {
            if (selesai != null) selesai.Invoke();
            return;
        }

        dataAktif = data;
        aksiSelesai = selesai;
        sedangBerdialog = true;
        indeksDialog = 0;

        // Kamera geser, HUD fade out, vignette fade in
        if (DialogueFocusController.Instance != null)
            DialogueFocusController.Instance.Mulai(titikFokus != null ? titikFokus : transform);

        if (UIManager.Instance != null)
        {
            UIManager.Instance.TampilkanPesan("");
        }

        TampilkanPesanSaatIni();
    }

    // Dipanggil saat player tekan E: skip ketikan, atau lanjut ke baris berikutnya
    public void TekanLanjut()
    {
        if (!sedangBerdialog) return;

        if (sedangMengetik) SelesaikanKetik();
        else LanjutDialog();
    }

    // Tutup paksa (misal player menjauh)
    public void TutupDialog()
    {
        sedangBerdialog = false;
        aksiSelesai = null;
        TutupSemuaBubble();

        // Kembalikan kamera & HUD ke normal
        if (DialogueFocusController.Instance != null)
            DialogueFocusController.Instance.Selesai();
    }

    // =====================================
    // INTERNAL
    // =====================================

    void MulaiDialogBawaan()
    {
        MulaiDialog(daftarPercakapan, null);
    }

    void LanjutDialog()
    {
        indeksDialog++;
        if (dataAktif != null && indeksDialog < dataAktif.Length) TampilkanPesanSaatIni();
        else SelesaiDialog();
    }

    void TampilkanPesanSaatIni()
    {
        TutupSemuaBubble();

        if (dataAktif == null || indeksDialog >= dataAktif.Length) return;

        DialogData dialogAktif = dataAktif[indeksDialog];

        GameObject bubble = dialogAktif.apakahPlayerYangNgomong ? bubblePlayer : bubbleNPC;
        TMP_Text teks = dialogAktif.apakahPlayerYangNgomong ? teksPlayer : teksNPC;

        if (bubble == null || teks == null) return;

        CekKomponenPengganggu(bubble, teks);

        bubble.SetActive(true);
        teksAktif = teks;
        rtBubbleAktif = bubble.GetComponent<RectTransform>();
        ketikCoroutine = StartCoroutine(KetikTeks(teks, dialogAktif.isiPesan));
    }

    IEnumerator KetikTeks(TMP_Text teks, string isi)
    {
        sedangMengetik = true;
        RectTransform rtTeks = teks.rectTransform;

        // 1. Isi teks penuh, tapi sembunyikan dulu
        teks.richText = true; // dibutuhkan untuk tag <nobr>
        teks.text = LindungiKata(isi);
        teks.maxVisibleCharacters = 0;

        // 2. Ukur teks (sementara pakai titik-anchor supaya sizeDelta = ukuran asli)
        PasangAnchorUkur(rtTeks);
        HitungUkuranAkhir(teks, out lebarAkhirAktif, out tinggiAkhirAktif);

        // 3. Teks mengisi bubble dikurangi padding (Unity yang menata posisinya)
        PasangAnchorIsi(rtTeks);

        TMP_TextInfo info = teks.textInfo;
        int total = info.characterCount;
        int totalBaris = Mathf.Max(1, info.lineCount);

        // Keadaan awal animasi
        float tinggiSekarang = bubbleIkutNgetik ? HitungTinggiUntukBaris(1, totalBaris) : tinggiAkhirAktif;
        float skalaSekarang = skalaAwal;
        AturBubble(tinggiSekarang, skalaSekarang);

        float jedaHuruf = 1f / Mathf.Max(1f, kecepatanKetik);
        int antisipasi = Mathf.CeilToInt(kecepatanKetik * waktuAntisipasi);
        float sisaJeda = 0f;
        int tampil = 0;

        // 4. Loop per frame: huruf muncul berdasarkan waktu, bubble bergerak halus
        while (tampil < total)
        {
            sisaJeda -= Time.unscaledDeltaTime;
            while (sisaJeda <= 0f && tampil < total)
            {
                tampil++;
                char huruf = info.characterInfo[tampil - 1].character;
                sisaJeda += jedaHuruf;
                if (huruf == '.' || huruf == ',' || huruf == '!' || huruf == '?') sisaJeda += jedaTandaBaca;
            }
            teks.maxVisibleCharacters = tampil;

            // Target tinggi: lihat sedikit ke depan supaya kotak naik SEBELUM baris baru muncul
            float targetTinggi = tinggiAkhirAktif;
            if (bubbleIkutNgetik)
            {
                int idx = Mathf.Clamp(tampil + antisipasi, 1, total);
                int baris = Mathf.Clamp(info.characterInfo[idx - 1].lineNumber + 1, 1, totalBaris);
                targetTinggi = HitungTinggiUntukBaris(baris, totalBaris);
            }

            float k = 1f - Mathf.Exp(-kecepatanTumbuh * Time.unscaledDeltaTime);
            tinggiSekarang = Mathf.Lerp(tinggiSekarang, targetTinggi, k);
            skalaSekarang = Mathf.Lerp(skalaSekarang, 1f, k);
            AturBubble(tinggiSekarang, skalaSekarang);

            yield return null;
        }

        // 5. Huruf sudah habis, selesaikan gerakan bubble sampai mulus
        while (Mathf.Abs(tinggiSekarang - tinggiAkhirAktif) > 0.3f || skalaSekarang < 0.995f)
        {
            float k = 1f - Mathf.Exp(-kecepatanTumbuh * Time.unscaledDeltaTime);
            tinggiSekarang = Mathf.Lerp(tinggiSekarang, tinggiAkhirAktif, k);
            skalaSekarang = Mathf.Lerp(skalaSekarang, 1f, k);
            AturBubble(tinggiSekarang, skalaSekarang);
            yield return null;
        }

        SelesaikanKetik();
    }

    // Tinggi bubble (tanpa padding) saat 'baris' baris sudah dibutuhkan
    float HitungTinggiUntukBaris(int baris, int totalBaris)
    {
        return Mathf.Max(tinggiMin, tinggiAkhirAktif * baris / totalBaris);
    }

    void SelesaikanKetik()
    {
        if (ketikCoroutine != null) StopCoroutine(ketikCoroutine);
        ketikCoroutine = null;
        sedangMengetik = false;

        if (teksAktif != null)
        {
            teksAktif.maxVisibleCharacters = 99999;
            AturBubble(tinggiAkhirAktif, 1f);
        }
    }

    // Ukur teks yang BENERAN ke-render
    void HitungUkuranAkhir(TMP_Text teks, out float lebar, out float tinggi)
    {
        RectTransform rt = teks.rectTransform;

        teks.enableAutoSizing = false; // font dialog tidak ikut membesar otomatis
        Vector4 m = teks.margin;
        teks.margin = new Vector4(0f, m.y, 0f, m.w); // margin kiri-kanan bawaan TMP dimatikan
        teks.textWrappingMode = TextWrappingModes.Normal;
        teks.overflowMode = TextOverflowModes.Overflow;
        teks.alignment = bubbleIkutNgetik ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Center;

        // Kata terpanjang tidak boleh dipotong. Kalau lebih lebar dari lebarMaks,
        // batas lebar dinaikkan seperlunya supaya kata itu tetap utuh dalam satu baris.
        float kataTerlebar = HitungKataTerlebar(teks);
        float batasLebar = Mathf.Max(lebarMaks, kataTerlebar + slackLebar);

        // Pass 1: render selebar maksimal, cari baris terpanjang
        rt.sizeDelta = new Vector2(batasLebar, 2000f);
        teks.ForceMeshUpdate();

        TMP_TextInfo info = teks.textInfo;
        int barisTarget = info.lineCount;
        float terlebar = LebarTeksTerlihat(info);

        lebar = Mathf.Clamp(terlebar + slackLebar, lebarMin, batasLebar);
        lebar = Mathf.Max(lebar, kataTerlebar + slackLebar);

        // Pass 2: pastikan di lebar final tidak ada baris tambahan DAN tidak ada kata terpotong
        for (int n = 0; n < 200; n++)
        {
            rt.sizeDelta = new Vector2(lebar, 2000f);
            teks.ForceMeshUpdate();

            bool barisBertambah = teks.textInfo.lineCount > barisTarget;
            bool kataTerpotong = AdaKataTerpotong(teks.textInfo);

            if ((!barisBertambah && !kataTerpotong) || lebar >= batasLebar) break;
            lebar = Mathf.Min(lebar + 1f, batasLebar);
        }

        info = teks.textInfo;
        float tinggiBaris = info.lineCount > 0 ? info.lineInfo[0].lineHeight : teks.fontSize;
        float dariBaris = info.lineCount * tinggiBaris;
        float dariPreferred = teks.GetPreferredValues(teks.text, lebar, 0f).y;
        tinggi = Mathf.Max(Mathf.Max(dariBaris, dariPreferred), tinggiMin);
    }

    // Kata ber-tanda-hubung (alat-alat, Nusantara-an, dst.) dibungkus <nobr>
    // supaya TMP tidak memotongnya di tanda hubung.
    string LindungiKata(string isi)
    {
        if (string.IsNullOrEmpty(isi)) return isi;
        return Regex.Replace(isi, @"[^\s<>]*[-\u2010\u2013\u2014][^\s<>]*", "<nobr>$0</nobr>");
    }

    // Lebar kata terpanjang dalam satu baris (tanpa wrap)
    float HitungKataTerlebar(TMP_Text teks)
    {
        float maks = 0f;
        string[] kata = teks.text.Split(new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < kata.Length; i++)
            maks = Mathf.Max(maks, teks.GetPreferredValues(kata[i], 100000f, 0f).x);
        return maks;
    }

    // True kalau ada baris yang putus di tengah kata (tanpa spasi di antara dua baris)
    bool AdaKataTerpotong(TMP_TextInfo info)
    {
        for (int i = 0; i < info.lineCount - 1; i++)
        {
            int akhir = info.lineInfo[i].lastCharacterIndex;
            int awalBerikut = info.lineInfo[i + 1].firstCharacterIndex;

            if (akhir < 0 || awalBerikut >= info.characterCount) continue;
            if (awalBerikut != akhir + 1) continue; // ada spasi/pemisah di antaranya = aman

            char a = info.characterInfo[akhir].character;
            char b = info.characterInfo[awalBerikut].character;

            if (!char.IsWhiteSpace(a) && a != '\u200B' && !char.IsWhiteSpace(b))
                return true;
        }
        return false;
    }

    // Layout Group / Content Size Fitter akan menimpa ukuran dari script ini
    void CekKomponenPengganggu(GameObject bubble, TMP_Text teks)
    {
        if (bubble.GetComponent<UnityEngine.UI.ContentSizeFitter>() != null)
            Debug.LogWarning("[NPCDialog] " + bubble.name + " punya ContentSizeFitter, ini menimpa lebar bubble. Hapus/matikan.", bubble);
        if (bubble.GetComponent<UnityEngine.UI.LayoutGroup>() != null)
            Debug.LogWarning("[NPCDialog] " + bubble.name + " punya Layout Group, ini menimpa ukuran bubble. Hapus/matikan.", bubble);
        if (bubble.transform.parent != null && bubble.transform.parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null)
            Debug.LogWarning("[NPCDialog] Parent " + bubble.name + " punya Layout Group, ini bisa menimpa ukuran bubble.", bubble);
        if (teks.GetComponent<UnityEngine.UI.ContentSizeFitter>() != null)
            Debug.LogWarning("[NPCDialog] " + teks.name + " punya ContentSizeFitter, ini menimpa ukuran teks. Hapus/matikan.", teks);
    }

    // Lebar huruf yang benar-benar tampak (tanpa spasi di ujung baris)
    float LebarTeksTerlihat(TMP_TextInfo info)
    {
        float maks = 0f;
        for (int i = 0; i < info.lineCount; i++)
        {
            int a = info.lineInfo[i].firstVisibleCharacterIndex;
            int b = info.lineInfo[i].lastVisibleCharacterIndex;
            if (a < 0 || b < a || b >= info.characterCount) continue;
            float w = info.characterInfo[b].xAdvance - info.characterInfo[a].origin;
            maks = Mathf.Max(maks, w);
        }
        if (maks <= 0f)
            for (int i = 0; i < info.lineCount; i++)
                maks = Mathf.Max(maks, info.lineInfo[i].width);
        return maks;
    }

    // Titik-anchor di tengah: dipakai hanya saat mengukur
    void PasangAnchorUkur(RectTransform rt)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
    }

    // Teks mengisi seluruh bubble, dengan jarak tepi sebesar padding
    void PasangAnchorIsi(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(paddingKiriKanan * 0.5f, padding.y * 0.5f);
        rt.offsetMax = new Vector2(-paddingKiriKanan * 0.5f, -padding.y * 0.5f);
    }

    // Lebar bubble selalu final; tinggi dan skala dianimasikan
    void AturBubble(float tinggiTeks, float skala)
    {
        if (rtBubbleAktif == null) return;
        rtBubbleAktif.sizeDelta = new Vector2(lebarAkhirAktif + paddingKiriKanan, tinggiTeks + padding.y);
        rtBubbleAktif.localScale = new Vector3(skala, skala, 1f);
    }

    void TutupSemuaBubble()
    {
        if (ketikCoroutine != null) StopCoroutine(ketikCoroutine);
        ketikCoroutine = null;
        sedangMengetik = false;

        if (bubblePlayer != null)
        {
            bubblePlayer.transform.localScale = Vector3.one;
            bubblePlayer.SetActive(false);
        }
        if (bubbleNPC != null)
        {
            bubbleNPC.transform.localScale = Vector3.one;
            bubbleNPC.SetActive(false);
        }
    }

    void SelesaiDialog()
    {
        sedangBerdialog = false;
        TutupSemuaBubble();

        // Kembalikan kamera & HUD ke normal
        if (DialogueFocusController.Instance != null)
            DialogueFocusController.Instance.Selesai();

        // Kalau dialog dijalankan script lain, serahkan kelanjutannya ke callback
        if (aksiSelesai != null)
        {
            System.Action aksi = aksiSelesai;
            aksiSelesai = null;
            aksi.Invoke();
            return;
        }

        // Dialog bawaan = Warga Lokal. Catat untuk scene ini.
        if (!dikendalikanScriptLain)
        {
            string namaScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

            PlayerPrefs.SetInt(KunciSudahBicara(namaScene), 1);

            // Munculkan marker minimap & simpan statusnya
            if (titikMiniMap != null) titikMiniMap.SetActive(true);
            PlayerPrefs.SetInt(KunciMarker(namaScene), 1);

            PlayerPrefs.Save();
        }

        if (!string.IsNullOrEmpty(namaAlatMusikTerkait))
        {
            CultureBookManager.BukaProgresBuku(namaAlatMusikTerkait, "Warlok");
            Debug.Log("📖 Informasi awal " + namaAlatMusikTerkait + " terbuka di Culture Book!");
        }

        if (panelCraftingAtauBadge != null) panelCraftingAtauBadge.SetActive(true);

        if (UIManager.Instance != null) UIManager.Instance.TampilkanDefault();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (dikendalikanScriptLain) return;

        if (other.CompareTag("Player"))
        {
            playerDekat = true;
            string pesanPanduan = "Tekan 'E' untuk bicara dengan " + namaTampilan;
            Debug.Log(pesanPanduan);

            if (UIManager.Instance != null) UIManager.Instance.TampilkanPesan(pesanPanduan);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (dikendalikanScriptLain) return;

        if (other.CompareTag("Player"))
        {
            playerDekat = false;
            TutupDialog();

            if (UIManager.Instance != null) UIManager.Instance.TampilkanDefault();
        }
    }
}
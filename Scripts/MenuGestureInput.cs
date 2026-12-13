using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum JenisAksiMenu { Mulai, Tutorial, Credits, Exit, TutupCredits, KeMenu, GantiKeCredit, GantiKeStory }

[System.Serializable]
public class PilihanMenu
{
    public string nama;
    public JenisAksiMenu aksi;
    public string gestureKanan = "rock";
    public string gestureKiri = "rock";
    public float durasiTahan = 1f;
    public Color warnaBar = Color.white;
}

public class MenuGestureInput : MonoBehaviour
{
    [Header("Pilihan (gesture huruf kecil, sama dengan class_names)")]
    public PilihanMenu[] daftarPilihan =
    {
        new PilihanMenu { nama = "Mulai", aksi = JenisAksiMenu.Mulai, gestureKanan = "rock", gestureKiri = "rock", durasiTahan = 1f, warnaBar = new Color(0.3f, 0.85f, 0.4f) },
        new PilihanMenu { nama = "Tutorial", aksi = JenisAksiMenu.Tutorial, gestureKanan = "peace", gestureKiri = "peace", durasiTahan = 1f, warnaBar = new Color(0.3f, 0.6f, 0.95f) },
        new PilihanMenu { nama = "Credits", aksi = JenisAksiMenu.Credits, gestureKanan = "metal", gestureKiri = "metal", durasiTahan = 1f, warnaBar = new Color(0.95f, 0.85f, 0.25f) },
        new PilihanMenu { nama = "Exit", aksi = JenisAksiMenu.Exit, gestureKanan = "paper", gestureKiri = "paper", durasiTahan = 1.8f, warnaBar = new Color(0.9f, 0.3f, 0.3f) },
        new PilihanMenu { nama = "Tutup Credits", aksi = JenisAksiMenu.TutupCredits, gestureKanan = "metal", gestureKiri = "metal", durasiTahan = 1f, warnaBar = new Color(0.95f, 0.85f, 0.25f) },
        new PilihanMenu { nama = "Ganti ke Credit", aksi = JenisAksiMenu.GantiKeCredit, gestureKanan = "peace", gestureKiri = "metal", durasiTahan = 1f, warnaBar = new Color(0.3f, 0.6f, 0.95f) },
        new PilihanMenu { nama = "Ganti ke Story", aksi = JenisAksiMenu.GantiKeStory, gestureKanan = "metal", gestureKiri = "peace", durasiTahan = 1f, warnaBar = new Color(0.3f, 0.6f, 0.95f) },
    };

    [Header("UI")]
    public Image barProgress;
    public GameObject panelCredits;
    public Image barCredits;

    [Header("Panel Story dan Credit")]
    public GameObject isiStory;
    public GameObject isiCredit;
    public GameObject penggantiStory;
    public GameObject penggantiCredit;
    [Tooltip("Bar di dalam Pengganti(Story), dipakai saat tahan gesture ganti ke Credit.")]
    public Image barGantiKeCredit;
    [Tooltip("Bar di dalam Pengganti(Credit), dipakai saat tahan gesture ganti ke Story.")]
    public Image barGantiKeStory;
    public TMP_Text teksJudulPanel;
    public string judulStory = "Cerita";
    public string judulCredit = "Credit";

    [Header("Waktu")]
    public float abaikanInputAwal = 1.5f;
    public float toleransiPutus = 0.2f;

    [Header("Lainnya")]
    public KeyCode tombolMulaiCadangan = KeyCode.Space;
    public KeyCode tombolTutupCadangan = KeyCode.Escape;

    private HandSignUDPReceiver receiver;
    private float waktuMulai;
    private bool sudahLepas;
    private bool sudahJalan;
    private bool panelTerbuka;
    private bool lihatCredit;
    private int indeksTahan = -1;
    private float tahanSejak = -1f;
    private float putusSejak = -1f;

    void Start()
    {
        receiver = HandSignUDPReceiver.Instance;
        waktuMulai = Time.unscaledTime;

        if (panelCredits != null) panelCredits.SetActive(false);
        ResetTahan();
    }

    void Update()
    {
        if (sudahJalan) return;

        if (!panelTerbuka && Input.GetKeyDown(tombolMulaiCadangan))
        {
            JalankanAksi(JenisAksiMenu.Mulai);
            return;
        }
        if (panelTerbuka && Input.GetKeyDown(tombolTutupCadangan))
        {
            UbahPanelCredits(false);
            return;
        }

        if (Time.unscaledTime - waktuMulai < abaikanInputAwal) return;

        int indeksCocok = CariPilihanCocok();

        // Gesture harus dilepas dulu sekali, supaya pose yang kebetulan sama
        if (!sudahLepas)
        {
            if (indeksCocok < 0) sudahLepas = true;
            return;
        }

        if (indeksCocok >= 0 && indeksCocok != indeksTahan)
        {
            KosongkanBar();
            indeksTahan = indeksCocok;
            tahanSejak = Time.unscaledTime;
            putusSejak = -1f;
        }
        else if (indeksCocok >= 0)
        {
            putusSejak = -1f;
        }
        else if (indeksTahan >= 0)
        {
            // Putus sebentar (gesture berkedip) tidak mereset bar.
            if (putusSejak < 0f) putusSejak = Time.unscaledTime;
            if (Time.unscaledTime - putusSejak > toleransiPutus) ResetTahan();
        }

        float progres = 0f;
        if (indeksTahan >= 0)
        {
            float durasi = Mathf.Max(0.1f, daftarPilihan[indeksTahan].durasiTahan);
            progres = (Time.unscaledTime - tahanSejak) / durasi;
        }

        PasangBar(progres);

        if (progres >= 1f) JalankanAksi(daftarPilihan[indeksTahan].aksi);
    }

    private int CariPilihanCocok()
    {
        if (receiver == null) receiver = HandSignUDPReceiver.Instance;
        if (receiver == null || daftarPilihan == null) return -1;
        if (!receiver.TanganTerlihat(true) || !receiver.TanganTerlihat(false)) return -1;

        for (int i = 0; i < daftarPilihan.Length; i++)
        {
            PilihanMenu pilihan = daftarPilihan[i];

            if (!AksiBerlaku(pilihan.aksi)) continue;

            if (receiver.LastCommandRight == pilihan.gestureKanan &&
                receiver.LastCommandLeft == pilihan.gestureKiri)
            {
                return i;
            }
        }

        return -1;
    }

    private bool AksiBerlaku(JenisAksiMenu aksi)
    {
        if (!panelTerbuka)
        {
            return aksi != JenisAksiMenu.TutupCredits
                && aksi != JenisAksiMenu.GantiKeCredit
                && aksi != JenisAksiMenu.GantiKeStory;
        }

        if (aksi == JenisAksiMenu.TutupCredits) return true;
        if (aksi == JenisAksiMenu.GantiKeCredit) return !lihatCredit;
        if (aksi == JenisAksiMenu.GantiKeStory) return lihatCredit;
        return false;
    }

    private Image BarUntuk(JenisAksiMenu aksi)
    {
        if (aksi == JenisAksiMenu.GantiKeCredit) return barGantiKeCredit;
        if (aksi == JenisAksiMenu.GantiKeStory) return barGantiKeStory;
        return panelTerbuka && barCredits != null ? barCredits : barProgress;
    }

    private void PasangBar(float progres)
    {
        if (indeksTahan < 0) return;

        Image bar = BarUntuk(daftarPilihan[indeksTahan].aksi);
        if (bar == null) return;

        bar.color = daftarPilihan[indeksTahan].warnaBar;
        bar.fillAmount = Mathf.Clamp01(progres);
    }

    private void ResetTahan()
    {
        indeksTahan = -1;
        tahanSejak = -1f;
        putusSejak = -1f;

        KosongkanBar();
    }

    private void KosongkanBar()
    {
        if (barProgress != null) barProgress.fillAmount = 0f;
        if (barCredits != null) barCredits.fillAmount = 0f;
        if (barGantiKeCredit != null) barGantiKeCredit.fillAmount = 0f;
        if (barGantiKeStory != null) barGantiKeStory.fillAmount = 0f;
    }

    private void AturTampilan(bool credit)
    {
        lihatCredit = credit;

        if (isiStory != null) isiStory.SetActive(!credit);
        if (isiCredit != null) isiCredit.SetActive(credit);
        if (penggantiStory != null) penggantiStory.SetActive(!credit);
        if (penggantiCredit != null) penggantiCredit.SetActive(credit);
        if (teksJudulPanel != null) teksJudulPanel.text = credit ? judulCredit : judulStory;
    }

    private void UbahPanelCredits(bool buka)
    {
        panelTerbuka = buka;
        if (panelCredits != null) panelCredits.SetActive(buka);
        if (buka) AturTampilan(false);

        ResetTahan();
        sudahLepas = false;
    }

    private void BatalkanAksi(string pesan)
    {
        Debug.LogWarning("[MenuGestureInput] " + pesan);
        ResetTahan();
        sudahLepas = false;
    }

    private void JalankanAksi(JenisAksiMenu aksi)
    {
        AudioManager.Putar(JenisSuara.KlikPilih);

        switch (aksi)
        {
            case JenisAksiMenu.Mulai:
                if (GameManager.Instance == null)
                {
                    BatalkanAksi("GameManager.Instance tidak ditemukan.");
                    return;
                }
                sudahJalan = true;
                GameManager.Instance.MulaiRunBaru();
                break;

            case JenisAksiMenu.Tutorial:
                if (GameManager.Instance == null || !GameManager.Instance.MulaiTutorial())
                {
                    BatalkanAksi("Tutorial tidak bisa dimulai (GameManager atau scene Tutorial belum siap).");
                    return;
                }
                sudahJalan = true;
                break;

            case JenisAksiMenu.Credits:
                if (panelCredits == null)
                {
                    BatalkanAksi("panelCredits belum diisi di Inspector.");
                    return;
                }
                UbahPanelCredits(true);
                break;

            case JenisAksiMenu.TutupCredits:
                UbahPanelCredits(false);
                break;

            case JenisAksiMenu.GantiKeCredit:
                AturTampilan(true);
                ResetTahan();
                sudahLepas = false;
                break;

            case JenisAksiMenu.GantiKeStory:
                AturTampilan(false);
                ResetTahan();
                sudahLepas = false;
                break;

            case JenisAksiMenu.KeMenu:
                if (GameManager.Instance == null)
                {
                    BatalkanAksi("GameManager.Instance tidak ditemukan.");
                    return;
                }
                sudahJalan = true;
                GameManager.Instance.KembaliKeMenu();
                break;

            case JenisAksiMenu.Exit:
                sudahJalan = true;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }
}
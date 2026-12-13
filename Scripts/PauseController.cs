using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PauseController : MonoBehaviour
{
    private enum Aksi { Tidak, Lanjut, Ulang, Menu }

    [Header("UI")]
    public GameObject panelJeda;
    public TMP_Text teksAlasan;
    public TMP_Text teksCountdown;
    public Image barProgress;

    [Header("Tangan hilang")]
    public float handLostDelay = 0.7f;
    public float masaTenggangAwal = 2.5f;
    public float masaTenggangPertama = 8f;
    private static bool sudahPernahMulai = false;
    public float masaTenggangSetelahLanjut = 1.5f;

    [Header("Gesture di menu jeda")]
    public float tahanLanjut = 0.8f;
    public float tahanUlang = 1.5f;
    public float tahanMenu = 1.5f;
    public float abaikanInputSetelahJeda = 1.2f;
    public float toleransiPutus = 0.2f;
    public int hitunganCountdown = 3;

    [Tooltip("Nyalakan setelah scene MainMenu ada dan terdaftar di Build Settings.")]
    public bool aktifkanMenu = false;

    [Header("Warna bar")]
    public Color warnaLanjut = new Color(0.25f, 0.8f, 0.35f);
    public Color warnaUlang = new Color(0.25f, 0.5f, 0.95f);
    public Color warnaMenu = new Color(0.95f, 0.85f, 0.25f);

    private HandSignUDPReceiver receiver;

    private float waktuTenggangSelesai;
    private float hilangSejak = -1f;

    private float waktuJeda;
    private bool sudahLepas;
    private Aksi aksiDitahan = Aksi.Tidak;
    private float tahanSejak;
    private float putusSejak = -1f;

    private bool countdownBerjalan;
    private bool countdownDariKeyboard;

    void Start()
    {
        receiver = HandSignUDPReceiver.Instance;
        float tenggang = sudahPernahMulai ? masaTenggangAwal : masaTenggangPertama;
        sudahPernahMulai = true;
        waktuTenggangSelesai = Time.unscaledTime + tenggang;
        SembunyikanPanel();
    }

    void Update()
    {
        if (GameManager.Instance == null) return;

        GameManager.StatusGame status = GameManager.Instance.StatusSekarang;
        if (status == GameManager.StatusGame.Bermain)
        {
            UpdateBermain();
        }
        else if (status == GameManager.StatusGame.Jeda)
        {
            UpdateJeda();
        }
    }

    private void UpdateBermain()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            MulaiJeda("Dijeda");
            return;
        }

        if (receiver == null || Time.unscaledTime < waktuTenggangSelesai)
        {
            hilangSejak = -1f;
            return;
        }

        bool keduaTanganAda = receiver.TanganTerlihat(true) && receiver.TanganTerlihat(false);
        if (keduaTanganAda)
        {
            hilangSejak = -1f;
            return;
        }

        if (hilangSejak < 0f) hilangSejak = Time.unscaledTime;

        if (Time.unscaledTime - hilangSejak >= handLostDelay)
        {
            MulaiJeda("Tangan tidak terlihat");
        }
    }

    private void MulaiJeda(string alasan)
    {
        GameManager.Instance.JedaGame();
        if (GameManager.Instance.StatusSekarang != GameManager.StatusGame.Jeda) return;

        AudioManager.Putar(JenisSuara.Jeda);
        if (panelJeda != null) panelJeda.SetActive(true);
        if (teksAlasan != null) teksAlasan.text = alasan;

        ResetInputJeda();
        hilangSejak = -1f;
    }

    private void ResetInputJeda()
    {
        waktuJeda = Time.unscaledTime;
        sudahLepas = false;
        aksiDitahan = Aksi.Tidak;
        putusSejak = -1f;
        if (barProgress != null) barProgress.fillAmount = 0f;
    }

    private void UpdateJeda()
    {
        if (countdownBerjalan) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            MulaiCountdown(true);
            return;
        }
        if (Input.GetKeyDown(KeyCode.R))
        {
            GameManager.Instance.MulaiRunBaru();
            return;
        }

        if (Time.unscaledTime - waktuJeda < abaikanInputSetelahJeda) return;

        Aksi aksi = BacaAksi();

        // Harus dilepas dulu sekali, biar combo yang kebetulan masih dipegang tidak langsung kehitung.
        if (!sudahLepas)
        {
            if (aksi == Aksi.Tidak) sudahLepas = true;
            return;
        }

        PerbaruiAksiDitahan(aksi);

        if (aksiDitahan == Aksi.Tidak)
        {
            if (barProgress != null) barProgress.fillAmount = 0f;
            return;
        }

        float progres = (Time.unscaledTime - tahanSejak) / DurasiTahan(aksiDitahan);
        if (barProgress != null) barProgress.fillAmount = Mathf.Clamp01(progres);

        if (progres >= 1f)
        {
            JalankanAksi(aksiDitahan);
        }
    }

    private void PerbaruiAksiDitahan(Aksi aksi)
    {
        if (aksi == aksiDitahan)
        {
            putusSejak = -1f;
            return;
        }

        // Putus sebentar (gesture berkedip) tidak mereset bar.
        if (aksi == Aksi.Tidak && aksiDitahan != Aksi.Tidak)
        {
            if (putusSejak < 0f) putusSejak = Time.unscaledTime;
            if (Time.unscaledTime - putusSejak <= toleransiPutus) return;
        }

        aksiDitahan = aksi;
        tahanSejak = Time.unscaledTime;
        putusSejak = -1f;

        if (barProgress != null) barProgress.color = WarnaAksi(aksi);
    }

    private Aksi BacaAksi()
    {
        if (receiver == null) return Aksi.Tidak;
        if (!receiver.TanganTerlihat(true) || !receiver.TanganTerlihat(false)) return Aksi.Tidak;

        string kanan = receiver.LastCommandRight;
        string kiri = receiver.LastCommandLeft;

        if (kanan == "rock" && kiri == "rock") return Aksi.Lanjut;
        if (kanan == "peace" && kiri == "peace") return Aksi.Ulang;
        if (aktifkanMenu && kanan == "metal" && kiri == "metal") return Aksi.Menu;
        return Aksi.Tidak;
    }

    private float DurasiTahan(Aksi aksi)
    {
        switch (aksi)
        {
            case Aksi.Lanjut: return tahanLanjut;
            case Aksi.Ulang: return tahanUlang;
            default: return tahanMenu;
        }
    }

    private Color WarnaAksi(Aksi aksi)
    {
        switch (aksi)
        {
            case Aksi.Lanjut: return warnaLanjut;
            case Aksi.Ulang: return warnaUlang;
            default: return warnaMenu;
        }
    }

    private void JalankanAksi(Aksi aksi)
    {
        aksiDitahan = Aksi.Tidak;

        switch (aksi)
        {
            case Aksi.Lanjut:
                MulaiCountdown(false);
                break;
            case Aksi.Ulang:
                GameManager.Instance.MulaiRunBaru();
                break;
            case Aksi.Menu:
                GameManager.Instance.KembaliKeMenu();
                break;
        }
    }

    private void MulaiCountdown(bool dariKeyboard)
    {
        if (countdownBerjalan) return;

        countdownBerjalan = true;
        countdownDariKeyboard = dariKeyboard;
        if (barProgress != null) barProgress.fillAmount = 0f;
        StartCoroutine(UrutanCountdown());
    }

    private bool BolehLanjut()
    {
        return countdownDariKeyboard || BacaAksi() == Aksi.Lanjut;
    }

    private IEnumerator UrutanCountdown()
    {
        if (teksCountdown != null) teksCountdown.gameObject.SetActive(true);

        bool batal = false;
        for (int angka = hitunganCountdown; angka >= 1 && !batal; angka--)
        {
            if (teksCountdown != null) teksCountdown.text = angka.ToString();
            AudioManager.Putar(JenisSuara.Hitung);
            float sisa = 1f;
            while (sisa > 0f)
            {
                if (GameManager.Instance == null) yield break;
                if (!BolehLanjut())
                {
                    batal = true;
                    break;
                }

                sisa -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        if (teksCountdown != null) teksCountdown.gameObject.SetActive(false);
        countdownBerjalan = false;

        if (batal)
        {
            ResetInputJeda();
            yield break;
        }

        SembunyikanPanel();
        waktuTenggangSelesai = Time.unscaledTime + masaTenggangSetelahLanjut;
        hilangSejak = -1f;
        AudioManager.Putar(JenisSuara.Lanjut);
        GameManager.Instance.LanjutkanGame();
    }

    private void SembunyikanPanel()
    {
        if (panelJeda != null) panelJeda.SetActive(false);
        if (teksCountdown != null) teksCountdown.gameObject.SetActive(false);
        if (barProgress != null) barProgress.fillAmount = 0f;
    }
}
using System.Collections;
using TMPro;
using UnityEngine;

public class PesanKamera : MonoBehaviour
{
    [Header("UI")]
    public TMP_Text teks;

    [Header("Pesan")]
    public string pesanMemulai = "Memulai kamera, harap tunggu...";
    public string pesanAktif = "Kamera aktif, tunjukkan tanganmu";
    public string pesanGagal = "Kamera tidak terdeteksi, periksa kameramu";

    [Header("Panel instruksi (kamera tidak terdeteksi)")]
    public GameObject panelInstruksi;
    public TMP_Text teksHitungMundur;
    public float durasiPanel = 60f;
    public string formatHitungMundur = "Instruksi akan ditutup setelah {0} detik";

    [Header("Waktu")]
    public float batasWaktuKamera = 30f;
    public float durasiTampilAktif = 2.5f;
    public float durasiPudar = 1f;

    private static bool sudahPernahTampil;
    private HandSignUDPReceiver receiver;
    private Coroutine hitungMundur;

    void Start()
    {
        if (panelInstruksi != null) panelInstruksi.SetActive(false);

        if (sudahPernahTampil)
        {
            Destroy(gameObject);
            return;
        }
        sudahPernahTampil = true;

        if (teks != null) teks.text = pesanMemulai;
        StartCoroutine(Jalankan());
    }

    private IEnumerator Jalankan()
    {
        float lama = 0f;
        bool gagalTampil = false;

        while (true)
        {
            if (receiver == null) receiver = HandSignUDPReceiver.Instance;
            if (receiver != null && receiver.SudahTerimaPaket) break;

            lama += Time.unscaledDeltaTime;
            if (!gagalTampil && lama > batasWaktuKamera)
            {
                gagalTampil = true;
                if (teks != null) teks.text = pesanGagal;
                hitungMundur = StartCoroutine(TampilkanPanel());
            }

            yield return null;
        }

        if (hitungMundur != null) StopCoroutine(hitungMundur);
        if (panelInstruksi != null) panelInstruksi.SetActive(false);

        if (teks != null) teks.text = pesanAktif;
        yield return new WaitForSecondsRealtime(durasiTampilAktif);
        yield return Pudar();

        Destroy(gameObject);
    }

    private IEnumerator TampilkanPanel()
    {
        if (panelInstruksi == null) yield break;

        panelInstruksi.SetActive(true);

        float sisa = durasiPanel;
        while (sisa > 0f)
        {
            if (teksHitungMundur != null)
            {
                teksHitungMundur.text = string.Format(formatHitungMundur, Mathf.CeilToInt(sisa));
            }

            sisa -= Time.unscaledDeltaTime;
            yield return null;
        }

        panelInstruksi.SetActive(false);
    }

    private IEnumerator Pudar()
    {
        CanvasGroup grup = GetComponent<CanvasGroup>();
        if (grup == null) grup = gameObject.AddComponent<CanvasGroup>();
        float alphaAwal = grup.alpha;

        float waktu = 0f;
        while (waktu < durasiPudar)
        {
            waktu += Time.unscaledDeltaTime;
            grup.alpha = alphaAwal * (1f - Mathf.Clamp01(waktu / Mathf.Max(0.01f, durasiPudar)));
            yield return null;
        }
    }
}
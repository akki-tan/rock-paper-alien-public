using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class IndikatorTangan : MonoBehaviour
{
    [Header("Gambar (kanan di sisi kanan layar, karena kamera mirror)")]
    public Image gambarKanan;
    public Image gambarKiri;

    [Header("Sprite gesture")]
    public Sprite spriteRock;
    public Sprite spritePaper;
    public Sprite spritePeace;
    public Sprite spriteMetal;

    [Header("Warna")]
    public Color warnaTerlihat = Color.white;
    public Color warnaHilang = new Color(1f, 1f, 1f, 0.25f);

    [Header("Mode Game")]
    [Tooltip("Centang di scene Game: indikator hilang sendiri setelah beberapa detik.")]
    public bool hilangPadaWaktunya;
    public float detikSebelumHilang = 18f;

    [Tooltip("Lama memudar")]
    public float durasiPudar = 2f;
    void Start()
    {
        if (hilangPadaWaktunya) StartCoroutine(WaktuSetelah());
    }
    void Update()
    {
        HandSignUDPReceiver receiver = HandSignUDPReceiver.Instance;

        bool kananAda = receiver != null && receiver.TanganTerlihat(true);
        bool kiriAda = receiver != null && receiver.TanganTerlihat(false);
        string gestureKanan = receiver != null ? receiver.LastCommandRight : "none";
        string gestureKiri = receiver != null ? receiver.LastCommandLeft : "none";

        Perbarui(gambarKanan, kananAda, gestureKanan);
        Perbarui(gambarKiri, kiriAda, gestureKiri);
    }

    private void Perbarui(Image gambar, bool terlihat, string gesture)
    {
        if (gambar == null) return;

        Sprite sprite = terlihat ? AmbilSprite(gesture) : null;
        if (sprite != null) gambar.sprite = sprite;

        gambar.color = terlihat ? warnaTerlihat : warnaHilang;
    }

    private Sprite AmbilSprite(string gesture)
    {
        switch (gesture)
        {
            case "rock": return spriteRock;
            case "paper": return spritePaper;
            case "peace": return spritePeace;
            case "metal": return spriteMetal;
            default: return null;
        }
    }

    private IEnumerator WaktuSetelah()
    {
        yield return new WaitForSeconds(detikSebelumHilang);
        yield return EfekFade();

        Destroy(gameObject);   
    }

    private IEnumerator EfekFade()
    {
        enabled = false;

        CanvasGroup grup = GetComponent<CanvasGroup>();
        if (grup == null) grup = gameObject.AddComponent<CanvasGroup>();
        float alphaAwal = grup.alpha;

        float waktu = 0f;
        while (waktu < durasiPudar)
        {
            waktu += Time.deltaTime;
            float p = Mathf.Clamp01(waktu / Mathf.Max(0.01f, durasiPudar));
            grup.alpha = alphaAwal * (1f - p);
            yield return null;
        }
    }
}

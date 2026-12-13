using UnityEngine;

public class EfekTembak : MonoBehaviour
{
    [Header("Animasi")]
    [Tooltip("Frame peluru, urut. Diputar berulang selama terbang.")]
    public Sprite[] daftarFrame;
    public float fps = 12f;

    [Header("Gerak")]
    public float durasi = 0.4f;

    [Tooltip("Peluru alien: kecil lalu membesar. Peluru Player: besar lalu mengecil.")]
    public float skalaAwal = 0.4f;
    public float skalaAkhir = 1.5f;

    [Tooltip("Urutan gambar, dibuat besar supaya selalu di depan.")]
    public int urutanTampil = 10000;

    private SpriteRenderer spriteRenderer;
    private Vector3 posisiAwal;
    private Vector3 posisiTujuan;
    private System.Action saatSampai;
    private float waktu;
    private bool sedangTerbang;
    private Vector3 ukuranAsli;

    void Awake()
    {
        ukuranAsli = transform.localScale;
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) spriteRenderer.sortingOrder = urutanTampil;
    }

    public void Tembak(Vector3 awal, Vector3 tujuan, System.Action selesai)
    {
        posisiAwal = awal;
        posisiTujuan = tujuan;
        saatSampai = selesai;
        waktu = 0f;
        sedangTerbang = true;

        transform.position = awal;
        transform.localScale = ukuranAsli * skalaAwal;
    }

    void Update()
    {
        if (!sedangTerbang) return;

        waktu += Time.deltaTime;
        float progres = Mathf.Clamp01(waktu / Mathf.Max(0.05f, durasi));

        transform.position = Vector3.Lerp(posisiAwal, posisiTujuan, progres);
        transform.localScale = ukuranAsli * Mathf.Lerp(skalaAwal, skalaAkhir, progres);

        if (spriteRenderer != null && daftarFrame != null && daftarFrame.Length > 0)
        {
            int indeks = Mathf.FloorToInt(waktu * fps) % daftarFrame.Length;
            spriteRenderer.sprite = daftarFrame[indeks];
        }

        if (progres >= 1f)
        {
            sedangTerbang = false;

            System.Action aksi = saatSampai;
            saatSampai = null;
            if (aksi != null) aksi();

            Destroy(gameObject);
        }
    }
}

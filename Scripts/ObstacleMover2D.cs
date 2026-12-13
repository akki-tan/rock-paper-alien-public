using UnityEngine;

public class ObstacleMover2D : MonoBehaviour
{
    [Header("Kecepatan")]
    [Tooltip("Kecepatan gerak mendekat di sumbu Z, satuan unit/detik.")]
    public float speed = 6f;

    [Header("Posisi Y (depth illusion)")]
    [Tooltip("Posisi Y pas obstacle baru spawn (jauh, deket horizon).")]
    public float startY = 4f;

    [Tooltip("Posisi Y pas obstacle udah deket banget sama player.")]
    public float targetY = -3f;

    [Header("Posisi & jarak Z")]
    [Tooltip("Posisi Z pas obstacle baru spawn (jauh dari player). Dipakai sebagai basis hitungan progress 0->1.")]
    public float startZ = 25f;

    [Tooltip("Kalau posisi Z sudah lewat ambang ini (sudah kelewat player), obstacle di-destroy otomatis.")]
    public float destroyZ = -10f;

    [Header("Scale (depth illusion)")]
    [Tooltip("Skala obstacle pas baru spawn (jauh, keliatan kecil).")]
    public float minScale = 0.5f;

    [Tooltip("Skala obstacle pas udah deket banget (keliatan besar).")]
    public float maxScale = 1.3f;

    [Header("Tinggi obstacle (buat Lompat/Nunduk)")]
    [Tooltip("Offset tambahan di atas garis tanah (targetY), TERPISAH dari kurva depth. 0 = nempel tanah (harus Lompat buat lewatin). Nilai positif = melayang (harus Nunduk buat lewatin bawahnya) - kalibrasi ke jumpForce/duckHeightMultiplier PlayerController.")]
    public float heightOffset = 0f;

    [Header("Berhenti (khusus alien Special)")]
    public bool berhentiDiZ = false;
    public float zBerhenti = 8f;

    public bool SudahBerhenti { get; private set; }
    private Vector3 ukuranAsli;
    private SpriteRenderer spriteRenderer;
    private bool paksaDepanKarenaKontak = false;

    public void PaksaTampilDiDepan()
    {
        paksaDepanKarenaKontak = true;
    }

    void Start()
    {
        ukuranAsli = transform.localScale;
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        UpdateYPosition();
        HandleScale();
        HandleSortingOrder();
    }

    void Update()
    {
        MoveForward();
        UpdateYPosition();
        HandleScale();
        HandleSortingOrder();
        HandleDestroy();
    }

    private void HandleSortingOrder()
    {
        if (spriteRenderer == null) return;

        if (paksaDepanKarenaKontak)
        {
            spriteRenderer.sortingOrder = 9999; 
            return;
        }

        spriteRenderer.sortingOrder = Mathf.RoundToInt(-transform.position.z * 10f);
    }

    private void MoveForward()
    {
        if (SudahBerhenti) return;

        float kecepatanDipakai = GameManager.Instance != null
            ? GameManager.Instance.KecepatanSekarang
            : speed;

        transform.Translate(Vector3.back * kecepatanDipakai * Time.deltaTime, Space.World);

        if (berhentiDiZ && transform.position.z <= zBerhenti)
        {
            Vector3 posisi = transform.position;
            posisi.z = zBerhenti;
            transform.position = posisi;
            SudahBerhenti = true;
        }
    }

    private float HitungProgress()
    {
        float progress = 1f - (transform.position.z / startZ);
        return Mathf.Max(0f, progress);
    }

    private void UpdateYPosition()
    {
        float progress = HitungProgress();
        float currentY = Mathf.LerpUnclamped(startY, targetY, progress);
        float scaleFactor = Mathf.LerpUnclamped(minScale, maxScale, progress);
        currentY += heightOffset * scaleFactor;
        transform.position = new Vector3(transform.position.x, currentY, transform.position.z);
    }

    private void HandleScale()
    {
        float progress = HitungProgress();
        float scaleFactor = Mathf.LerpUnclamped(minScale, maxScale, progress);
        transform.localScale = ukuranAsli * scaleFactor;
    }

    private void HandleDestroy()
    {
        if (transform.position.z < destroyZ)
        {
            Destroy(gameObject);
        }
    }
}
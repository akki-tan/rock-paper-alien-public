using System.Collections.Generic;
using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("Gerak kiri/kanan (lane)")]
    [Tooltip("Posisi X tiap lane, urutan [kiri, tengah, kanan]. Samakan persis dengan lanePoints di ObstacleSpawner biar lane player align sama titik spawn obstacle.")]
    public float[] laneX = { -6.23f, 0f, 6.23f };

    [Tooltip("Lane awal: 0=kiri, 1=tengah, 2=kanan.")]
    [Range(0, 2)]
    public int currentLane = 1;

    [Header("Lompat")]
    public float jumpForce = 7f;
    public bool isGrounded = true;

    [Header("Nunduk (duck/slide)")]
    [Tooltip("BoxCollider2D utama karakter, dipendekkan sementara pas Nunduk. Kalau dikosongin, Nunduk() cuma nyetel IsDucking tanpa efek fisik.")]
    public BoxCollider2D bodyCollider;

    [Tooltip("Persentase tinggi collider asli dipakai pas nunduk (0.5 = setengah tinggi normal).")]
    [Range(0.1f, 1f)]
    public float duckHeightMultiplier = 0.5f;

    [Tooltip("Kecepatan jatuh instan yang dipaksakan kalau Nunduk() dipicu saat masih di udara - efek 'stomp turun cepat'. Diterapkan sekali saat mulai nunduk.")]
    public float fastFallSpeed = 12f;

    [Header("Animasi")]
    [Tooltip("Animator karakter. Kalau dikosongin, dicari otomatis di GameObject ini atau anak-anaknya. Kalau tetap tidak ada, semua kode animasi dilewati dan game tetap jalan.")]
    public Animator animator;

    [Tooltip("Pengali tambahan untuk parameter WorldSpeed. 1 = ikut persis rasio kecepatan dunia. Kecilkan kalau animasi lari terasa terlalu ngebut di kecepatan maksimal.")]
    public float skalaAnimasiLari = 1f;

    [Tooltip("Berapa detik trigger GeserKiri/GeserKanan dianggap berlaku. Kalau sampai lewat dan belum dipakai Animator (misal lagi nunduk), trigger dibuang biar tidak muncul telat.")]
    public float masaBerlakuTriggerGeser = 0.25f;

    public bool IsDucking { get; private set; } = false;

    private Rigidbody2D rb;
    private Vector2 originalColliderSize;
    private Vector2 originalColliderOffset;

    // Hash nama parameter Animator (lebih efisien daripada kirim string tiap frame).
    private static readonly int HashWorldSpeed = Animator.StringToHash("WorldSpeed");
    private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int HashIsDucking = Animator.StringToHash("IsDucking");
    private static readonly int HashGeserKiri = Animator.StringToHash("GeserKiri");
    private static readonly int HashGeserKanan = Animator.StringToHash("GeserKanan");

    // Daftar parameter yang beneran ada di Animator Controller, dicek sekali
    private readonly HashSet<int> paramAnimator = new HashSet<int>();
    private float resetTriggerGeserPada = -1f;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            Debug.LogWarning("[PlayerController] Tidak ada Rigidbody2D di GameObject ini - Lompat() tidak akan berfungsi.");
        }

        if (bodyCollider != null)
        {
            originalColliderSize = bodyCollider.size;
            originalColliderOffset = bodyCollider.offset;
        }

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            foreach (var p in animator.parameters) paramAnimator.Add(p.nameHash);
            SinkronAnimator();
        }

        UpdatePosisiX();
    }

    void Update()
    {
        SinkronAnimator();

        // Buang trigger geser yang sudah kadaluarsa (belum sempat dipakai Animator).
        if (resetTriggerGeserPada > 0f && Time.time >= resetTriggerGeserPada)
        {
            if (AdaParam(HashGeserKiri)) animator.ResetTrigger(HashGeserKiri);
            if (AdaParam(HashGeserKanan)) animator.ResetTrigger(HashGeserKanan);
            resetTriggerGeserPada = -1f;
        }
    }

    public void GerakKiri()
    {
        int laneSebelum = currentLane;
        currentLane = Mathf.Clamp(currentLane - 1, 0, 2);
        UpdatePosisiX();
        if (currentLane != laneSebelum)
        {
            PicuGeser(HashGeserKiri);
            AudioManager.Putar(JenisSuara.Geser);
        }
    }

    public void GerakKanan()
    {
        int laneSebelum = currentLane;
        currentLane = Mathf.Clamp(currentLane + 1, 0, 2);
        UpdatePosisiX();

        if (currentLane != laneSebelum)
        {
            PicuGeser(HashGeserKanan);
            AudioManager.Putar(JenisSuara.Geser);
        }
    }

    public void Netral()
    {
        //biar diem aja ga gerak kemanapun
    }

    private void UpdatePosisiX()
    {
        if (laneX == null || laneX.Length != 3)
        {
            Debug.LogWarning("[PlayerController] laneX harus diisi persis 3 nilai (kiri, tengah, kanan).");
            return;
        }

        transform.position = new Vector3(laneX[currentLane], transform.position.y, transform.position.z);
    }

    public void Lompat()
    {
        if (!isGrounded || rb == null) return;
        isGrounded = false;
        rb.velocity = new Vector2(rb.velocity.x, 0f);
        rb.AddForce(Vector2.up * jumpForce, ForceMode2D.Impulse);
        AudioManager.Putar(JenisSuara.Lompat);
        SinkronAnimator();
    }

    public void Nunduk()
    {
        IsDucking = true;
        AudioManager.Putar(JenisSuara.Nunduk);

        if (bodyCollider != null)
        {
            float newHeight = originalColliderSize.y * duckHeightMultiplier;
            float heightDiff = originalColliderSize.y - newHeight;
            bodyCollider.size = new Vector2(originalColliderSize.x, newHeight);
            bodyCollider.offset = new Vector2(originalColliderOffset.x, originalColliderOffset.y - heightDiff / 2f);
        }

        if (!isGrounded && rb != null)
        {
            float kecepatanJatuhBaru = Mathf.Min(rb.velocity.y, -fastFallSpeed);
            rb.velocity = new Vector2(rb.velocity.x, kecepatanJatuhBaru);
        }
        SinkronAnimator();
    }

    public void BerdiriLagi()
    {
        IsDucking = false;

        if (bodyCollider != null)
        {
            bodyCollider.size = originalColliderSize;
            bodyCollider.offset = originalColliderOffset;
        }
        SinkronAnimator();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Platform"))
        {
            // Bunyi mendarat cuma kalau sebelumnya memang di udara.
            if (!isGrounded) AudioManager.Putar(JenisSuara.Mendarat);
            isGrounded = true;
            SinkronAnimator();
        }
    }

    private bool AdaParam(int hash)
    {
        return animator != null && paramAnimator.Contains(hash);
    }

    private void SinkronAnimator()
    {
        if (animator == null) return;

        float rasio = GameManager.Instance != null ? GameManager.Instance.RasioKecepatan : 1f;
        if (AdaParam(HashWorldSpeed)) animator.SetFloat(HashWorldSpeed, rasio * skalaAnimasiLari);
        if (AdaParam(HashIsGrounded)) animator.SetBool(HashIsGrounded, isGrounded);
        if (AdaParam(HashIsDucking)) animator.SetBool(HashIsDucking, IsDucking);
    }

    private void PicuGeser(int hashTrigger)
    {
        if (!AdaParam(hashTrigger)) return;

        animator.SetTrigger(hashTrigger);
        resetTriggerGeserPada = Time.time + masaBerlakuTriggerGeser;
    }
}
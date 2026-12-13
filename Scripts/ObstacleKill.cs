using UnityEngine;

public class ObstacleKill : MonoBehaviour
{
    public enum RequiredAvoidance
    {
        None,        
        HarusLompat, 
        HarusNunduk, 
    }

    [Header("Konfigurasi")]
    [Tooltip("Tag GameObject player, dipakai untuk validasi collision/trigger.")]
    public string playerTag = "Player";

    [Tooltip("State apa yang harus aktif di Player pas collide biar LOLOS (gak mati). None = obstacle biasa, harus dihindari geser lane, gak ada pengecualian state.")]
    public RequiredAvoidance requiredAvoidance = RequiredAvoidance.None;
    [Tooltip("Tabrakan baru dihitung kalau Z obstacle sudah segini atau lebih kecil (Player ada di Z 0). Mencegah mati/lolos saat obstacle masih kelihatan jauh.")]
    public float zKontak = 0.5f;

    // Diisi script lain (mis. tutorial) supaya tabrakan tidak langsung game over.
    public System.Action saatKena;
    public System.Action saatLolos;

    private bool sudahSelesai = false;
    private PlayerController player;
    private ObstacleMover2D mover;

    void Start()
    {
        player = FindObjectOfType<PlayerController>();
        mover = GetComponent<ObstacleMover2D>();
        if (player == null && requiredAvoidance != RequiredAvoidance.None)
        {
            Debug.LogWarning("[ObstacleKill] PlayerController tidak ditemukan - requiredAvoidance gak akan pernah kecek, obstacle ini akan selalu membunuh.");
        }
    }

    // Pakai Collision & Trigger biar cocok baik prefab pakai collider
    private void OnCollisionEnter2D(Collision2D collision)
    {
        CekTabrakan(collision.gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        CekTabrakan(other.gameObject);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        CekTabrakan(collision.gameObject);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        CekTabrakan(other.gameObject);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        CekKeluarTrigger(collision.gameObject);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        CekKeluarTrigger(other.gameObject);
    }

    private void CekKeluarTrigger(GameObject other)
    {
        if (!other.CompareTag(playerTag)) return;
        if (requiredAvoidance == RequiredAvoidance.None) return;

        mover?.PaksaTampilDiDepan();
    }

    private void CekTabrakan(GameObject other)
    {
        if (sudahSelesai) return;
        if (!other.CompareTag(playerTag)) return;
        if (transform.position.z > zKontak) return;
        if (player != null)
        {
            Debug.Log($"[ObstacleKill] Tabrakan -> requiredAvoidance={requiredAvoidance}, isGrounded={player.isGrounded}, IsDucking={player.IsDucking}");

            if (requiredAvoidance == RequiredAvoidance.HarusLompat && !player.isGrounded)
            {
                sudahSelesai = true;
                if (mover != null) mover.PaksaTampilDiDepan();
                Debug.Log("[ObstacleKill] Collide tapi Player lagi di udara (Lompat) -> lolos");
                saatLolos?.Invoke();
                return;
            }
            if (requiredAvoidance == RequiredAvoidance.HarusNunduk && player.IsDucking)
            {
                sudahSelesai = true;
                if (mover != null) mover.PaksaTampilDiDepan();
                Debug.Log("[ObstacleKill] Collide tapi Player lagi Nunduk -> lolos");
                saatLolos?.Invoke();
                return;
            }
        }

        sudahSelesai = true;
        AudioManager.Putar(JenisSuara.Tabrak);

        if (saatKena != null)
        {
            saatKena();
            return;
        }

        Debug.Log("Anda mati");

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AkhiriGame();
        }
    }
}
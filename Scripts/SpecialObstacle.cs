using System.Collections;
using UnityEngine;

// Alien Special. Datang dari spawner, berhenti di zBerhenti (diatur di
// ObstacleMover2D), lalu hint dikunci dan timer jalan. Combo cocok = alien kalah,
// timer habis = game over.
public class SpecialObstacle : MonoBehaviour
{
    private enum Tahap { Mendekat, Menunggu, Selesai }

    [Header("Konfigurasi")]
    [Tooltip("Combo harus bertahan segini lama dulu baru dianggap sah (sama seperti executor).")]
    public float comboStableDuration = 0.1f;

    [Tooltip("Lama efek kedip kalau prefab peluru alien belum diisi.")]
    public float durasiEfekTembak = 0.6f;

    [Header("Peluru")]
    [Tooltip("Prefab peluru alien (hijau). Kosong = pakai efek kedip lama.")]
    public EfekTembak peluruAlien;

    [Tooltip("Prefab peluru Player (biru). Kosong = alien langsung hilang.")]
    public EfekTembak peluruPlayer;

    [Tooltip("Titik badan Player relatif ke posisinya. Jadi sasaran peluru alien dan titik awal peluru Player.")]
    public Vector3 offsetTitikPlayer = Vector3.zero;

    private HandSignUDPReceiver receiver;
    private ObstacleMover2D mover;
    private ObstacleSpawner spawner;
    private SpecialComboSO combo;

    private Tahap tahap = Tahap.Mendekat;
    private float sisaWaktu;
    private float totalWaktu;
    private float cocokSejak = -1f;

    void Start()
    {
        receiver = HandSignUDPReceiver.Instance;
        mover = GetComponent<ObstacleMover2D>();

        if (receiver == null)
        {
            Debug.LogWarning("[SpecialObstacle] HandSignUDPReceiver.Instance tidak ditemukan.");
        }

        if (mover == null || !mover.berhentiDiZ)
        {
            Debug.LogWarning("[SpecialObstacle] berhentiDiZ belum dicentang di prefab alien, timer langsung jalan.");
            MulaiMenunggu();
        }
    }

    public void Inisialisasi(SpecialComboSO comboBaru, float durasiTimer, ObstacleSpawner spawnerBaru)
    {
        combo = comboBaru;
        sisaWaktu = durasiTimer;
        totalWaktu = durasiTimer;
        spawner = spawnerBaru;
    }

    void Update()
    {
        if (tahap == Tahap.Selesai) return;

        if (GameManager.Instance != null &&
            GameManager.Instance.StatusSekarang != GameManager.StatusGame.Bermain)
        {
            cocokSejak = -1f;
            return;
        }

        if (tahap == Tahap.Mendekat)
        {
            if (mover.SudahBerhenti) MulaiMenunggu();
            return;
        }

        sisaWaktu -= Time.deltaTime;
        CekCombo();

        if (tahap != Tahap.Menunggu) return;

        if (GameUI.Instance != null)
        {
            GameUI.Instance.UpdateBarTimer(sisaWaktu, totalWaktu);
        }

        if (sisaWaktu <= 0f)
        {
            StartCoroutine(Menembak());
        }
    }

    private void MulaiMenunggu()
    {
        tahap = Tahap.Menunggu;
        AudioManager.Putar(JenisSuara.HintKunci);

        if (GameUI.Instance != null)
        {
            GameUI.Instance.KunciHint(combo);
        }
    }

    private void CekCombo()
    {
        if (receiver == null || combo == null) return;

        bool keduaTangan = receiver.TanganTerlihat(true) && receiver.TanganTerlihat(false);
        bool cocok = keduaTangan
            && receiver.LastCommandRight == combo.rightGesture
            && receiver.LastCommandLeft == combo.leftGesture;

        if (!cocok)
        {
            cocokSejak = -1f;
            return;
        }

        if (cocokSejak < 0f) cocokSejak = Time.unscaledTime;

        if (Time.unscaledTime - cocokSejak >= comboStableDuration)
        {
            Berhasil();
        }
    }

    private void Berhasil()
    {
        tahap = Tahap.Selesai;
        Debug.Log($"[SpecialObstacle] Alien kalah ({combo.rightGesture}+{combo.leftGesture})");
        AudioManager.Putar(JenisSuara.Berhasil);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.TambahAlienDikalahkan();
        }

        StartCoroutine(Dikalahkan());
    }

    private IEnumerator Dikalahkan()
    {
        PlayerController player = FindObjectOfType<PlayerController>();
        if (peluruPlayer != null && player != null)
        {
            AudioManager.Putar(JenisSuara.TembakAlien);
            yield return TerbangkanPeluru(peluruPlayer, TitikPlayer(player), transform.position);
        }

        AudioManager.Putar(JenisSuara.AlienKalah);

        if (spawner != null)
        {
            spawner.LaporSpecialSelesai();
        }

        Destroy(gameObject);
    }

    private IEnumerator Menembak()
    {
        tahap = Tahap.Selesai;
        Debug.Log("[SpecialObstacle] Timer habis, alien menembak");
        AudioManager.Putar(JenisSuara.TembakPlayer);

        // Mover dimatikan, kalau tidak scale-nya ditimpa lagi tiap frame.
        if (mover != null) mover.enabled = false;

        PlayerController player = FindObjectOfType<PlayerController>();
        if (peluruAlien != null && player != null)
        {
            yield return TerbangkanPeluru(peluruAlien, transform.position, TitikPlayer(player));
        }
        else
        {
            yield return EfekKedip();
        }

        AudioManager.Putar(JenisSuara.Tabrak);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AkhiriGame();
        }
    }

    private IEnumerator TerbangkanPeluru(EfekTembak prefab, Vector3 awal, Vector3 tujuan)
    {
        bool sampai = false;
        EfekTembak peluru = Instantiate(prefab);
        peluru.Tembak(awal, tujuan, () => sampai = true);

        while (!sampai) yield return null;
    }

    private Vector3 TitikPlayer(PlayerController player)
    {
        return player.transform.position + offsetTitikPlayer;
    }

    private IEnumerator EfekKedip()
    {
        SpriteRenderer sprite = GetComponentInChildren<SpriteRenderer>();
        Vector3 ukuranAwal = transform.localScale;
        float waktu = 0f;

        while (waktu < durasiEfekTembak)
        {
            waktu += Time.unscaledDeltaTime;
            float progres = Mathf.Clamp01(waktu / durasiEfekTembak);

            if (sprite != null) sprite.enabled = Mathf.FloorToInt(progres * 8f) % 2 == 0;
            transform.localScale = ukuranAwal * (1f - progres);
            yield return null;
        }
    }

    void OnDestroy()
    {
        if (tahap == Tahap.Selesai) return;
        if (GameManager.Instance != null &&
            GameManager.Instance.StatusSekarang != GameManager.StatusGame.Bermain) return;

        if (spawner != null)
        {
            spawner.LaporSpecialSelesai();
        }
    }
}
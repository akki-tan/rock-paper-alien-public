using UnityEngine;
using System.Collections;

[System.Serializable]
public class ObstaclePrefabEntry
{
    public GameObject prefab;

    [Tooltip("Diteruskan ke ObstacleMover2D.heightOffset pas spawn - 0 = nempel tanah (harus Lompat), positif = melayang (harus Nunduk).")]
    public float yOffset = -1.72f;

    [Tooltip("Bobot peluang dipilih, relatif terhadap entri lain (bukan persen).")]
    public float bobot = 1f;

    [Range(0f, 1f)]
    [Tooltip("Peluang obstacle ini spawn di lane Player saat itu. 0 = lane acak, 1 = selalu di lane Player.")]
    public float peluangMenargetLanePlayer = 0.3f;

    [Tooltip("Jeda tambahan (detik) sebelum obstacle berikutnya, mis. setelah roket.")]
    public float jedaTambahanSesudah = 0f;

    [Tooltip("Kalau > 0, tanda seru muncul segini lama (detik) sebelum obstacle ini spawn. 0 = tanpa peringatan.")]
    public float durasiPeringatan = 0f;
}

public class ObstacleSpawner : MonoBehaviour
{
    public enum Fase { Spawning, MenungguBersih, Pengumuman, SpecialAktif }

    [Header("Prefab")]
    [Tooltip("Prefab obstacle Normal (wajib ada ObstacleTracker).")]
    public ObstaclePrefabEntry[] normalPrefabs;

    [Tooltip("Daftar prefab alien Special (tiap prefab sudah ada SpecialObstacle). Dipilih acak, tidak sama dua kali berturut-turut. Yang dipakai cuma Prefab dan Y Offset.")]
    public ObstaclePrefabEntry[] daftarAlien;

    [Header("Referensi")]
    [Tooltip("Dipakai buat tahu lane Player saat ini (obstacle yang menarget lane).")]
    public PlayerController player;

    [Header("Titik spawn")]
    [Tooltip("3 titik lane berurutan [kiri, tengah, kanan], sama dengan laneX di PlayerController.")]
    public Transform[] lanePoints;

    [Tooltip("Titik spawn khusus Special (biasanya lane tengah).")]
    public Transform specialSpawnPoint;

    [Header("Spawn Normal")]
    [Tooltip("Jarak antar obstacle di sumbu Z. Interval = jarak / kecepatan.")]
    public float jarakAntarObstacle = 17f;

    [Tooltip("Batas bawah interval (detik), supaya tidak terlalu rapat saat speed tinggi.")]
    public float minInterval = 0.6f;

    [Tooltip("Kalau > 0, jumlah obstacle per siklus dipakai langsung (buat tes). 0 = diundi dari speed.")]
    public int jumlahSpawnPerSiklus = 0;

    [Tooltip("Durasi siklus Normal yang dituju (detik), dipakai buat menghitung N.")]
    public float durasiSiklusTarget = 20f;

    [Tooltip("N diacak +/- segini.")]
    public int variasiN = 1;

    [Tooltip("N awal di menit pertama.")]
    public int nAwal = 4;

    [Tooltip("Tambahan N tiap 1 menit bermain.")]
    public float tambahNPerMenit = 2f;

    [Tooltip("Batas atas N, berapa pun lamanya bermain.")]
    public int nMaks = 10;

    [Tooltip("Jeda sebelum spawn pertama tiap siklus baru.")]
    public float jedaAwalSiklus = 1.5f;

    [Tooltip("Dipakai kalau GameManager tidak ada.")]
    public float kecepatanCadangan = 6f;

    [Header("Special")]
    public float durasiPengumuman = 2f;

    [Header("Alien (timer dan combo)")]
    public SpecialComboSO[] daftarCombo;
    public float timerAwal = 6f;
    public float kurangTimerPerAlien = 0.25f;
    public float timerMinimum = 3f;

    public Fase FaseSekarang { get; private set; }

    private int sisaSpawn;
    private int jumlahAktif;
    private int peringatanTertunda;
    private float waktuSpawnBerikutnya;
    private float waktuPengumumanSelesai;
    private SpecialComboSO comboSekarang;
    private SpecialComboSO comboTerakhir;
    private ObstaclePrefabEntry alienTerakhir;

    void Start()
    {
        MulaiSiklusBaru();
    }

    void Update()
    {
        if (GameManager.Instance != null &&
            GameManager.Instance.StatusSekarang != GameManager.StatusGame.Bermain) return;

        switch (FaseSekarang)
        {
            case Fase.Spawning:
                UpdateSpawning();
                break;
            case Fase.MenungguBersih:
                UpdateMenungguBersih();
                break;
            case Fase.Pengumuman:
                UpdatePengumuman();
                break;
        }
    }

    public void LaporHilang()
    {
        jumlahAktif = Mathf.Max(0, jumlahAktif - 1);
    }

    public void LaporSpecialSelesai()
    {
        if (FaseSekarang != Fase.SpecialAktif) return;

        if (ModeManager.Instance != null)
        {
            ModeManager.Instance.KembaliModeNormal();
        }
        MulaiSiklusBaru();
    }

    private void MulaiSiklusBaru()
    {
        sisaSpawn = HitungJumlahSpawn();
        waktuSpawnBerikutnya = Time.time + jedaAwalSiklus;

        if (GameUI.Instance != null)
        {
            GameUI.Instance.SembunyikanHint();
        }

        Debug.Log($"[ObstacleSpawner] Siklus baru, N = {sisaSpawn}");
        PindahFase(Fase.Spawning);
    }

    private void PindahFase(Fase faseBaru)
    {
        FaseSekarang = faseBaru;
        Debug.Log($"[ObstacleSpawner] Fase -> {faseBaru}");
    }

    private float AmbilKecepatan()
    {
        return GameManager.Instance != null
            ? GameManager.Instance.KecepatanSekarang
            : kecepatanCadangan;
    }

    private int HitungJumlahSpawn()
    {
        if (jumlahSpawnPerSiklus > 0) return jumlahSpawnPerSiklus;

        float menit = GameManager.Instance != null ? GameManager.Instance.WaktuBermain / 60f : 0f;
        int dasar = nAwal + Mathf.FloorToInt(menit * tambahNPerMenit);
        int variasi = Random.Range(-variasiN, variasiN + 1);

        return Mathf.Clamp(dasar + variasi, 2, nMaks);
    }

    private float HitungInterval()
    {
        return Mathf.Max(minInterval, jarakAntarObstacle / Mathf.Max(0.1f, AmbilKecepatan()));
    }

    private void UpdateSpawning()
    {
        if (sisaSpawn <= 0)
        {
            PindahFase(Fase.MenungguBersih);
            return;
        }

        if (Time.time < waktuSpawnBerikutnya) return;

        ObstaclePrefabEntry entriMuncul = SpawnNormal();
        if (entriMuncul != null)
        {
            sisaSpawn--;
            waktuSpawnBerikutnya = Time.time + HitungInterval() + entriMuncul.jedaTambahanSesudah;
        }
        else
        {
            // Spawn gagal (setting Inspector kurang), coba lagi 1 detik lagi biar log tidak spam.
            waktuSpawnBerikutnya = Time.time + 1f;
        }
    }

    private void UpdateMenungguBersih()
    {
        if (jumlahAktif > 0 || peringatanTertunda > 0) return;

        if (ModeManager.Instance != null)
        {
            ModeManager.Instance.MasukModeSpecial();
        }

        // Combo diundi di sini supaya hint bisa dikocok sejak pengumuman.
        comboSekarang = UndiCombo();

        int nomorAlien = GameManager.Instance != null ? GameManager.Instance.AlienDikalahkan + 1 : 1;
        if (GameUI.Instance != null)
        {
            GameUI.Instance.TampilkanPengumuman(nomorAlien);
            GameUI.Instance.MulaiKocokHint();
        }
        AudioManager.Putar(JenisSuara.AlienMuncul);

        waktuPengumumanSelesai = Time.time + durasiPengumuman;
        PindahFase(Fase.Pengumuman);
    }

    private void UpdatePengumuman()
    {
        if (Time.time < waktuPengumumanSelesai) return;

        SpawnSpecial();
    }

    private ObstaclePrefabEntry SpawnNormal()
    {
        if (lanePoints == null || lanePoints.Length == 0)
        {
            Debug.LogWarning("[ObstacleSpawner] lanePoints kosong.");
            return null;
        }

        ObstaclePrefabEntry entri = PilihEntriBerbobot();
        if (entri == null || entri.prefab == null)
        {
            Debug.LogWarning("[ObstacleSpawner] normalPrefabs kosong atau tidak ada entri yang valid.");
            return null;
        }

        bool menargetPlayer = player != null && Random.value < entri.peluangMenargetLanePlayer;
        int laneAcak = Random.Range(0, lanePoints.Length);

        if (entri.durasiPeringatan > 0f)
        {
            StartCoroutine(SpawnSetelahPeringatan(entri, menargetPlayer, laneAcak));
        }
        else
        {
            int lane = menargetPlayer ? LanePlayer() : laneAcak;
            SpawnDiLane(entri, lane);
        }

        return entri;
    }

    private int LanePlayer()
    {
        return Mathf.Clamp(player.currentLane, 0, lanePoints.Length - 1);
    }

    private IEnumerator SpawnSetelahPeringatan(ObstaclePrefabEntry entri, bool menargetPlayer, int laneAcak)
    {
        peringatanTertunda++;

        float sisa = entri.durasiPeringatan;
        int lane = menargetPlayer ? LanePlayer() : laneAcak;

        while (sisa > 0f)
        {
            // Tanda seru mengikuti lane Player sampai detik terakhir, baru terkunci (gajadi dipake).
            if (menargetPlayer) lane = LanePlayer();

            if (GameUI.Instance != null) GameUI.Instance.TampilkanPeringatan(lane);

            sisa -= Time.deltaTime;
            yield return null;
        }

        if (GameUI.Instance != null) GameUI.Instance.SembunyikanPeringatan();

        SpawnDiLane(entri, lane);
        peringatanTertunda--;
    }

    private void SpawnDiLane(ObstaclePrefabEntry entri, int lane)
    {
        Transform titik = lanePoints[lane];
        if (titik == null) return;

        GameObject obstacleBaru = Instantiate(entri.prefab, titik.position, titik.rotation);

        ObstacleMover2D mover = obstacleBaru.GetComponent<ObstacleMover2D>();
        if (mover != null)
        {
            mover.heightOffset = entri.yOffset;
        }

        // Cuma yang punya Tracker yang dihitung, kalau tidak jumlahAktif bisa nyangkut di atas 0.
        ObstacleTracker tracker = obstacleBaru.GetComponent<ObstacleTracker>();
        if (tracker != null)
        {
            tracker.spawner = this;
            jumlahAktif++;
        }
        else
        {
            Debug.LogWarning($"[ObstacleSpawner] Prefab {entri.prefab.name} tidak punya ObstacleTracker, tidak dihitung.");
        }
    }

    private ObstaclePrefabEntry PilihEntriBerbobot()
    {
        if (normalPrefabs == null || normalPrefabs.Length == 0) return null;

        float total = 0f;
        ObstaclePrefabEntry pertamaValid = null;

        foreach (ObstaclePrefabEntry entri in normalPrefabs)
        {
            if (entri == null || entri.prefab == null) continue;
            if (pertamaValid == null) pertamaValid = entri;
            total += Mathf.Max(0f, entri.bobot);
        }

        if (total <= 0f) return pertamaValid;

        float undian = Random.value * total;
        foreach (ObstaclePrefabEntry entri in normalPrefabs)
        {
            if (entri == null || entri.prefab == null) continue;

            undian -= Mathf.Max(0f, entri.bobot);
            if (undian <= 0f) return entri;
        }

        return pertamaValid;
    }

    private void SpawnSpecial()
    {
        PindahFase(Fase.SpecialAktif);

        ObstaclePrefabEntry entriAlien = PilihAlien();
        bool bisaSpawn = specialSpawnPoint != null && entriAlien != null;
        SpecialComboSO comboTerpilih = comboSekarang;

        if (!bisaSpawn || comboTerpilih == null)
        {
            Debug.LogWarning("[ObstacleSpawner] daftarAlien, specialSpawnPoint, atau daftarCombo belum diisi, siklus dilanjut tanpa Special.");
            LaporSpecialSelesai();
            return;
        }

        GameObject alien = Instantiate(entriAlien.prefab, specialSpawnPoint.position, specialSpawnPoint.rotation);

        ObstacleMover2D mover = alien.GetComponent<ObstacleMover2D>();
        if (mover != null)
        {
            mover.heightOffset = entriAlien.yOffset;
        }
        SpecialObstacle special = alien.GetComponent<SpecialObstacle>();
        if (special != null)
        {
            special.Inisialisasi(comboTerpilih, HitungDurasiTimer(), this);
        }
        else
        {
            Debug.LogWarning("[ObstacleSpawner] Prefab Special tidak punya SpecialObstacle.");
        }
    }

    private ObstaclePrefabEntry PilihAlien()
    {
        if (daftarAlien == null || daftarAlien.Length == 0) return null;

        ObstaclePrefabEntry terpilih = null;
        for (int percobaan = 0; percobaan < 10; percobaan++)
        {
            ObstaclePrefabEntry kandidat = daftarAlien[Random.Range(0, daftarAlien.Length)];
            if (kandidat == null || kandidat.prefab == null) continue;

            terpilih = kandidat;
            if (kandidat != alienTerakhir) break;
        }

        alienTerakhir = terpilih;
        return terpilih;
    }

    private SpecialComboSO UndiCombo()
    {
        if (daftarCombo == null || daftarCombo.Length == 0) return null;

        SpecialComboSO terpilih = daftarCombo[Random.Range(0, daftarCombo.Length)];

        // Jangan combo yang sama dua kali berturut-turut.
        while (daftarCombo.Length > 1 && terpilih == comboTerakhir)
        {
            terpilih = daftarCombo[Random.Range(0, daftarCombo.Length)];
        }

        comboTerakhir = terpilih;
        return terpilih;
    }

    private float HitungDurasiTimer()
    {
        int alienDikalahkan = GameManager.Instance != null ? GameManager.Instance.AlienDikalahkan : 0;
        return Mathf.Max(timerMinimum, timerAwal - kurangTimerPerAlien * alienDikalahkan);
    }
}
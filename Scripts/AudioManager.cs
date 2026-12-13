using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum JenisSuara
{
    KlikPilih, Geser, Lompat, Mendarat, Nunduk,
    AlienMuncul, HintKunci, AlienKalah, TembakAlien, TembakPlayer, Tabrak,
    Berhasil, Gagal, Jeda, Lanjut,
    KocokHint, Hitung
}

[System.Serializable]
public class EntriSuara
{
    public JenisSuara jenis;

    [Tooltip("Boleh lebih dari satu klip, dipilih acak biar tidak monoton.")]
    public AudioClip[] daftarKlip;

    [Range(0f, 1f)]
    public float volume = 1f;
}

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Musik")]
    public AudioClip musikMenu;
    [Tooltip("Kosong = pakai musikMenu.")]
    public AudioClip musikTutorial;
    [Tooltip("Playlist musik game: diputar berurutan, habis lagu terakhir kembali ke lagu pertama. Isi 1 lagu = diulang terus. Jangan ada slot kosong.")]
    public AudioClip[] musikGame;
    [Tooltip("Cuma diputar sekali, tidak berulang.")]
    public AudioClip musikGameOver;

    [Header("Nama scene")]
    public string namaSceneGame = "Game";
    public string namaSceneGameOver = "GameOver";
    public string namaSceneTutorial = "Tutorial";

    [Header("Volume")]
    [Range(0f, 1f)] public float volumeMusik = 0.5f;
    [Range(0f, 1f)] public float volumeSfx = 1f;
    [Range(0f, 1f)] public float pengaliSaatJeda = 0.35f;
    public float durasiFade = 0.6f;

    [Header("Efek suara")]
    public EntriSuara[] daftarSuara;

    private AudioSource sumberMusik;
    private AudioSource sumberSfx;
    private AudioSource sumberLoop;
    private bool loopAktif;
    private readonly Dictionary<JenisSuara, EntriSuara> kamusSuara = new Dictionary<JenisSuara, EntriSuara>();
    private AudioClip musikTujuan;
    private AudioClip[] playlistAktif;
    private int indeksLagu;
    private bool sedangPindah;
    private Coroutine pindahan;
    private float volumeFade = 1f;
    private float pengaliJeda = 1f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        sumberMusik = gameObject.AddComponent<AudioSource>();
        sumberMusik.playOnAwake = false;
        sumberMusik.loop = true;

        sumberSfx = gameObject.AddComponent<AudioSource>();
        sumberSfx.playOnAwake = false;

        // Khusus suara yang diulang selama sesuatu berlangsung (mis. kocok hint).
        sumberLoop = gameObject.AddComponent<AudioSource>();
        sumberLoop.playOnAwake = false;
        sumberLoop.loop = true;

        foreach (EntriSuara entri in daftarSuara)
        {
            if (entri != null) kamusSuara[entri.jenis] = entri;
        }

        SceneManager.sceneLoaded += SaatSceneDimuat;
    }

    void Start()
    {
        if (Instance != this) return;
        AturMusik(SceneManager.GetActiveScene().name);
    }

    void OnDestroy()
    {
        if (Instance != this) return;

        SceneManager.sceneLoaded -= SaatSceneDimuat;
        Instance = null;
    }

    void Update()
    {
        if (Instance != this) return;

        bool jeda = GameManager.Instance != null &&
                    GameManager.Instance.StatusSekarang == GameManager.StatusGame.Jeda;
        pengaliJeda = Mathf.MoveTowards(pengaliJeda, jeda ? pengaliSaatJeda : 1f, Time.unscaledDeltaTime * 3f);

        sumberMusik.volume = volumeMusik * volumeFade * pengaliJeda;

        CekLaguBerikutnya();

        // Saat game dijeda, suara loop ikut berhenti sementara.
        if (loopAktif)
        {
            if (jeda && sumberLoop.isPlaying) sumberLoop.Pause();
            else if (!jeda && !sumberLoop.isPlaying) sumberLoop.UnPause();
        }
    }

    // Playlist lebih dari 1 lagu: begitu lagu selesai, lanjut ke lagu berikutnya.
    private void CekLaguBerikutnya()
    {
        if (playlistAktif == null || playlistAktif.Length < 2) return;
        if (sedangPindah || AudioListener.pause) return;
        if (sumberMusik.clip == null || sumberMusik.isPlaying) return;

        for (int i = 0; i < playlistAktif.Length; i++)
        {
            indeksLagu = (indeksLagu + 1) % playlistAktif.Length;
            if (playlistAktif[indeksLagu] == null) continue;

            pindahan = StartCoroutine(PindahMusik(playlistAktif[indeksLagu], false));
            return;
        }
    }

    public static void Putar(JenisSuara jenis)
    {
        if (Instance != null) Instance.Mainkan(jenis);
    }

    public void Mainkan(JenisSuara jenis)
    {
        if (!kamusSuara.TryGetValue(jenis, out EntriSuara entri)) return;
        if (entri.daftarKlip == null || entri.daftarKlip.Length == 0) return;

        AudioClip klip = entri.daftarKlip[Random.Range(0, entri.daftarKlip.Length)];
        if (klip == null) return;

        sumberSfx.PlayOneShot(klip, entri.volume * volumeSfx);
    }

    // Putar suara berulang terus sampai BerhentiLoop dipanggil.
    public static void MulaiLoop(JenisSuara jenis)
    {
        if (Instance != null) Instance.MulaiLoopInternal(jenis);
    }

    public static void BerhentiLoop()
    {
        if (Instance != null) Instance.BerhentiLoopInternal();
    }

    private void MulaiLoopInternal(JenisSuara jenis)
    {
        BerhentiLoopInternal();

        if (!kamusSuara.TryGetValue(jenis, out EntriSuara entri)) return;
        if (entri.daftarKlip == null || entri.daftarKlip.Length == 0) return;

        AudioClip klip = entri.daftarKlip[Random.Range(0, entri.daftarKlip.Length)];
        if (klip == null) return;

        sumberLoop.clip = klip;
        sumberLoop.volume = entri.volume * volumeSfx;
        sumberLoop.Play();
        loopAktif = true;
    }

    private void BerhentiLoopInternal()
    {
        loopAktif = false;
        sumberLoop.Stop();
    }

    private void SaatSceneDimuat(Scene scene, LoadSceneMode mode)
    {
        BerhentiLoopInternal();
        AturMusik(scene.name);
    }

    private void AturMusik(string namaScene)
    {
        AudioClip[] daftar = new AudioClip[] { musikMenu };
        bool ulang = true;

        if (namaScene == namaSceneGame)
        {
            daftar = musikGame;
        }
        else if (namaScene == namaSceneGameOver)
        {
            daftar = new AudioClip[] { musikGameOver };
            ulang = false;
        }
        else if (namaScene == namaSceneTutorial && musikTutorial != null)
        {
            daftar = new AudioClip[] { musikTutorial };
        }

        AudioClip pertama = (daftar != null && daftar.Length > 0) ? daftar[0] : null;

        // Musik yang sama tidak diulang dari awal 
        if (pertama == musikTujuan) return;
        musikTujuan = pertama;
        playlistAktif = daftar;
        indeksLagu = 0;

        // Satu lagu: loop biasa. Banyak lagu: tidak loop, pindah lewat CekLaguBerikutnya.
        bool loopKlip = ulang && (daftar == null || daftar.Length < 2);

        if (pindahan != null) StopCoroutine(pindahan);
        pindahan = StartCoroutine(PindahMusik(pertama, loopKlip));
    }

    private IEnumerator PindahMusik(AudioClip tujuan, bool ulang)
    {
        sedangPindah = true;
        float langkah = Time.unscaledDeltaTime / Mathf.Max(0.05f, durasiFade);

        while (volumeFade > 0f && sumberMusik.isPlaying)
        {
            volumeFade = Mathf.MoveTowards(volumeFade, 0f, Time.unscaledDeltaTime / Mathf.Max(0.05f, durasiFade));
            yield return null;
        }

        sumberMusik.Stop();
        sumberMusik.clip = tujuan;
        sumberMusik.loop = ulang;
        if (tujuan != null) sumberMusik.Play();

        while (volumeFade < 1f)
        {
            volumeFade = Mathf.MoveTowards(volumeFade, 1f, Time.unscaledDeltaTime / Mathf.Max(0.05f, durasiFade));
            yield return null;
        }

        pindahan = null;
        sedangPindah = false;
    }
}

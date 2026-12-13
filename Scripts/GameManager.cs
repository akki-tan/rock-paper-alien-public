using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum StatusGame { Menu, Bermain, Jeda, GameOver }

    [Header("Nama Scene (harus sama dengan di Build Settings)")]
    public string namaSceneMenu = "MainMenu";
    public string namaSceneGame = "Game";
    public string namaSceneGameOver = "GameOver";
    public string namaSceneTutorial = "Tutorial";

    [Header("Kecepatan")]
    public float kecepatanDasar = 6f;
    public float kecepatanMaks = 14f;
    public float tambahanKecepatanPerDetik = 0.05f;

    public StatusGame StatusSekarang { get; private set; } = StatusGame.Menu;
    public float KecepatanSekarang { get; private set; }
    public float WaktuBermain { get; private set; }
    public int AlienDikalahkan { get; private set; }
    public int ObstacleTerlewati { get; private set; }
    public bool KecepatanTetap { get; private set; }
    public float RasioKecepatan => kecepatanDasar > 0f ? KecepatanSekarang / kecepatanDasar : 1f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        KecepatanSekarang = kecepatanDasar;

        // Kalau dijalankan langsung dari scene Game (tes di Editor), langsung main.
        string namaSekarang = SceneManager.GetActiveScene().name;
        if (namaSekarang == namaSceneGame || namaSekarang == namaSceneTutorial)
        {
            StatusSekarang = StatusGame.Bermain;
            KecepatanTetap = namaSekarang == namaSceneTutorial;
        }
    }

    void Update()
    {
        if (StatusSekarang != StatusGame.Bermain) return;

        WaktuBermain += Time.deltaTime;
        if (KecepatanTetap) return;

        KecepatanSekarang = Mathf.Min(kecepatanMaks, kecepatanDasar + tambahanKecepatanPerDetik * WaktuBermain);
    }

    public void MulaiRunBaru()
    {
        WaktuBermain = 0f;
        AlienDikalahkan = 0;
        ObstacleTerlewati = 0;
        KecepatanSekarang = kecepatanDasar;
        Time.timeScale = 1f;
        KecepatanTetap = false;
        StatusSekarang = StatusGame.Bermain;
        SceneManager.LoadScene(namaSceneGame);
    }

    public bool MulaiTutorial()
    {
        if (!Application.CanStreamedLevelBeLoaded(namaSceneTutorial))
        {
            Debug.LogWarning($"[GameManager] Scene '{namaSceneTutorial}' belum ada di Build Settings.");
            return false;
        }

        WaktuBermain = 0f;
        AlienDikalahkan = 0;
        ObstacleTerlewati = 0;
        KecepatanSekarang = kecepatanDasar;
        Time.timeScale = 1f;
        KecepatanTetap = true;
        StatusSekarang = StatusGame.Bermain;
        SceneManager.LoadScene(namaSceneTutorial);
        return true;
    }

    public void AkhiriGame()
    {
        if (StatusSekarang != StatusGame.Bermain) return;

        StatusSekarang = StatusGame.GameOver;
        Time.timeScale = 1f;
        SceneManager.LoadScene(namaSceneGameOver);
    }

    public void JedaGame()
    {
        if (StatusSekarang != StatusGame.Bermain) return;

        StatusSekarang = StatusGame.Jeda;
        Time.timeScale = 0f;
    }

    public void LanjutkanGame()
    {
        if (StatusSekarang != StatusGame.Jeda) return;

        Time.timeScale = 1f;
        StatusSekarang = StatusGame.Bermain;
    }

    public void KembaliKeMenu()
    {
        Time.timeScale = 1f;
        KecepatanTetap = false;
        StatusSekarang = StatusGame.Menu;
        SceneManager.LoadScene(namaSceneMenu);
    }

    public void TambahAlienDikalahkan()
    {
        AlienDikalahkan++;
    }
    public void TambahObstacleTerlewati()
    {
        if (StatusSekarang != StatusGame.Bermain) return;
        ObstacleTerlewati++;
    }
}
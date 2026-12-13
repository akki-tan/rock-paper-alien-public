using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Menjalankan program Python (exe hasil PyInstaller) di latar belakang dan
// mematikannya saat game ditutup. Persisten dan singleton, taruh di GameObject
// ROOT scene MainMenu (bersama GameManager dan AudioManager).
public class PythonLauncher : MonoBehaviour
{
    public static PythonLauncher Instance { get; private set; }

    [Header("Lokasi exe (relatif ke folder game)")]
    public string pathExe = "Python/HandSignInference/HandSignInference.exe";

    [Header("Pengaturan")]
    [Tooltip("Di Editor biasanya Python dijalankan manual (pakai jendela debug), jadi dimatikan supaya tidak dobel.")]
    public bool jalankanDiEditor = false;
    public bool mulaiOtomatis = true;
    public string argumen = "--no-debug";

    private Process proses;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        if (Instance != this) return;
        if (mulaiOtomatis) Jalankan();
    }

    public void Jalankan()
    {
        if (ProsesMasihHidup()) return;

        if (Application.isEditor && !jalankanDiEditor)
        {
            Debug.Log("[PythonLauncher] Di Editor, Python tidak dijalankan otomatis (jalankan manual).");
            return;
        }

        string folderGame = Directory.GetParent(Application.dataPath).FullName;
        string lokasiExe = Path.GetFullPath(Path.Combine(folderGame, pathExe));

        if (!File.Exists(lokasiExe))
        {
            Debug.LogWarning($"[PythonLauncher] Exe tidak ditemukan: {lokasiExe}");
            return;
        }

        ProcessStartInfo info = new ProcessStartInfo
        {
            FileName = lokasiExe,
            Arguments = $"{argumen} --parent-pid {Process.GetCurrentProcess().Id}",
            WorkingDirectory = Path.GetDirectoryName(lokasiExe),
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        try
        {
            proses = Process.Start(info);
            Debug.Log($"[PythonLauncher] Python dijalankan: {lokasiExe}");
        }
        catch (System.Exception kesalahan)
        {
            Debug.LogWarning($"[PythonLauncher] Gagal menjalankan Python: {kesalahan.Message}");
        }
    }

    public void Hentikan()
    {
        if (!ProsesMasihHidup()) return;

        try
        {
            proses.Kill();
            Debug.Log("[PythonLauncher] Python dihentikan.");
        }
        catch (System.Exception kesalahan)
        {
            Debug.LogWarning($"[PythonLauncher] Gagal menghentikan Python: {kesalahan.Message}");
        }
    }

    private bool ProsesMasihHidup()
    {
        try
        {
            return proses != null && !proses.HasExited;
        }
        catch (System.InvalidOperationException)
        {
            return false;
        }
    }

    void OnApplicationQuit()
    {
        if (Instance == this) Hentikan();
    }

    void OnDestroy()
    {
        if (Instance != this) return;

        Hentikan();
        Instance = null;
    }
}

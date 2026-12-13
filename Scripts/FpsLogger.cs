using System.IO;
using UnityEngine;
public class FpsLogger : MonoBehaviour
{
    [Header("Konfigurasi")]
    [Tooltip("Prefix nama file CSV (timestamp otomatis ditambahin di belakang), disimpan di Application.persistentDataPath.")]
    public string fileName = "fpslogunity";
    public static FpsLogger Instance{get; private set;}
    [Tooltip("Seberapa sering baris rata-rata ditulis ke CSV, dalam detik. Samakan dengan FPSLOGINTERVAL di skrip Python biar granularitas sama.")]
    public float logInterval = 1f;

    [Tooltip("Tampilkan overlay FPS instant di layar (OnGUI).")]
    public bool showOverlay = true;

    private StreamWriter writer;
    private float startTime;
    private float windowStartTime;
    private int windowFrameCount;
    private float instantFps;
    private string fullPath;
    private bool instansiDuplikat = false;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            instansiDuplikat = true;
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
    void Start()
    {
        if (instansiDuplikat) return;
        // Nama file otomatis pakai timestamp, biar tiap run gak ketiban
        string prefix = Path.GetFileNameWithoutExtension(fileName);
        string namaFileFinal = $"{prefix}{System.DateTime.Now:yyyyMMddHHmmss}.csv";

        fullPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), namaFileFinal);
        writer = new StreamWriter(fullPath, false);
        writer.WriteLine("elapsedsec,instantfps,avgfpswindow,framecountwindow");

        startTime = Time.time;
        windowStartTime = Time.time;
        windowFrameCount = 0;

        Debug.Log($"[FpsLogger] Nyatet FPS ke: {fullPath}");
    }

    void Update()
    {
        if (instansiDuplikat) return;
        // Time.deltaTime = waktu antar frame sebelumnya -> instant FPS.
        instantFps = Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f;
        windowFrameCount++;

        float now = Time.time;
        if (now - windowStartTime >= logInterval)
        {
            float elapsedSec = now - startTime;
            float avgFpsWindow = windowFrameCount / (now - windowStartTime);

            writer.WriteLine($"{elapsedSec:F2},{instantFps:F2},{avgFpsWindow:F2},{windowFrameCount}");
            writer.Flush();

            windowStartTime = now;
            windowFrameCount = 0;
        }
    }

    void OnGUI()
    {
        if (instansiDuplikat) return;
        if (!showOverlay) return;

        GUIStyle style = new GUIStyle { fontSize = 24, normal = { textColor = Color.yellow } };
        GUI.Label(new Rect(Screen.width - 160, 10, 150, 30), $"FPS: {instantFps:F1}", style);
    }

    void OnDestroy()
    {
        if (instansiDuplikat) return;
        writer?.Close();
        Debug.Log($"[FpsLogger] Selesai, file tersimpan di: {fullPath}");
    }
}

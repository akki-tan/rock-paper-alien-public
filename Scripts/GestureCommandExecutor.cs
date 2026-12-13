using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class GestureCommandExecutor : MonoBehaviour
{
    [Header("Referensi")]
    public HandSignUDPReceiver receiver;
    public PlayerController player;

    [Header("Pengaturan")]
    [Tooltip("Anggap data 'basi' (hand terputus / sender berhenti kirim) kalau sudah tidak update selama ini")]
    public float freshnessWindow = 1f;

    [Tooltip("Cooldown khusus Lompat, mencegah re-trigger kalau combo paper+paper masih kebaca sesaat lagi sebelum ganti.")]
    public float jumpCooldown = 0.3f;

    [Tooltip("Kombinasi harus bertahan selama ini dulu sebelum dianggap valid, mencegah salah baca kombinasi transisi saat kedua tangan berubah tidak bersamaan. Berlaku untuk semua channel.")]
    public float comboStableDuration = 0.1f;

    [Header("Logging delay")]
    [Tooltip("Kalau aktif, tiap aksi (Lompat/Nunduk/Kiri/Kanan) dicatat delay-nya (Python kirim paket -> aksi dieksekusi) ke CSV.")]
    public bool logDelay = true;

    [Tooltip("Prefix nama file CSV delay (timestamp otomatis ditambahin di belakang), disimpan di Application.persistentDataPath.")]
    public string delayLogFileName = "delaylog";

    // Key (gesture tangan KANAN, gesture tangan KIRI) - urutan tangan
    private Dictionary<(string right, string left), string> normalMap;

    private string candidateCombo = "";
    private float candidateSince = 0f;

    // Timestamp Unix (dari HandSignUDPReceiver.LastPacketUnixTime) -
    // di-refresh TIAP FRAME (bukan cuma pas combo berubah), selalu
    // nempel ke paket TERBARU yang diterima. Ini titik awal pengukuran
    // delay sampai aksi dieksekusi.
    private double candidateComboUnixTimestamp = 0.0;

    // Timestamp Unix pas frame kamera diambil (LastCaptureUnixTime),
    // di-refresh bareng candidateComboUnixTimestamp di atas.
    private double candidateComboCaptureUnixTimestamp = 0.0;

    private string lastLateralAction = "Netral";

    private float lastJumpTime = -999f;

    private bool isDucking = false;

    private static StreamWriter delayLogWriter; 

    void Awake()
    {
        normalMap = new Dictionary<(string, string), string>
        {
            [("rock", "rock")] = "Netral",
            [("rock", "paper")] = "Kiri",
            [("paper", "rock")] = "Kanan",
            [("paper", "paper")] = "Lompat",
            [("peace", "peace")] = "Nunduk",
        };

        if (logDelay && delayLogWriter == null) 
        { 
            string namaFile = $"{delayLogFileName}{DateTime.Now:yyyyMMddHHmmss}.csv";
            string fullPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), namaFile);
            delayLogWriter = new StreamWriter(fullPath, false);
            delayLogWriter.WriteLine(
                "captureunixtime,sentunixtime,executedunixtime," +
                "pythonprocessingms,transitandunityms,totaldelayms,action");
            Debug.Log($"[GestureCommandExecutor] Nyatet delay ke: {fullPath}");
        }
    }

    void Start()
    {
        receiver = HandSignUDPReceiver.Instance;
        if (receiver == null)
        {
            Debug.LogWarning("[GestureCommandExecutor] HandSignUDPReceiver.Instance tidak ditemukan.");
        }
    }

    void OnApplicationQuit()
    {
        delayLogWriter?.Close();
    }

    void Update()
    {
        if (receiver == null || player == null) return;
        if (GameManager.Instance != null && GameManager.Instance.StatusSekarang != GameManager.StatusGame.Bermain)
        {
            candidateCombo = "";
            candidateSince = Time.unscaledTime;
            return;
        }
        if (ModeManager.Instance != null && ModeManager.Instance.CurrentMode == ModeManager.Mode.Special)
        {
            BerdiriJikaSedangNunduk();
            candidateCombo = "";
            candidateSince = Time.unscaledTime;
            return;
        }

        bool rightFresh = Time.unscaledTime - receiver.LastReceivedTimeRight < freshnessWindow;
        bool leftFresh = Time.unscaledTime - receiver.LastReceivedTimeLeft < freshnessWindow;

        string rightGesture = rightFresh ? receiver.LastCommandRight : "none";
        string leftGesture = leftFresh ? receiver.LastCommandLeft : "none";

        var key = (rightGesture, leftGesture);
        string comboKeyString = $"{rightGesture}+{leftGesture}";

        // Debounce: kombinasi harus bertahan dulu sebelum dipercaya.
        if (comboKeyString != candidateCombo)
        {
            candidateCombo = comboKeyString;
            candidateSince = Time.unscaledTime;
        }

        // Timestamp buat pengukuran delay di-refresh TIAP FRAME (bukan
        // cuma pas combo berubah) - selalu nempel ke paket TERBARU yang
        // diterima. Kalau combo yang sama ditahan lama (mis. Lompat
        // di-retrigger berkali-kali via jumpCooldown), tiap trigger
        // ngukur delay dari paket-nya sendiri, bukan numpang ke
        // timestamp combo pertama kali muncul.
        candidateComboUnixTimestamp = receiver.LastPacketUnixTime;
        candidateComboCaptureUnixTimestamp = receiver.LastCaptureUnixTime;

        bool sudahStabil = Time.unscaledTime - candidateSince >= comboStableDuration;
        if (!sudahStabil)
        {
            return;
        }

        if (!normalMap.TryGetValue(key, out string actionName))
        {
            // Kombinasi stabil tapi tidak terdaftar - biasanya sinyal
            // hilang atau gesture belum dipetakan (mis. gesture khusus).
            // Bersihkan state lateral & nunduk biar konsisten.
            if (lastLateralAction != "Netral")
            {
                player.Netral();
                Debug.Log("[GestureCommandExecutor] Sinyal lateral hilang/gesture tidak dikenal -> dipaksa Netral (safety net)");
                lastLateralAction = "Netral";
            }
            BerdiriJikaSedangNunduk();
            return;
        }

        if (actionName == "Lompat")
        {
            BerdiriJikaSedangNunduk();

            bool jumpCooldownLewat = Time.unscaledTime - lastJumpTime > jumpCooldown;
            if (jumpCooldownLewat)
            {
                player.Lompat();
                lastJumpTime = Time.unscaledTime;
                LogDelay("Lompat");
                Debug.Log("[GestureCommandExecutor] Lompat dieksekusi (channel vertikal)");
            }
        }
        else if (actionName == "Nunduk")
        {
            if (!isDucking)
            {
                player.Nunduk();
                isDucking = true;
                LogDelay("Nunduk");
                Debug.Log("[GestureCommandExecutor] Nunduk dimulai");
            }
        }
        else
        {
            BerdiriJikaSedangNunduk();
            HandleLateral(actionName);
        }
    }

    private void BerdiriJikaSedangNunduk()
    {
        if (isDucking)
        {
            player.BerdiriLagi();
            isDucking = false;
            Debug.Log("[GestureCommandExecutor] Berdiri lagi (Nunduk berakhir)");
        }
    }

    private void LogDelay(string action)
    {
        if (!logDelay || delayLogWriter == null) return;
        if (candidateComboUnixTimestamp <= 0.0) return; // belum pernah terima paket

        double unixSekarang = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

        double pythonProcessingMs = (candidateComboUnixTimestamp - candidateComboCaptureUnixTimestamp) * 1000.0;
        double transitAndUnityMs = (unixSekarang - candidateComboUnixTimestamp) * 1000.0;
        double totalDelayMs = (unixSekarang - candidateComboCaptureUnixTimestamp) * 1000.0;

        delayLogWriter.WriteLine(
            $"{candidateComboCaptureUnixTimestamp:F6},{candidateComboUnixTimestamp:F6},{unixSekarang:F6}," +
            $"{pythonProcessingMs:F1},{transitAndUnityMs:F1},{totalDelayMs:F1},{action}");
        delayLogWriter.Flush();
    }

    private void HandleLateral(string actionName)
    {
        if (actionName == "Netral")
        {
            if (lastLateralAction != "Netral")
            {
                player.Netral();
                lastLateralAction = "Netral";
            }
            return;
        }

        // Edge-trigger murni: 1 step cuma kepicu sekali per perubahan
        // combo. Nahan combo yang sama terus-menerus TIDAK retrigger -
        // harus balik dulu ke state lain (biasanya Netral/rock+rock)
        // sebelum combo yang sama bisa trigger step lagi.
        if (actionName != lastLateralAction)
        {
            ExecuteLateral(actionName);
            lastLateralAction = actionName;
            LogDelay(actionName);
        }
    }

    private void ExecuteLateral(string actionName)
    {
        switch (actionName)
        {
            case "Kiri":
                player.GerakKiri();
                break;
            case "Kanan":
                player.GerakKanan();
                break;
        }

        Debug.Log($"[GestureCommandExecutor] Lateral step: {actionName} " +
                   $"(Right: {receiver.LastCommandRight}, Left: {receiver.LastCommandLeft})");
    }
}
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
public class HandSignUDPReceiver : MonoBehaviour
{
    public static HandSignUDPReceiver Instance { get; private set; }

    [Header("Konfigurasi")]
    public int port = 5555;

    [Tooltip("Data dianggap 'basi' kalau sudah tidak update selama ini (detik). Dipakai TanganTerlihat().")]
    public float batasDataBasi = 1f;

    [Header("Debug (sementara)")]
    [Tooltip("Tampilkan tiap paket yang masuk di Console. Matikan setelah selesai tes, karena spam.")]
    public bool tampilkanLogPaket = false;

    public string LastCommandRight { get; private set; } = "none";
    public float LastConfidenceRight { get; private set; } = 0f;
    public float LastReceivedTimeRight { get; private set; } = -999f;
    public bool TanganKananAda { get; private set; } = false;

    public string LastCommandLeft { get; private set; } = "none";
    public float LastConfidenceLeft { get; private set; } = 0f;
    public float LastReceivedTimeLeft { get; private set; } = -999f;
    public bool TanganKiriAda { get; private set; } = false;

    // Timestamp Unix (detik) pas paket DIKIRIM dari Python.
    public double LastPacketUnixTime { get; private set; } = 0.0;

    // Timestamp Unix pas frame KAMERA diambil di Python.
    public double LastCaptureUnixTime { get; private set; } = 0.0;

    // Jadi true begitu paket valid pertama dari Python sampai di Unity.
    public bool SudahTerimaPaket { get; private set; } = false;

    private UdpClient klienUdp;
    private Thread threadTerima;
    private volatile bool sedangJalan;
    private bool instansiDuplikat = false;

    // Buffer thread-safe sederhana buat 1 paket gabungan terbaru,
    // sebelum dipindah ke main thread.
    private readonly object kunci = new object();
    private bool adaDataMenunggu = false;
    private string labelKananMenunggu = null;
    private float keyakinanKananMenunggu = 0f;
    private bool kananAdaMenunggu = false;
    private string labelKiriMenunggu = null;
    private float keyakinanKiriMenunggu = 0f;
    private bool kiriAdaMenunggu = false;
    private double waktuKirimMenunggu = 0.0;
    private double waktuAmbilMenunggu = 0.0;

    // Harus sama persis (case-sensitive) dengan isi class_names.txt hasil training.
    private static readonly HashSet<string> gestureValid = new HashSet<string>
    {
        "rock", "paper", "peace", "metal", "none"
    };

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

        klienUdp = new UdpClient(port);
        sedangJalan = true;
        threadTerima = new Thread(LoopTerima);
        threadTerima.IsBackground = true;
        threadTerima.Start();
        Debug.Log($"[HandSignUDPReceiver] Mendengarkan UDP di port {port}");
    }

    // Tangan dianggap terlihat HANYA kalau flag "ada" true DAN datanya masih
    // fresh. Dua-duanya wajib: kalau Python crash, paket berhenti tapi flag
    // terakhir tidak pernah berubah, jadi freshness yang menangkapnya.
    public bool TanganTerlihat(bool kanan)
    {
        float waktuTerakhir = kanan ? LastReceivedTimeRight : LastReceivedTimeLeft;
        bool tanganAda = kanan ? TanganKananAda : TanganKiriAda;
        return tanganAda && (Time.unscaledTime - waktuTerakhir < batasDataBasi);
    }

    private void LoopTerima()
    {
        IPEndPoint titikAsal = new IPEndPoint(IPAddress.Any, port);
        while (sedangJalan)
        {
            try
            {
                byte[] dataMasuk = klienUdp.Receive(ref titikAsal);
                string pesan = System.Text.Encoding.UTF8.GetString(dataMasuk);

                string[] bagian = pesan.Split('|');
                if (bagian.Length != 8)
                {
                    Debug.LogWarning($"[HandSignUDPReceiver] Format pesan tidak sesuai (butuh 8 bagian): '{pesan}'");
                    continue;
                }

                string labelKanan = bagian[0];
                string labelKiri = bagian[2];

                bool keyakinanKananValid = float.TryParse(
                    bagian[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float keyakinanKanan);
                bool keyakinanKiriValid = float.TryParse(
                    bagian[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float keyakinanKiri);
                bool waktuKirimValid = double.TryParse(
                    bagian[4], NumberStyles.Float, CultureInfo.InvariantCulture, out double waktuKirim);
                bool waktuAmbilValid = double.TryParse(
                    bagian[5], NumberStyles.Float, CultureInfo.InvariantCulture, out double waktuAmbil);
                bool kananAdaValid = int.TryParse(
                    bagian[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int kananAda);
                bool kiriAdaValid = int.TryParse(
                    bagian[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out int kiriAda);

                if (!keyakinanKananValid || !keyakinanKiriValid || !waktuKirimValid || !waktuAmbilValid)
                {
                    Debug.LogWarning($"[HandSignUDPReceiver] Confidence/timestamp tidak valid: '{pesan}'");
                    continue;
                }

                if (!kananAdaValid || !kiriAdaValid ||
                    (kananAda != 0 && kananAda != 1) || (kiriAda != 0 && kiriAda != 1))
                {
                    Debug.LogWarning($"[HandSignUDPReceiver] Flag tangan ada tidak valid (harus 0/1): '{pesan}'");
                    continue;
                }

                if (!gestureValid.Contains(labelKanan) || !gestureValid.Contains(labelKiri))
                {
                    Debug.LogWarning($"[HandSignUDPReceiver] Gesture tidak dikenal: '{pesan}'");
                    continue;
                }

                lock (kunci)
                {
                    adaDataMenunggu = true;
                    labelKananMenunggu = labelKanan;
                    keyakinanKananMenunggu = keyakinanKanan;
                    kananAdaMenunggu = kananAda == 1;
                    labelKiriMenunggu = labelKiri;
                    keyakinanKiriMenunggu = keyakinanKiri;
                    kiriAdaMenunggu = kiriAda == 1;
                    waktuKirimMenunggu = waktuKirim;
                    waktuAmbilMenunggu = waktuAmbil;
                }
            }
            catch (SocketException)
            {
                // Terjadi saat socket ditutup ketika object di-destroy
            }
            catch (System.ObjectDisposedException)
            {
                break; // Socket sudah ditutup, keluar dari loop.
            }
        }
    }

    void Update()
    {
        lock (kunci)
        {
            if (adaDataMenunggu)
            {
                // Satu waktu dipakai buat KEDUA sisi, supaya combo yang dibaca
                // selalu snapshot dari paket yang sama.
                // unscaledTime (bukan Time.time) supaya tetap benar saat game di-pause.
                float sekarang = Time.unscaledTime;

                LastCommandRight = labelKananMenunggu;
                LastConfidenceRight = keyakinanKananMenunggu;
                LastReceivedTimeRight = sekarang;
                TanganKananAda = kananAdaMenunggu;

                LastCommandLeft = labelKiriMenunggu;
                LastConfidenceLeft = keyakinanKiriMenunggu;
                LastReceivedTimeLeft = sekarang;
                TanganKiriAda = kiriAdaMenunggu;

                LastPacketUnixTime = waktuKirimMenunggu;
                LastCaptureUnixTime = waktuAmbilMenunggu;

                adaDataMenunggu = false;
                SudahTerimaPaket = true;

                if (tampilkanLogPaket)
                {
                    Debug.Log($"[HandSignUDPReceiver] Kanan={LastCommandRight} (ada:{TanganKananAda})  " +
                              $"Kiri={LastCommandLeft} (ada:{TanganKiriAda})");
                }
            }
        }
    }

    void OnDestroy()
    {
        // Instance duplikat tidak punya socket sendiri, jangan tutup milik instance asli.
        if (instansiDuplikat) return;

        sedangJalan = false;
        klienUdp?.Close();
        threadTerima?.Join(200);
    }
}
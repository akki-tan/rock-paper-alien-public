using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum JenisLangkah { Netral, GeserKanan, GeserKiri, Lompat, Nunduk, Alien, LompatHalangan, NundukHalangan, Menghindar }

[System.Serializable]
public class LangkahTutorial
{
    public JenisLangkah jenis;
    public string judul;
    [TextArea] public string instruksi;
    public string gestureKanan;
    public string gestureKiri;

    [Tooltip("Cuma dipakai langkah roket (LompatHalangan, NundukHalangan, Menghindar): prefab dan Y Offset-nya, samakan dengan entri di Spawner.")]
    public ObstaclePrefabEntry obstacle;
}

public class TutorialController : MonoBehaviour
{
    [Header("Langkah (urut)")]
    public LangkahTutorial[] daftarLangkah =
    {
        new LangkahTutorial { jenis = JenisLangkah.Netral, judul = "Netral", instruksi = "Tangan kanan rock, tangan kiri rock. Digunakan kapanpun saat mereset aksi (Gunakan gestur lain untuk mereset netral)", gestureKanan = "rock", gestureKiri = "rock" },
        new LangkahTutorial { jenis = JenisLangkah.GeserKanan, judul = "Geser Kanan", instruksi = "Tangan kanan paper, tangan kiri rock", gestureKanan = "paper", gestureKiri = "rock" },
        new LangkahTutorial { jenis = JenisLangkah.GeserKiri, judul = "Geser Kiri", instruksi = "Tangan kanan rock, tangan kiri paper", gestureKanan = "rock", gestureKiri = "paper" },
        new LangkahTutorial { jenis = JenisLangkah.Lompat, judul = "Lompat", instruksi = "Buka kedua tangan (paper)", gestureKanan = "paper", gestureKiri = "paper" },
        new LangkahTutorial { jenis = JenisLangkah.Nunduk, judul = "Nunduk", instruksi = "Tahan peace di kedua tangan", gestureKanan = "peace", gestureKiri = "peace" },
        new LangkahTutorial { jenis = JenisLangkah.LompatHalangan, judul = "Lompati Roket", instruksi = "Roket di jalurmu! Lompat sebelum kena", gestureKanan = "paper", gestureKiri = "paper" },
        new LangkahTutorial { jenis = JenisLangkah.NundukHalangan, judul = "Nunduk di Bawah Roket", instruksi = "Roket melayang! Tahan nunduk sampai lewat", gestureKanan = "peace", gestureKiri = "peace" },
        new LangkahTutorial { jenis = JenisLangkah.Menghindar, judul = "Menghindar", instruksi = "Roket di jalurmu! Geser ke jalur lain", gestureKanan = "", gestureKiri = "" },
        new LangkahTutorial { jenis = JenisLangkah.Alien, judul = "Alien", instruksi = "Tiru combo alien untuk mengalahkannya", gestureKanan = "", gestureKiri = "" },
    };

    [Header("Referensi")]
    public PlayerController player;

    [Header("Roket (langkah halangan)")]
    [Tooltip("3 titik lane berurutan [kiri, tengah, kanan], sama dengan lanePoints di Spawner.")]
    public Transform[] lanePoints;

    [Tooltip("Roket dianggap sudah lewat kalau Z-nya lebih kecil dari ini (Player ada di Z 0).")]
    public float zDianggapLewat = -2f;

    [Header("Alien (langkah terakhir)")]
    public ObstaclePrefabEntry entriAlien;
    public Transform titikSpawnAlien;
    public SpecialComboSO comboLatihan;

    [Header("UI langkah")]
    public GameObject panelLangkah;
    public TMP_Text teksLangkah;
    public TMP_Text teksJudul;
    public TMP_Text teksInstruksi;
    public TMP_Text teksUmpanBalik;
    public Image ikonKanan;
    public Image ikonKiri;

    [Header("Pesan")]
    public string pesanBerhasil = "Berhasil!";
    public string pesanKena = "Kena! Coba lagi";
    public string pesanTidakDilakukan = "Roket lewat begitu saja. Coba lagi dan ikuti instruksinya";

    [Header("Sprite gesture")]
    public Sprite spriteRock;
    public Sprite spritePaper;
    public Sprite spritePeace;
    public Sprite spriteMetal;

    [Header("Selesai")]
    public GameObject panelSelesai;
    public MenuGestureInput inputMenu;

    [Header("Waktu")]
    public float jedaAwal = 1.5f;
    public float jedaBerhasil = 1.2f;
    public float jedaGagal = 1.5f;
    public float durasiNunduk = 0.6f;
    public float durasiNetral = 1f;
    public KeyCode tombolKeluar = KeyCode.Escape;

    void Start()
    {
        if (panelLangkah != null) panelLangkah.SetActive(true);
        if (panelSelesai != null) panelSelesai.SetActive(false);
        if (inputMenu != null) inputMenu.enabled = false;
        if (teksUmpanBalik != null) teksUmpanBalik.gameObject.SetActive(false);

        if (player == null)
        {
            Debug.LogWarning("[TutorialController] player belum diisi.");
            return;
        }

        StartCoroutine(JalankanTutorial());
    }

    void Update()
    {
        if (Input.GetKeyDown(tombolKeluar) && GameManager.Instance != null)
        {
            GameManager.Instance.KembaliKeMenu();
        }
    }

    private IEnumerator JalankanTutorial()
    {
        yield return new WaitForSeconds(jedaAwal);

        for (int i = 0; i < daftarLangkah.Length; i++)
        {
            LangkahTutorial langkah = daftarLangkah[i];
            TampilkanLangkah(i, langkah);

            yield return KerjakanLangkah(langkah);
            yield return TampilkanUmpanBalik(pesanBerhasil, jedaBerhasil);
        }

        Selesai();
    }

    private IEnumerator KerjakanLangkah(LangkahTutorial langkah)
    {
        switch (langkah.jenis)
        {
            case JenisLangkah.Netral:
                {
                    float lamaNetral = 0f;
                    while (lamaNetral < durasiNetral)
                    {
                        lamaNetral = SedangNetral() ? lamaNetral + Time.deltaTime : 0f;
                        yield return null;
                    }
                    break;
                }

            case JenisLangkah.GeserKanan:
                {
                    int tujuanKanan = Mathf.Min(2, player.currentLane + 1);
                    while (player.currentLane < tujuanKanan) yield return null;
                    break;
                }

            case JenisLangkah.GeserKiri:
                {
                    int tujuanKiri = Mathf.Max(0, player.currentLane - 1);
                    while (player.currentLane > tujuanKiri) yield return null;
                    break;
                }

            case JenisLangkah.Lompat:
                while (player.isGrounded) yield return null;
                while (!player.isGrounded) yield return null;
                break;

            case JenisLangkah.Nunduk:
                {
                    float lama = 0f;
                    while (lama < durasiNunduk)
                    {
                        lama = player.IsDucking ? lama + Time.deltaTime : 0f;
                        yield return null;
                    }
                    break;
                }

            case JenisLangkah.LompatHalangan:
            case JenisLangkah.NundukHalangan:
            case JenisLangkah.Menghindar:
                yield return LangkahHalangan(langkah);
                break;

            case JenisLangkah.Alien:
                yield return LangkahAlien();
                break;
        }
    }

    private bool SedangNetral()
    {
        HandSignUDPReceiver receiver = HandSignUDPReceiver.Instance;
        if (receiver == null) return false;

        bool keduaTanganAda = receiver.TanganTerlihat(true) && receiver.TanganTerlihat(false);
        return keduaTanganAda && receiver.LastCommandRight == "rock" && receiver.LastCommandLeft == "rock";
    }

    private IEnumerator LangkahHalangan(LangkahTutorial langkah)
    {
        ObstaclePrefabEntry entri = langkah.obstacle;
        if (entri == null || entri.prefab == null || lanePoints == null || lanePoints.Length < 3)
        {
            Debug.LogWarning("[TutorialController] obstacle atau lanePoints belum diisi, langkah roket dilewati.");
            yield break;
        }

        bool perluSinyal = langkah.jenis != JenisLangkah.Menghindar;
        bool berhasil = false;

        while (!berhasil)
        {
            bool kena = false;
            bool lolos = false;

            int lane = Mathf.Clamp(player.currentLane, 0, lanePoints.Length - 1);
            Transform titik = lanePoints[lane];
            GameObject obstacle = Instantiate(entri.prefab, titik.position, titik.rotation);

            ObstacleMover2D mover = obstacle.GetComponent<ObstacleMover2D>();
            if (mover != null) mover.heightOffset = entri.yOffset;

            ObstacleKill pembunuh = obstacle.GetComponent<ObstacleKill>();
            if (pembunuh != null)
            {
                pembunuh.saatKena = () => kena = true;
                pembunuh.saatLolos = () => lolos = true;
            }
            else
            {
                Debug.LogWarning("[TutorialController] Prefab obstacle tidak punya ObstacleKill, tabrakan tidak terdeteksi.");
            }

            while (obstacle != null && !kena && obstacle.transform.position.z > zDianggapLewat)
            {
                yield return null;
            }

            if (obstacle != null) Destroy(obstacle);

            if (kena)
            {
                yield return TampilkanUmpanBalik(pesanKena, jedaGagal);
            }
            else if (perluSinyal && !lolos)
            {
                yield return TampilkanUmpanBalik(pesanTidakDilakukan, jedaGagal);
            }
            else
            {
                berhasil = true;
            }
        }
    }

    private IEnumerator LangkahAlien()
    {
        if (entriAlien == null || entriAlien.prefab == null || titikSpawnAlien == null || comboLatihan == null)
        {
            Debug.LogWarning("[TutorialController] entriAlien, titikSpawnAlien, atau comboLatihan belum diisi, langkah alien dilewati.");
            yield break;
        }

        GameObject alien = Instantiate(entriAlien.prefab, titikSpawnAlien.position, titikSpawnAlien.rotation);

        SpecialObstacle special = alien.GetComponent<SpecialObstacle>();
        if (special == null)
        {
            Debug.LogWarning("[TutorialController] Prefab alien tidak punya SpecialObstacle, langkah alien dilewati.");
            Destroy(alien);
            yield break;
        }

        ObstacleMover2D mover = alien.GetComponent<ObstacleMover2D>();
        if (mover != null) mover.heightOffset = entriAlien.yOffset;

        // Timer dibuat sangat lama supaya tidak pernah menembak (game over) di tutorial.
        special.Inisialisasi(comboLatihan, 9999f, null);
        PasangIkon(comboLatihan.rightGesture, comboLatihan.leftGesture);

        if (ModeManager.Instance != null) ModeManager.Instance.MasukModeSpecial();

        while (alien != null) yield return null;

        if (ModeManager.Instance != null) ModeManager.Instance.KembaliModeNormal();
    }

    private IEnumerator TampilkanUmpanBalik(string pesan, float jeda)
    {
        if (teksUmpanBalik != null)
        {
            teksUmpanBalik.text = pesan;
            teksUmpanBalik.gameObject.SetActive(true);
        }

        yield return new WaitForSeconds(jeda);

        if (teksUmpanBalik != null) teksUmpanBalik.gameObject.SetActive(false);
    }

    private void TampilkanLangkah(int indeks, LangkahTutorial langkah)
    {
        if (teksLangkah != null) teksLangkah.text = $"Langkah {indeks + 1}/{daftarLangkah.Length}";
        if (teksJudul != null) teksJudul.text = langkah.judul;
        if (teksInstruksi != null) teksInstruksi.text = langkah.instruksi;

        PasangIkon(langkah.gestureKanan, langkah.gestureKiri);
    }

    private void Selesai()
    {
        if (panelLangkah != null) panelLangkah.SetActive(false);
        if (panelSelesai != null) panelSelesai.SetActive(true);
        if (inputMenu != null) inputMenu.enabled = true;
    }

    private void PasangIkon(string gestureKanan, string gestureKiri)
    {
        PasangSprite(ikonKanan, gestureKanan);
        PasangSprite(ikonKiri, gestureKiri);
    }

    private void PasangSprite(Image ikon, string gesture)
    {
        if (ikon == null) return;

        Sprite sprite = AmbilSprite(gesture);
        ikon.sprite = sprite;
        ikon.gameObject.SetActive(sprite != null);
    }

    private Sprite AmbilSprite(string gesture)
    {
        switch (gesture)
        {
            case "rock": return spriteRock;
            case "paper": return spritePaper;
            case "peace": return spritePeace;
            case "metal": return spriteMetal;
            default: return null;
        }
    }
}
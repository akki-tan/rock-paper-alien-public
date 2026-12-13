using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    [Header("Teks")]
    public TMP_Text teksPengumuman;
    public TMP_Text teksPetunjuk;
    public TMP_Text teksObstacle;
    public TMP_Text teksAlien;

    [Header("Hint combo")]
    public Image gambarHintKanan;
    public Image gambarHintKiri;
    public Animator animatorHint;
    public string namaTriggerTing = "Ting";
    public float intervalKocok = 0.08f;
    public float tahanTeksSetelahKunci = 1f;

    [Header("Sprite gesture (boleh kosong, nanti diganti warna)")]
    public Sprite spriteRock;
    public Sprite spritePaper;
    public Sprite spritePeace;
    public Sprite spriteMetal;

    [Header("Bar timer")]
    public Image barTimer;

    [Header("Peringatan roket (urut: kiri, tengah, kanan)")]
    public GameObject[] tandaPeringatan;

    private static readonly string[] daftarGesture = { "rock", "paper", "peace", "metal" };

    private Coroutine kocokan;
    private Coroutine sembunyiTeks;
    private int skorTampil = -1;
    private int obstacleTampil = -1;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        SembunyikanHint();
    }

    void Update()
    {
        if (teksAlien == null || teksObstacle == null || GameManager.Instance == null) return;

        int alien = GameManager.Instance.AlienDikalahkan;
        int obstacle = GameManager.Instance.ObstacleTerlewati;

        if (alien != skorTampil || obstacle != obstacleTampil)
        {
            skorTampil = alien;
            obstacleTampil = obstacle;
            teksObstacle.text = $"Obstacle:{obstacle}"; 
            teksAlien.text = $"Alien:{alien}";
        }
    }

    public void TampilkanPengumuman(int nomor)
    {
        if (teksPengumuman != null)
        {
            teksPengumuman.text = $"Alien ke-{nomor} menyerang, Bersiap!";
        }
        if (teksPetunjuk != null)
        {
            teksPetunjuk.text = "<- Kiri    Gestur   Kanan -> ";
        }

        Aktifkan(teksPengumuman, true);
        Aktifkan(teksPetunjuk, true);
    }

    public void MulaiKocokHint()
    {
        BerhentiKocok();
        Aktifkan(gambarHintKanan, true);
        Aktifkan(gambarHintKiri, true);
        kocokan = StartCoroutine(KocokHint());
        AudioManager.MulaiLoop(JenisSuara.KocokHint);
    }

    public void KunciHint(SpecialComboSO combo)
    {
        if (combo == null) return;

        BerhentiKocok();
        Aktifkan(gambarHintKanan, true);
        Aktifkan(gambarHintKiri, true);
        PasangHint(gambarHintKanan, combo.rightGesture);
        PasangHint(gambarHintKiri, combo.leftGesture);

        if (animatorHint != null)
        {
            animatorHint.SetTrigger(namaTriggerTing);
        }
    }

    public void SembunyikanHint()
    {
        BerhentiKocok();
        if (sembunyiTeks != null)
        {
            StopCoroutine(sembunyiTeks);
            sembunyiTeks = null;
        }

        Aktifkan(teksPengumuman, false);
        Aktifkan(teksPetunjuk, false);
        Aktifkan(gambarHintKanan, false);
        Aktifkan(gambarHintKiri, false);
        SembunyikanPeringatan();
        Aktifkan(barTimer, false);
    }

    public void UpdateBarTimer(float sisa, float total)
    {
        if (barTimer == null || total <= 0f) return;

        Aktifkan(barTimer, true);
        barTimer.fillAmount = Mathf.Clamp01(sisa / total);
    }

    public void TampilkanPeringatan(int lane)
    {
        if (tandaPeringatan == null) return;

        for (int i = 0; i < tandaPeringatan.Length; i++)
        {
            if (tandaPeringatan[i] != null) tandaPeringatan[i].SetActive(i == lane);
        }
    }

    public void SembunyikanPeringatan()
    {
        TampilkanPeringatan(-1);
    }
    private IEnumerator KocokHint()
    {
        while (true)
        {
            PasangHint(gambarHintKanan, daftarGesture[Random.Range(0, daftarGesture.Length)]);
            PasangHint(gambarHintKiri, daftarGesture[Random.Range(0, daftarGesture.Length)]);
            yield return new WaitForSeconds(intervalKocok);
        }
    }

    private void BerhentiKocok()
    {
        AudioManager.BerhentiLoop();
        if (kocokan != null)
        {
            StopCoroutine(kocokan);
            kocokan = null;
        }
    }

    private void PasangHint(Image gambar, string gesture)
    {
        if (gambar == null) return;

        Sprite sprite = AmbilSprite(gesture);
        gambar.sprite = sprite;
        // Sprite belum diisi: pakai warna per gesture supaya animasinya tetap kelihatan.
        gambar.color = sprite != null ? Color.white : AmbilWarna(gesture);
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

    private Color AmbilWarna(string gesture)
    {
        switch (gesture)
        {
            case "rock": return new Color(0.9f, 0.3f, 0.3f);
            case "paper": return new Color(0.3f, 0.6f, 0.95f);
            case "peace": return new Color(0.3f, 0.85f, 0.4f);
            case "metal": return new Color(0.95f, 0.85f, 0.25f);
            default: return Color.gray;
        }
    }

    private void Aktifkan(Component komponen, bool aktif)
    {
        if (komponen != null) komponen.gameObject.SetActive(aktif);
    }
}
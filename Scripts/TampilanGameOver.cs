using TMPro;
using UnityEngine;

// Menampilkan skor akhir di scene GameOver. Angkanya masih tersimpan di
// GameManager sampai MulaiRunBaru dipanggil.
public class TampilanGameOver : MonoBehaviour
{
    public TMP_Text teksSkor;

    void Start()
    {
        if (teksSkor == null) return;

        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            teksSkor.text = "";
            return;
        }

        int menit = Mathf.FloorToInt(manager.WaktuBermain / 60f);
        int detik = Mathf.FloorToInt(manager.WaktuBermain % 60f);

        teksSkor.text = $"Obstacle: {manager.ObstacleTerlewati}\n" +
                        $"Alien: {manager.AlienDikalahkan}\n" +
                        $"Waktu: {menit}:{detik:00}";
    }
}

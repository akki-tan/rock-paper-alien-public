using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class LapisanLatar
{
    public RawImage gambar;

    [Tooltip("Pengali kecepatan scroll. Lapisan jauh isi kecil, lapisan dekat isi besar.")]
    public float pengaliKecepatan = 1f;

    [HideInInspector] public float offsetY;
}

// Scroll tekstur bintang ke bawah. Kecepatannya mengikuti GameManager,
// dan berhenti sendiri saat game dijeda karena memakai Time.deltaTime.
public class BackgroundScroller : MonoBehaviour
{
    public LapisanLatar[] daftarLapisan;

    [Tooltip("Tile per detik untuk tiap 1 unit kecepatan game. Isi negatif kalau mau arah sebaliknya.")]
    public float skalaKecepatan = 0.03f;

    [Tooltip("Dipakai kalau GameManager tidak ada.")]
    public float kecepatanCadangan = 6f;

    void Update()
    {
        float kecepatan = GameManager.Instance != null
            ? GameManager.Instance.KecepatanSekarang
            : kecepatanCadangan;

        foreach (LapisanLatar lapisan in daftarLapisan)
        {
            if (lapisan == null || lapisan.gambar == null) continue;

            float tambahan = kecepatan * skalaKecepatan * lapisan.pengaliKecepatan * Time.deltaTime;
            lapisan.offsetY = Mathf.Repeat(lapisan.offsetY + tambahan, 1f);

            Rect uv = lapisan.gambar.uvRect;
            uv.y = lapisan.offsetY;
            lapisan.gambar.uvRect = uv;
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

public class BackgroundMengambang : MonoBehaviour
{
    public RawImage gambar;

    [Tooltip("Tile per detik. Makin kecil makin pelan.")]
    public float kecepatan = 0.03f;

    [Header("Ganti arah")]
    public float jedaGantiMin = 4f;
    public float jedaGantiMaks = 9f;

    [Tooltip("Makin besar, belokan arah makin cepat.")]
    public float kehalusan = 0.5f;

    private Vector2 arahSekarang;
    private Vector2 arahTujuan;
    private Vector2 offset;
    private float waktuGantiBerikutnya;

    void Start()
    {
        if (gambar == null) gambar = GetComponent<RawImage>();

        arahTujuan = AmbilArahAcak();
        arahSekarang = arahTujuan;
        waktuGantiBerikutnya = Time.unscaledTime + Random.Range(jedaGantiMin, jedaGantiMaks);
    }

    void Update()
    {
        if (gambar == null) return;

        if (Time.unscaledTime >= waktuGantiBerikutnya)
        {
            arahTujuan = AmbilArahAcak();
            waktuGantiBerikutnya = Time.unscaledTime + Random.Range(jedaGantiMin, jedaGantiMaks);
        }

        float langkah = Mathf.Clamp01(kehalusan * Time.unscaledDeltaTime);
        arahSekarang = Vector2.Lerp(arahSekarang, arahTujuan, langkah);

        offset += arahSekarang * kecepatan * Time.unscaledDeltaTime;
        offset.x = Mathf.Repeat(offset.x, 1f);
        offset.y = Mathf.Repeat(offset.y, 1f);

        Rect uv = gambar.uvRect;
        uv.x = offset.x;
        uv.y = offset.y;
        gambar.uvRect = uv;
    }

    private Vector2 AmbilArahAcak()
    {
        float sudut = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(sudut), Mathf.Sin(sudut));
    }
}

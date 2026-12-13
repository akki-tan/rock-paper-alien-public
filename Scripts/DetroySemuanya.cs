using UnityEngine;

public class DetroySemuanya : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player")) return;
        bool obstacleNormal = collision.GetComponentInParent<ObstacleTracker>() != null;
        if (obstacleNormal && GameManager.Instance != null)
        {
            GameManager.Instance.TambahObstacleTerlewati();
        }

        Destroy(collision.gameObject);
    }
}
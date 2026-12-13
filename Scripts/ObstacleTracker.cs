using UnityEngine;
public class ObstacleTracker : MonoBehaviour
{
    [HideInInspector] public ObstacleSpawner spawner;

    void OnDestroy()
    {
        if (spawner != null)
        {
            spawner.LaporHilang();
        }
    }
}
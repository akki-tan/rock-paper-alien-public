using UnityEngine;

public class RestartDenganKeyboard : MonoBehaviour
{
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) && GameManager.Instance != null)
        {
            GameManager.Instance.MulaiRunBaru();
        }
    }
}
using UnityEngine;

public class ModeManager : MonoBehaviour
{
    public static ModeManager Instance { get; private set; }

    public enum Mode
    {
        Normal,
        Special
    }

    public Mode CurrentMode { get; private set; } = Mode.Normal;

    void Awake()
    {
        Instance = this;
    }

    public void MasukModeSpecial()
    {
        if (CurrentMode == Mode.Special) return;

        CurrentMode = Mode.Special;
        Debug.Log("[ModeManager] Masuk mode Special");
    }

    public void KembaliModeNormal()
    {
        if (CurrentMode == Mode.Normal) return;

        CurrentMode = Mode.Normal;
        Debug.Log("[ModeManager] Kembali ke mode Normal");
    }
}
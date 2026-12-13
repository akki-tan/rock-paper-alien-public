using UnityEngine;

[CreateAssetMenu(fileName = "SpecialCombo", menuName = "HandSignGame/Special Combo")]
public class SpecialComboSO : ScriptableObject
{
    [Tooltip("Gesture tangan kanan yang harus dipakai. Samakan string-nya persis dengan VALID_GESTURES Python (rock/paper/peace/metal).")]
    public string rightGesture;

    [Tooltip("Gesture tangan kiri yang harus dipakai.")]
    public string leftGesture;

    [Tooltip("Gambar yang ditampilkan ke player - baik pas lagi diacak (shuffle) maupun pas sudah terkunci jadi jawaban final.")]
    public Sprite hintSprite;
}

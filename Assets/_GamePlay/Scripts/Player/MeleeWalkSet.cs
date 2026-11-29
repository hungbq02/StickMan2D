using UnityEngine;

// Vừa đi vừa đánh (Fighter / Sword): mỗi frame combo gốc có lớp tay + vũ khí + vệt đòn tách sẵn (tâm ảnh = vai,
// rig SpriteGenRuns/bow/rig/melee.py). overlay null = frame mà chân là vũ khí (đá) => giữ nguyên toàn thân, không bước.
[CreateAssetMenu(fileName = "MeleeWalkSet", menuName = "Data/Melee Walk Set")]
public class MeleeWalkSet : ScriptableObject
{
    public WalkBodySet body;
    [Tooltip("Frame combo gốc (Animator phát)")]
    public Sprite[] attackFrames = new Sprite[0];
    [Tooltip("Lớp tay + vũ khí tương ứng (cùng thứ tự); trống = không tách")]
    public Sprite[] overlays = new Sprite[0];
}

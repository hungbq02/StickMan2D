using UnityEngine;

// Thân đi bộ KHÔNG TAY (frame đi bộ gốc đã xoá tay, rig SpriteGenRuns/bow/rig/build.py) + vai trước từng frame.
// Dùng chung cho mọi vũ khí khi vừa đi vừa ra đòn: lớp tay + vũ khí (CharacterSpriteLayers overlay) đặt ở vai frame đang hiện.
[CreateAssetMenu(fileName = "WalkBodySet", menuName = "Data/Walk Body Set")]
public class WalkBodySet : ScriptableObject
{
    public Sprite[] bodies = new Sprite[0];
    [Tooltip("Vai trước của từng frame (local, unit) — cùng thứ tự bodies")]
    public Vector2[] shoulders = new Vector2[0];
    [Tooltip("Nhịp bước (frame/giây)")]
    public float fps = 12f;

    public bool IsValid => bodies.Length > 0 && shoulders.Length == bodies.Length;
}

// Nhịp bước: tiến / lùi theo hướng đi so với hướng mặt (lùi => bước ngược)
public class WalkCycle
{
    private float time;

    public int Frame { get; private set; }

    public void Advance(int direction, float fps, int count, float deltaTime)
    {
        if (count <= 0) return;
        time += deltaTime * direction * fps;
        int f = Mathf.FloorToInt(time) % count;
        Frame = f < 0 ? f + count : f;
    }
}

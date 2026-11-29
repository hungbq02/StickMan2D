using System;
using UnityEngine;

// Bộ hình tư thế cung theo góc ngắm (SpriteGenRuns/bow/rig/build.py): mỗi góc (bậc 15°) có các frame kéo dây
// (theo lực 0..1) và thả dây (theo tiến trình 0..1). Vai + độ dài tay để tính điểm xuất phát mũi tên khớp hình.
[CreateAssetMenu(fileName = "BowPoseSet", menuName = "Data/Bow Pose Set")]
public class BowPoseSet : ScriptableObject
{
    [Serializable]
    public class Stance
    {
        [Tooltip("Các góc (độ so với hướng mặt, + = lên), tăng dần")]
        public float[] angles = new float[0];
        public int drawSteps;
        public int releaseSteps;
        [Tooltip("angles.Length × drawSteps, theo góc rồi theo bước")]
        public Sprite[] draw = new Sprite[0];
        [Tooltip("angles.Length × releaseSteps")]
        public Sprite[] release = new Sprite[0];
        [Tooltip("Vai (gốc tay cầm cung), toạ độ local của sprite nhân vật (unit)")]
        public Vector2 shoulder;
        [Tooltip("Vai -> tay cầm cung (unit)")]
        public float armLength;

        public bool IsValid => angles.Length > 0 && draw.Length == angles.Length * drawSteps && release.Length == angles.Length * releaseSteps;

        public int NearestAngleIndex(float deg)
        {
            int best = 0;
            for (int i = 1; i < angles.Length; i++)
                if (Mathf.Abs(angles[i] - deg) < Mathf.Abs(angles[best] - deg)) best = i;
            return best;
        }

        // Kéo dây: frame theo lực, đầy dây = frame cuối (giữ nguyên tư thế căng)
        public Sprite Draw(float deg, float charge)
        {
            if (!IsValid || drawSteps <= 0) return null;
            int step = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(charge) * (drawSteps - 1)), 0, drawSteps - 1);
            return draw[NearestAngleIndex(deg) * drawSteps + step];
        }

        // Thả dây: chia đều thời lượng cho các frame
        public Sprite Release(float deg, float progress)
        {
            if (!IsValid || releaseSteps <= 0) return null;
            int step = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(progress) * releaseSteps), 0, releaseSteps - 1);
            return release[NearestAngleIndex(deg) * releaseSteps + step];
        }
    }

    // Kéo dây lúc đi trên đất: thân = frame đi bộ gốc đã xoá tay, lớp tay + cung (tâm ảnh = vai) đặt ở vai từng frame.
    // Góc / số bước theo ground.
    [Serializable]
    public class Walk
    {
        public Sprite[] bodies = new Sprite[0];
        [Tooltip("Vai trước của từng frame thân (local, unit) — cùng thứ tự bodies")]
        public Vector2[] shoulders = new Vector2[0];
        [Tooltip("ground.angles.Length × ground.drawSteps")]
        public Sprite[] draw = new Sprite[0];
        [Tooltip("ground.angles.Length × ground.releaseSteps")]
        public Sprite[] release = new Sprite[0];
        [Tooltip("Nhịp bước khi đi lúc kéo dây (frame/giây)")]
        public float fps = 12f;
    }

    public Stance ground = new Stance();
    public Stance air = new Stance();
    public Walk walk = new Walk();

    public Stance Get(bool airborne) => airborne ? air : ground;

    public bool HasWalk => walk.bodies.Length > 0 && walk.shoulders.Length == walk.bodies.Length
        && walk.draw.Length == ground.angles.Length * ground.drawSteps && walk.release.Length == ground.angles.Length * ground.releaseSteps;

    public Sprite WalkOverlay(bool release, float deg, float t)
    {
        int a = ground.NearestAngleIndex(deg);
        if (release)
        {
            int steps = Mathf.Max(1, ground.releaseSteps);
            int step = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(t) * steps), 0, steps - 1);
            return walk.release[a * steps + step];
        }
        int ds = Mathf.Max(1, ground.drawSteps);
        int d = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(t) * (ds - 1)), 0, ds - 1);
        return walk.draw[a * ds + d];
    }
}

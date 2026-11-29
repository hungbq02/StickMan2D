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

    public Stance ground = new Stance();
    public Stance air = new Stance();

    public Stance Get(bool airborne) => airborne ? air : ground;
}

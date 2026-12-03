using System.Collections.Generic;

// Đếm số lần trúng đòn trong một khoảng thời gian — đủ ngưỡng thì báo phản đòn (EnemyDataSO.counterAttack).
// Không phải MonoBehaviour (test được); thời gian truyền vào (Time.time).
public class EnemyHitCounter
{
    private readonly Queue<float> hits = new Queue<float>();
    private float lastTrigger = float.NegativeInfinity;

    public int Count => hits.Count;

    public void Reset()
    {
        hits.Clear();
        lastTrigger = float.NegativeInfinity;
    }

    // Ghi 1 lần trúng. Trả về true (và xoá đếm) khi: threshold > 0, đủ threshold lần trong window giây,
    // đã qua cooldown kể từ lần phản trước và canTrigger (enemy đang phản được). Chưa phản được thì vẫn giữ đếm.
    public bool Register(float time, int threshold, float window, float cooldown, bool canTrigger = true)
    {
        if (threshold <= 0) return false;
        hits.Enqueue(time);
        while (hits.Count > 0 && time - hits.Peek() > window)
            hits.Dequeue();
        if (!canTrigger || hits.Count < threshold || time - lastTrigger < cooldown) return false;
        hits.Clear();
        lastTrigger = time;
        return true;
    }
}

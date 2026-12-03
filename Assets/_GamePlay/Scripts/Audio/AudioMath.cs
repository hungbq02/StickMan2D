using System.Collections.Generic;
using UnityEngine;

// Phần tính toán thuần của âm thanh (không cần AudioSource) — có EditMode test.
public static class AudioMath
{
    /// <summary>Âm lượng thực của 1 kênh: tắt tiếng => 0, còn lại master × kênh (kẹp 0..1).</summary>
    public static float Effective(float master, float channel, bool mute)
    {
        return mute ? 0f : Mathf.Clamp01(master) * Mathf.Clamp01(channel);
    }

    /// <summary>Chọn clip ngẫu nhiên, không lặp lại clip vừa phát (khi có ≥ 2 clip). -1 = không có clip.</summary>
    public static int PickClipIndex(int count, int lastIndex, float random01)
    {
        if (count <= 0) return -1;
        if (count == 1) return 0;
        random01 = Mathf.Clamp01(random01);
        if (lastIndex < 0 || lastIndex >= count) return Mathf.Min((int)(random01 * count), count - 1);
        int i = Mathf.Min((int)(random01 * (count - 1)), count - 2); // chọn trong count-1 clip còn lại
        return i >= lastIndex ? i + 1 : i;
    }

    /// <summary>Pan trái / phải theo vị trí nguồn so với tâm camera (mép khung hình = ±maxPan).</summary>
    public static float Pan(float sourceX, float listenerX, float halfWidth, float maxPan = 0.6f)
    {
        if (halfWidth <= 0f) return 0f;
        return Mathf.Clamp((sourceX - listenerX) / halfWidth, -1f, 1f) * maxPan;
    }

    /// <summary>Âm lượng theo khoảng cách ngang tới tâm camera: trong khung hình = 1, giảm dần tới 0 ở 2 × nửa khung.</summary>
    public static float DistanceGain(float dx, float halfWidth)
    {
        if (halfWidth <= 0f) return 1f;
        float d = Mathf.Abs(dx) / halfWidth;
        return d <= 1f ? 1f : Mathf.Clamp01(2f - d);
    }
}

// Giới hạn nhịp phát theo từng mã: cùng mã phát lại trong minInterval giây thì bỏ (vd 5 enemy trúng đòn cùng frame => 1 tiếng).
public class SfxRateLimiter
{
    private readonly Dictionary<int, float> lastPlay = new Dictionary<int, float>();

    public bool TryConsume(int id, float now, float minInterval)
    {
        if (lastPlay.TryGetValue(id, out float last) && now - last < minInterval - 1e-4f) return false; // dung sai float: đúng bằng khoảng thì cho phát
        lastPlay[id] = now;
        return true;
    }

    public void Clear() => lastPlay.Clear();
}

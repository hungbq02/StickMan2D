using UnityEngine;

// Rung điện thoại ngắn (FL-05): Android Vibrator theo mili-giây (Handheld.Vibrate quá dài ~0.4s). Bật / tắt lưu PlayerPrefs
// (nút VIBRATION trong Settings / tạm dừng). Editor / PC: không làm gì. Giới hạn nhịp để đòn dồn dập không rung liên tục.
public static class Haptics
{
    private const string Key = "haptics.on";
    private const float MinInterval = 0.06f;
    private static float lastPulse = float.NegativeInfinity;
#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject vibrator;
    private static int sdk = -1;
#endif

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(Key, 1) == 1;
        set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static void Pulse(int milliseconds)
    {
        if (!Enabled || milliseconds <= 0) return;
        float now = Time.unscaledTime;
        if (now - lastPulse < MinInterval) return;
        lastPulse = now;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            if (vibrator == null)
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
            }
            if (vibrator == null) return;
            if (sdk >= 26)
            {
                using (var effect = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var oneShot = effect.CallStatic<AndroidJavaObject>("createOneShot", (long)milliseconds, -1))
                    vibrator.Call("vibrate", oneShot);
            }
            else vibrator.Call("vibrate", (long)milliseconds);
        }
        catch (System.Exception e) { Debug.LogWarning("[Haptics] " + e.Message); }
#endif
    }

    // Không gọi: chỉ để Unity thấy tham chiếu Handheld.Vibrate và tự thêm quyền VIBRATE vào manifest Android
    private static void PermissionMarker() => Handheld.Vibrate();
}

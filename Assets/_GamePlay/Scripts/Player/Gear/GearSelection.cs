using System;
using UnityEngine;

// Bộ trang bị đang mặc (EQ-02, hiện chỉ để xem — chưa có cửa hàng / chỉ số). Lưu PlayerPrefs, trống = không mặc.
public static class GearSelection
{
    private const string Key = "gear.set";

    public static event Action Changed;

    public static string CurrentId => PlayerPrefs.GetString(Key, "");

    public static GearSet Current
    {
        get
        {
            string id = CurrentId;
            if (string.IsNullOrEmpty(id)) return null;
            GearLibrary library = GearLibrary.Load();
            return library != null ? library.Find(id) : null;
        }
    }

    public static void Set(string id)
    {
        id ??= "";
        GearSet previous = Current;
        PlayerPrefs.SetString(Key, id);
        Changed?.Invoke(); // người nghe đổi sprite đang hiện sang bộ mới ngay (không còn giữ sprite skin bộ cũ)
        // Đổi bộ => thả skin bộ cũ rồi dọn 1 lần (chỉ lúc đổi, không mỗi frame): texture / atlas bộ cũ ra khỏi RAM
        if (previous != null && previous.id != id)
        {
            previous.ReleaseSkin();
            Resources.UnloadUnusedAssets();
        }
    }

    // Không mặc -> bộ 1 -> bộ 2 -> ... -> không mặc
    public static string Cycle()
    {
        GearLibrary library = GearLibrary.Load();
        if (library == null || library.sets.Length == 0) return "";
        int index = -1;
        for (int i = 0; i < library.sets.Length; i++) if (library.sets[i].id == CurrentId) index = i;
        index++;
        Set(index < library.sets.Length ? library.sets[index].id : "");
        return CurrentId;
    }

    public static string DisplayName
    {
        get { GearSet s = Current; return s != null ? s.displayName : "NONE"; }
    }
}

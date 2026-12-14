using System;
using System.Collections.Generic;
using UnityEngine;

// Trang bị mặc lên player (EQ-02): sprite vẽ bằng code + bảng điểm neo theo từng sprite thân; skin AI vẽ lại (EQ-03).
// Sinh bởi Tools/ArtPipeline/gear.py (không sửa tay) => Resources/Gear/GearLibrary.asset.
[Serializable]
public class GearSet
{
    public string id;
    public string displayName;
    public Sprite helm;      // nhìn nghiêng, tâm sprite = tâm đầu
    public Sprite helmBack;  // frame quay lưng (leo thang): không vành
    public Sprite vest;      // tâm = trọng tâm thân
    public Sprite cape;      // tâm = cổ, bay về sau (trái)

    // Skin (EQ-03): nhân vật AI vẽ lại mặc sẵn bộ đồ, từng frame thân, cùng cỡ / pivot với frame gốc.
    // Bảng skin nằm ở asset riêng GearSkin (Resources/Gear/Skins/<id>), nạp lần đầu dùng — GearLibrary không tham chiếu
    // sprite skin nên chỉ bộ đang mặc nằm trong RAM. Frame không có skin => vẽ trang bị bằng code như EQ-02.
    public int tier = 1;               // 1 thường · 2 hiếm · 3 huyền thoại (bậc cao có FX riêng)
    public SkinFxKind fx;

    [NonSerialized] private GearSkin skin;
    [NonSerialized] private bool skinLoaded; // đã thử nạp (thiếu asset => không Resources.Load lại mỗi frame)

    // Asset skin của bộ (nạp nếu chưa); null nếu bộ không có skin
    public GearSkin Skin
    {
        get
        {
            if (!skinLoaded)
            {
                skinLoaded = true;
                skin = string.IsNullOrEmpty(id) ? null : Resources.Load<GearSkin>(GearSkin.ResourceFolder + id);
            }
            return skin;
        }
    }

    public bool HasSkin => Skin != null && Skin.to.Length > 0;

    // Sprite skin của frame thân gốc; null nếu bộ này không có skin cho frame đó
    public Sprite SkinOf(Sprite source) => source != null && Skin != null ? Skin.Of(source) : null;

    // Bỏ tham chiếu tới asset skin (đổi bộ) — Resources.UnloadUnusedAssets sau đó mới thật sự giải phóng; dùng lại => nạp lại
    public void ReleaseSkin()
    {
        skin = null;
        skinLoaded = false;
    }
}

// Hiệu ứng riêng của skin bậc cao (SkinFx). Asset lưu theo số — thêm giá trị mới ở cuối.
public enum SkinFxKind
{
    None = 0,
    Ember = 1,   // tàn lửa bay lên, tia lửa khi đánh trúng, bóng mờ cam
    Void = 2,    // hào quang tím, khói hư không, bóng mờ tím cả khi chạy, nổ tím khi đánh trúng
}

[Serializable]
public struct GearAnchor
{
    public Sprite sprite;
    public Vector2 head;       // local (đơn vị), so với pivot sprite thân
    public Vector2 headScale;  // bán kính đầu frame / bán kính chuẩn (x, y — đầu co giãn khi nhảy)
    public Vector2 torso;
    public Vector2 neck;
    public float tilt;         // độ, ngược chiều kim đồng hồ (thân ngả về trước = âm)
    public bool back;          // nhân vật quay lưng
}

public class GearLibrary : ScriptableObject
{
    public const string ResourcePath = "Gear/GearLibrary";
    [Tooltip("Mũ nghiêng theo thân với tỉ lệ này (đầu tròn nên không cần nghiêng hết)")]
    public float helmTiltFactor = 0.6f;
    public GearSet[] sets = new GearSet[0];
    public GearAnchor[] anchors = new GearAnchor[0];

    private Dictionary<Sprite, int> lookup;
    private static GearLibrary cached;

    public static GearLibrary Load() => cached != null ? cached : cached = Resources.Load<GearLibrary>(ResourcePath);

    public bool TryGetAnchor(Sprite sprite, out GearAnchor anchor)
    {
        anchor = default;
        if (sprite == null) return false;
        if (lookup == null)
        {
            lookup = new Dictionary<Sprite, int>(anchors.Length);
            for (int i = 0; i < anchors.Length; i++)
                if (anchors[i].sprite != null) lookup[anchors[i].sprite] = i;
        }
        if (!lookup.TryGetValue(sprite, out int index)) return false;
        anchor = anchors[index];
        return true;
    }

    public GearSet Find(string id)
    {
        foreach (GearSet s in sets) if (s.id == id) return s;
        return null;
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

// Skin của MỘT bộ trang bị (EQ-03): from[i] (sprite gốc: thân / lớp phủ tay + vũ khí / mũi tên) => to[i] (frame AI vẽ lại).
// Mỗi bộ một asset ở Resources/Gear/Skins/<id> — chỉ nạp khi bộ đó được mặc (GearSet.SkinOf), bộ khác không chiếm RAM.
// Sinh bởi Tools/ArtPipeline/gear.py (không sửa tay); sprite skin đóng gói trong atlas riêng của bộ (Skins/<id>/<id>.spriteatlas).
public class GearSkin : ScriptableObject
{
    public const string ResourceFolder = "Gear/Skins/";

    public Sprite[] from = new Sprite[0];
    public Sprite[] to = new Sprite[0];

    [NonSerialized] private Dictionary<Sprite, Sprite> map;

    // Sprite skin của sprite gốc; null nếu không có
    public Sprite Of(Sprite source)
    {
        if (source == null) return null;
        if (map == null)
        {
            map = new Dictionary<Sprite, Sprite>(to.Length);
            for (int i = 0; i < from.Length && i < to.Length; i++)
                if (from[i] != null && to[i] != null) map[from[i]] = to[i];
        }
        return map.TryGetValue(source, out Sprite skin) ? skin : null;
    }
}

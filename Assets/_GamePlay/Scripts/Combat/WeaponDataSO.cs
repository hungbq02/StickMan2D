using System;
using System.Collections.Generic;
using UnityEngine;

public enum AttackStyle
{
    Melee,  // combo nhiều đòn, damage qua Hitbox (MeleeAttackHandler)
    Ranged, // cung: giữ để kéo dây, thả để bắn (BowAttackHandler)
}

// Data 1 vũ khí: kiểu đánh, các đòn (combo + trên không), projectile. Thêm vũ khí mới = thêm asset + clip animation.
[CreateAssetMenu(fileName = "NewWeaponData", menuName = "Data/Weapon Data")]
public class WeaponDataSO : ScriptableObject
{
    public WeaponType weaponType;
    public AttackStyle attackStyle = AttackStyle.Melee;

    [Tooltip("Các đòn trên mặt đất theo thứ tự combo (Ranged: 1 phần tử = mũi bắn nhanh / chưa kéo đầy)")]
    public List<AttackDataSO> comboSteps = new List<AttackDataSO>();

    [Tooltip("Đòn trên không")]
    public AttackDataSO airAttack;

    [Header("Ranged (cung)")]
    [Tooltip("Prefab mũi tên")]
    public Arrow projectile;
    [Tooltip("Data mũi kéo đầy dây (xuyên, cắm tường). Kéo dở: damage / knockback nội suy giữa comboSteps[0] và data này")]
    public AttackDataSO chargedShot;
    public BowTuning bow = new BowTuning();

    [Header("Đòn đặc biệt (melee) — data riêng, dùng lại clip có sẵn. Trống data = không có đòn đó")]
    [Tooltip("Bấm đánh lúc đang dash trên đất")]
    public SpecialMove dashAttack = new SpecialMove();
    [Tooltip("Bấm đánh lúc đang slide")]
    public SpecialMove slideAttack = new SpecialMove();
    [Tooltip("Giữ lên + đánh trên đất: hất tung (AttackDataSO.launchUp)")]
    public SpecialMove launcher = new SpecialMove();
    [Tooltip("Giữ xuống + đánh trên không: đập thẳng xuống (clipStep 0 = clip airAttack)")]
    public SpecialMove slam = new SpecialMove();
    [Tooltip("Giữ nút đánh qua hết combo (không nhả): đòn nặng kết chuỗi thay cho quay lại đòn 1")]
    public SpecialMove heavyAttack = new SpecialMove();
    [Tooltip("Combo trên không sau hất tung: data dùng cho mọi bước (clip attack1..N trên đất phát lại trên không); clipStep bỏ qua")]
    public SpecialMove airCombo = new SpecialMove();
}

// Một đòn đặc biệt: data damage / lao tới / huỷ đòn riêng, phát lại clip combo có sẵn (chưa có art riêng)
[Serializable]
public class SpecialMove
{
    public AttackDataSO data;
    [Tooltip("Clip dùng lại: bước combo 1..N (attack{n}_{Weapon}); 0 = clip trên không (airAttack_{Weapon})")]
    public int clipStep = 1;

    public bool IsSet => data != null;
}

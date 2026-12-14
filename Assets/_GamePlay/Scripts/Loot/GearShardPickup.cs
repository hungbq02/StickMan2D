using UnityEngine;

// Mảnh trang bị (EQ-07) rơi từ quái / boss: hút về player, nhặt => GearInventory.Shards (+value, lưu ngay). Dùng chung mọi bộ.
public class GearShardPickup : Pickup
{
    [SerializeField] private int value = 1;

    protected override bool WantsCollect(PlayerController player) => true;

    protected override bool Collect(PlayerController player)
    {
        GearInventory.AddShards(value);
        Sfx.Play(SfxId.PickupCoin, transform.position);
        return true;
    }
}

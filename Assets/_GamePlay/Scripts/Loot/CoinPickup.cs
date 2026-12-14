using UnityEngine;

// Xu rơi từ enemy: luôn hút về player, nhặt => PlayerController.Coins (+value).
public class CoinPickup : Pickup
{
    [SerializeField] private int value = 1;

    /// <summary>Số xu của đồng này (DropLoot đặt mỗi lần spawn từ pool: xu gộp theo hệ số màn, EC-01); to hơn khi giá trị lớn.</summary>
    public int Value
    {
        get => value;
        set
        {
            this.value = Mathf.Max(1, value);
            transform.localScale = Vector3.one * Mathf.Min(1.6f, 1f + 0.12f * (this.value - 1));
        }
    }

    protected override bool WantsCollect(PlayerController player) => player.Coins != null;

    protected override bool Collect(PlayerController player)
    {
        if (player.Coins == null) return false;
        player.Coins.Add(value);
        Sfx.Play(SfxId.PickupCoin, transform.position);
        return true;
    }
}

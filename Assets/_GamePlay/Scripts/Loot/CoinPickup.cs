using UnityEngine;

// Xu rơi từ enemy: luôn hút về player, nhặt => PlayerController.Coins (+value).
public class CoinPickup : Pickup
{
    [SerializeField] private int value = 1;

    protected override bool WantsCollect(PlayerController player) => player.Coins != null;

    protected override bool Collect(PlayerController player)
    {
        if (player.Coins == null) return false;
        player.Coins.Add(value);
        Sfx.Play(SfxId.PickupCoin, transform.position);
        return true;
    }
}

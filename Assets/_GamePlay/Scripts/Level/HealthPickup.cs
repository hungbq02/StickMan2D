using UnityEngine;

// Bình máu rơi từ thùng / enemy: bật ra, rơi xuống đất rồi lơ lửng nhấp nhô (Pickup), player chạm / hút tới => cất vào túi
// (PotionPouch, uống bằng nút bình máu) rồi về pool; túi đầy thì hồi máu ngay như cũ; túi đầy + đầy máu => nằm chờ, không hút.
public class HealthPickup : Pickup
{
    [SerializeField] private int heal = 25;

    protected override bool WantsCollect(PlayerController player) =>
        player.Health != null && ((player.Potions != null && !player.Potions.IsFull) || player.Health.Current < player.Health.Max);

    protected override bool Collect(PlayerController player)
    {
        if (player.Health == null) return false;
        if (player.Potions == null || !player.Potions.TryAdd(heal))
        {
            if (player.Health.Current >= player.Health.Max) return false;
            player.Health.Heal(heal);
        }
        Sfx.Play(SfxId.PickupHealth, transform.position);
        return true;
    }
}

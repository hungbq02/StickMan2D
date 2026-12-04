using UnityEngine;

// Bùa sức mạnh: nhặt => damage player ×multiplier trong duration giây (PlayerController.Power, HUD hiện icon + vòng thời gian).
public class PowerCharmPickup : Pickup
{
    [SerializeField] private float multiplier = 1.5f;
    [SerializeField] private float duration = 10f;

    protected override bool WantsCollect(PlayerController player) => player.Power != null;

    protected override bool Collect(PlayerController player)
    {
        if (player.Power == null) return false;
        player.Power.Activate(Time.time, duration, multiplier);
        Sfx.Play(SfxId.PickupPower, transform.position);
        Vector2 center = player.Collider != null ? (Vector2)player.Collider.bounds.center : (Vector2)player.transform.position;
        ComboFx.ChargeBurst(center, player.FacingDirection);
        return true;
    }
}

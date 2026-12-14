using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.InputSystem;
#endif

// Phím cheat khi test: F1 Fighter · F2 Sword · F3 Bow · F4 đổi bộ trang bị (EQ-02) · F5 đổi cấp bộ 1..5 (EQ-04).
// Class luôn tồn tại (component gắn trong scene không bị "missing script" ở release),
// nhưng toàn bộ logic chỉ có trong Editor / Development Build.
public class DebugCheatPanel : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [Tooltip("Để trống => tự tìm PlayerController trong scene")]
    [SerializeField] private PlayerController player;

    private void Awake()
    {
        if (player == null)
            player = FindObjectOfType<PlayerController>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || player == null) return;

        if (keyboard.f1Key.wasPressedThisFrame)
            player.WeaponManager.SetWeaponType(WeaponType.Fighter);
        else if (keyboard.f2Key.wasPressedThisFrame)
            player.WeaponManager.SetWeaponType(WeaponType.Sword);
        else if (keyboard.f3Key.wasPressedThisFrame)
            player.WeaponManager.SetWeaponType(WeaponType.Bow);
        else if (keyboard.f4Key.wasPressedThisFrame)
            Debug.Log("[Cheat] Trang bị: " + (GearSelection.Cycle() is { Length: > 0 } id ? id : "không"));
        else if (keyboard.f5Key.wasPressedThisFrame)
        {
            GearSelection.SetLevel(GearSelection.Level % GearBonus.MaxLevel + 1);
            Debug.Log("[Cheat] Cấp trang bị: " + GearSelection.Describe());
        }
    }
#endif
}

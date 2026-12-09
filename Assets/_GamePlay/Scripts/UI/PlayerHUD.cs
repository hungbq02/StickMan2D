using Kore.Utils.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HUD player: thanh máu (fill chạy mượt, đổi màu theo %) + vũ khí đang cầm + nút bình máu + xu / bùa (LootHUD)
// + bộ đếm combo (ComboHUD) + cửa hàng nâng cấp ở đền (UpgradeShop) + gợi ý lần đầu (TutorialHints) + tạm dừng (PauseMenu)
// (dựng lúc chạy).
// Nghe event, không poll Health.
public class PlayerHUD : MonoBehaviour
{
    [Tooltip("Để trống => tự tìm PlayerController trong scene")]
    [SerializeField] private PlayerController player;

    [Header("Health")]
    [SerializeField] private Image healthFill;          // Image Type = Filled, Horizontal
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private Gradient healthColor;
    [Tooltip("Tốc độ fill chạy tới giá trị mới (phần / giây)")]
    [SerializeField] private float fillSpeed = 2f;

    [Header("Weapon")]
    [SerializeField] private TextMeshProUGUI weaponText;

    [Header("Nút bình máu (dựng lúc chạy, neo góc phải dưới như cụm nút cảm ứng)")]
    [Tooltip("Object cha của nút (tìm theo tên con của HUD)")]
    [SerializeField] private string potionParent = "SafeAreaPanel";
    [Tooltip("Nền nút (vòng tròn trơn, icon bình máu vẽ đè lên)")]
    [SerializeField] private Sprite potionButtonSprite;
    [Tooltip("Nút có sẵn để lấy màu / tỉ lệ ảnh (cùng kiểu với các nút khác)")]
    [SerializeField] private string potionStyleFrom = "BtnSwap";
    [SerializeField] private Vector2 potionButtonPosition = new Vector2(-680f, 340f);
    [SerializeField] private float potionButtonSize = 120f;

    [Header("Xu + bùa sức mạnh (LootHUD, dựng lúc chạy dưới tên vũ khí)")]
    [SerializeField] private string lootParent = "PlayerStatus";
    [SerializeField] private Vector2 lootPosition = new Vector2(103f, -244f);
    [SerializeField] private float lootHeight = 52f;

    private Health health;
    private float targetFill = 1f;

    private void Awake()
    {
        if (player == null)
            player = FindObjectOfType<PlayerController>();
    }

    // Start (không phải OnEnable): chạy sau Awake của PlayerController => WeaponManager đã sẵn
    private void Start()
    {
        if (player == null) return;

        health = player.GetComponent<Health>();
        if (health != null)
        {
            health.OnHealthChanged += HandleHealthChanged;
            HandleHealthChanged(health.Current, health.Max);
            if (healthFill != null) healthFill.fillAmount = targetFill; // không chạy hiệu ứng lúc mở
        }

        player.WeaponManager.OnWeaponChanged += HandleWeaponChanged;
        HandleWeaponChanged(player.WeaponManager.CurrentType);
        CreatePotionButton();
        CreateLootHUD();
        CreateUpgradeShop();
    }

    // Cửa hàng nâng cấp ở đền (UP-01), gợi ý lần đầu, tạm dừng: phủ toàn vùng an toàn
    private void CreateUpgradeShop()
    {
        var parent = FindChild(transform, potionParent) as RectTransform;
        if (parent == null) return;
        TMP_FontAsset font = healthText != null ? healthText.font : null;
        if (health != null) LowHealthVignette.Create(parent, health);
        ComboHUD.Create(parent, player, font);
        TutorialHints.Create(parent, player, font); // trước => bảng cửa hàng / tạm dừng phủ lên dải gợi ý
        UpgradeShop.Create(parent, player, font, null);
        PauseMenu.Create(parent, font); // sau cùng => bảng tạm dừng phủ lên trên
    }

    private void CreateLootHUD()
    {
        var parent = FindChild(transform, lootParent) as RectTransform;
        if (parent == null)
        {
            Debug.LogWarning($"[PlayerHUD] Không thấy '{lootParent}' — bỏ qua HUD xu");
            return;
        }
        var registry = Service.Get<PrefabRegistrySO>();
        Sprite coin = UiKit.Skin != null && UiKit.Skin.coin != null ? UiKit.Skin.coin // icon xu AS-11
            : SpriteOf(registry != null ? registry.coinPickup : null);
        Sprite charm = SpriteOf(registry != null ? registry.powerCharmPickup : null);
        LootHUD.Create(parent, player, lootPosition, lootHeight, coin, charm, potionButtonSprite, healthText != null ? healthText.font : null);
    }

    private static Sprite SpriteOf(Component prefab)
    {
        SpriteRenderer sr = prefab != null ? prefab.GetComponentInChildren<SpriteRenderer>() : null;
        return sr != null ? sr.sprite : null;
    }

    private void CreatePotionButton()
    {
        var parent = FindChild(transform, potionParent) as RectTransform;
        if (parent == null)
        {
            Debug.LogWarning($"[PlayerHUD] Không thấy '{potionParent}' — bỏ qua nút bình máu");
            return;
        }
        Transform styleSource = FindChild(transform, potionStyleFrom);
        var registry = Service.Get<PrefabRegistrySO>();
        SpriteRenderer potionArt = registry != null && registry.healthPickup != null
            ? registry.healthPickup.GetComponentInChildren<SpriteRenderer>() : null;
        Image style = styleSource != null ? styleSource.GetComponent<Image>() : null;
        PotionButton.Create(parent, player, potionButtonSprite != null ? potionButtonSprite : style != null ? style.sprite : null,
            style != null ? style.color : Color.white, potionArt != null ? potionArt.sprite : null, healthText != null ? healthText.font : null,
            potionButtonPosition, potionButtonSize);
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform child in root)
        {
            if (child.name == name) return child;
            Transform found = FindChild(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private void OnDestroy()
    {
        if (health != null)
            health.OnHealthChanged -= HandleHealthChanged;
        if (player != null && player.WeaponManager != null)
            player.WeaponManager.OnWeaponChanged -= HandleWeaponChanged;
    }

    private void Update()
    {
        if (healthFill == null || Mathf.Approximately(healthFill.fillAmount, targetFill)) return;

        healthFill.fillAmount = Mathf.MoveTowards(healthFill.fillAmount, targetFill, fillSpeed * Time.unscaledDeltaTime);
        healthFill.color = healthColor.Evaluate(healthFill.fillAmount);
    }

    private void HandleHealthChanged(int current, int max)
    {
        targetFill = max > 0 ? (float)current / max : 0f;
        if (healthText != null)
            healthText.SetText("{0}/{1}", current, max);
        if (healthFill != null)
            healthFill.color = healthColor.Evaluate(healthFill.fillAmount);
    }

    private void HandleWeaponChanged(WeaponType weaponType)
    {
        if (weaponText != null)
            weaponText.SetText(weaponType.ToString());
    }
}

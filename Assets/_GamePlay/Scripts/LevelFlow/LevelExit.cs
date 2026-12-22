using System.Collections;
using Kore.Utils.Core;
using UnityEngine;

// Cổng ra cuối màn: khoá (mờ) tới khi boss của màn bị hạ (BossEncounter.Ended + boss hết máu).
// BossEncounter.Ended còn bắn khi player chết giữa trận => phải kiểm boss đã chết thật.
// Player bước vào cổng đã mở => thông báo qua màn rồi nạp scene kế.
[RequireComponent(typeof(Collider2D))]
public class LevelExit : MonoBehaviour
{
    [SerializeField] private SpriteRenderer body;
    [SerializeField] private Color lockedColor = new Color(0.35f, 0.35f, 0.4f, 0.6f);
    [SerializeField] private float loadDelay = 2.5f;

    private BossEncounter encounter;
    private LevelLayout layout;
    private LevelMessageUI message;
    private bool used;
    private AttachedFx portal;

    public bool Unlocked { get; private set; }

    public void Init(LevelLayout levelLayout, BossEncounter bossEncounter, SpriteRenderer sprite, LevelMessageUI ui)
    {
        layout = levelLayout;
        encounter = bossEncounter;
        body = sprite;
        message = ui;
        GetComponent<Collider2D>().isTrigger = true;
        // không có boss (scene thiếu) => mở luôn để vẫn qua màn được
        SetUnlocked(encounter == null);
    }

    private void OnEnable() => BossEncounter.Ended += HandleEnded;
    private void OnDisable() => BossEncounter.Ended -= HandleEnded;

    private void HandleEnded(BossEncounter e)
    {
        if (Unlocked || e != encounter || e.Boss == null || e.Boss.Health == null || e.Boss.Health.IsAlive) return;
        SetUnlocked(true);
        if (message != null) message.Show("", "The exit is open  >>", 2.5f);
    }

    public void SetUnlocked(bool on)
    {
        Unlocked = on;
        if (body != null) body.color = on ? Color.white : lockedColor;
        ShowPortal(on);
    }

    // Xoáy ở giữa cổng khi mở (PL-01; art cao 2.6u ở cỡ 1), vẽ đè lên cổng
    private void ShowPortal(bool on)
    {
        if (!on)
        {
            if (portal != null && portal.Target == transform) portal.Release();
            portal = null;
            return;
        }
        if (portal != null || body == null) return;
        var reg = Service.Get<PrefabRegistrySO>();
        if (reg == null || reg.portalFx == null) return;
        Bounds b = body.bounds;
        float scale = Mathf.Clamp(b.size.y * 0.75f / 2.6f, 0.3f, 1.5f);
        portal = AttachedFx.Spawn(reg.portalFx, transform, b.center - transform.position, scale);
        var sr = portal.GetComponent<SpriteRenderer>();
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + 1;
        sr.color = new Color(1f, 0.85f, 0.6f, 0.9f); // art xám => ánh vàng cam theo đền / lửa
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!Unlocked || used) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDead) return;
        used = true;
        StartCoroutine(Complete(player));
    }

    private IEnumerator Complete(PlayerController player)
    {
        player.Damageable.SetInvulnerable(loadDelay + 5f); // không chết vì đạn / bom còn bay trong lúc chờ nạp
        bool final = layout != null && layout.finalLevel;
        LevelProgress.MarkCleared(gameObject.scene.name); // mở màn kế ở menu
        if (message != null)
        {
            if (final) message.Show("VICTORY!", "Thanks for playing", 0f);
            else message.Show("LEVEL COMPLETE", layout != null ? layout.subtitle : "", 0f);
        }
        yield return new WaitForSecondsRealtime(final ? loadDelay * 2f : loadDelay);
        string next = layout != null ? layout.nextScene : null;
        // màn cuối => về menu chính (nếu có trong build), không thì nạp nextScene như cũ
        if (final && Application.CanStreamedLevelBeLoaded(LevelProgress.MenuScene)) LevelBootstrap.LoadScene(LevelProgress.MenuScene);
        else if (!string.IsNullOrEmpty(next)) LevelBootstrap.LoadScene(next);
    }
}

using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Cảm giác chơi (FL-01..04) trên SampleScene: nhả nút nhảy sớm => nhảy thấp, kẹp tốc độ rơi, quái nháy khi trúng, viền máu thấp.
public class FeelPlayTests
{
    private PlayerController player;
    private PlayerInputHandler input;
    private static readonly BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        input = player.InputHandler;
        Vector2 open = new Vector2(4f, player.Rigidbody.position.y);
        player.Rigidbody.position = open; player.transform.position = open;
        yield return new WaitForSeconds(0.6f);
    }

    private void SetProp(string name, float v) => typeof(PlayerInputHandler).GetProperty(name).GetSetMethod(true).Invoke(input, new object[] { v });

    private IEnumerator JumpPeak(bool releaseEarly)
    {
        float y0 = player.Rigidbody.position.y, peak = y0;
        typeof(PlayerInputHandler).GetField("jumpPressedTime", Priv).SetValue(input, Time.time);
        SetProp("LastJumpPressTime", Time.time);
        for (float end = Time.time + 1.2f; Time.time < end;)
        {
            yield return null;
            if (releaseEarly && player.Rigidbody.velocity.y > 0f && input.LastJumpReleaseTime < input.LastJumpPressTime) SetProp("LastJumpReleaseTime", Time.time);
            peak = Mathf.Max(peak, player.Rigidbody.position.y);
        }
        yield return new WaitForSeconds(0.4f);
        Assert.IsTrue(player.GroundCheck.IsGrounded);
        Debug.Log($"[FeelPlayTests] releaseEarly={releaseEarly} peak={peak - y0:F2}");
        yield return peak - y0;
    }

    [UnityTest]
    public IEnumerator EarlyRelease_JumpsLower()
    {
        float full = 0f, low = 0f;
        var a = JumpPeak(false);
        while (a.MoveNext()) { if (a.Current is float f) full = f; else yield return a.Current; }
        var b = JumpPeak(true);
        while (b.MoveNext()) { if (b.Current is float f) low = f; else yield return b.Current; }
        Assert.Greater(full, 1.8f, "giữ nút = nhảy cao như cũ");
        Assert.Less(low, full * 0.75f, "nhả sớm = thấp hơn rõ");
    }

    [UnityTest]
    public IEnumerator Fall_IsClampedToMaxFallSpeed()
    {
        Vector2 up = player.Rigidbody.position + Vector2.up * 12f;
        player.Rigidbody.position = up; player.transform.position = up;
        float minVy = 0f;
        for (int i = 0; i < 60 && !player.GroundCheck.IsGrounded; i++)
        {
            yield return new WaitForFixedUpdate();
            minVy = Mathf.Min(minVy, player.Rigidbody.velocity.y);
        }
        Assert.GreaterOrEqual(minVy, -player.stats.maxFallSpeed - 0.6f, "không rơi nhanh quá maxFallSpeed (+1 bước trọng lực)");
    }

    [UnityTest]
    public IEnumerator EnemyFlashes_AndLowHealthVignetteShows()
    {
        EnemyController enemy = null;
        foreach (var e in Object.FindObjectsOfType<EnemyController>(true)) if (e.name.StartsWith("MeleeEnemy")) enemy = e;
        // quái trong LevelContent có eliteChance: tinh anh => viền màu nhấp nháy theo thời gian làm lệch phép so màu (test chập chờn)
        enemy.gameObject.SetActive(false);
        typeof(EnemyController).GetField("eliteChance", Priv).SetValue(enemy, 0f);
        typeof(EnemyController).GetField("forceElite", Priv).SetValue(enemy, false);
        // đưa quái ra khoảng trống test (x 0–14): đứng trong LevelContent thì rìu / gai (chạy theo Time.time) có thể trúng nó
        // giữa lúc chờ => nháy đỏ lại, test chập chờn theo độ dài cả bộ test
        Vector2 open = (Vector2)player.transform.position + new Vector2(2.5f, 0.5f);
        enemy.transform.position = open;
        enemy.gameObject.SetActive(true); enemy.enabled = false;
        enemy.Rigidbody.position = open;
        Assert.IsFalse(enemy.IsElite);
        var sr = enemy.GetComponentInChildren<SpriteRenderer>();
        Color before = sr.color;
        enemy.Damageable.TakeDamage(new AttackData(1, 0f, 0f, 1f, 0f, 0f, AttackEffect.None, player.transform.position) { sourceTeam = Team.Player });
        Assert.Less(sr.color.g, before.g - 0.2f, "nháy đỏ khi trúng");
        yield return new WaitForSeconds(0.3f);
        // AI vẫn tắt (bật thì quái đuổi + tô báo hiệu đòn): gọi 1 nhịp Update như frame thường
        typeof(EnemyController).GetMethod("Update", Priv).Invoke(enemy, null);
        Assert.AreEqual(before.g, sr.color.g, 0.05f, "hết nháy về màu cũ");

        var vignette = Object.FindObjectOfType<LowHealthVignette>(true);
        Assert.IsNotNull(vignette, "PlayerHUD dựng LowHealthVignette");
        Assert.AreEqual(0f, vignette.Strength, 1e-3f);
        player.Health.SetMaxHealth(player.Health.Max, false);
        player.Health.TakeDamage(player.Health.Max - 5);
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.Greater(vignette.Strength, 0.1f, "máu ≤ 25% => viền đỏ");
    }
}

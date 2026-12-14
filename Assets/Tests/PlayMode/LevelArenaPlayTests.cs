using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Màn dựng từ json (Level1..Level4 thật): đấu trường boss dựng bằng code (trigger + boss dời vào, cột đá chìm -> trồi -> hạ),
// bệ một chiều nhảy xuyên từ dưới lên rồi đứng được.
public class LevelArenaPlayTests
{
    private PlayerController player;
    private LevelBuilder builder;

    private IEnumerator Load(string scene)
    {
        LogAssert.ignoreFailingMessages = true;
        LevelBootstrap.LoadScene(scene);
        yield return null;
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        player = Object.FindObjectOfType<PlayerController>();
        builder = Object.FindObjectOfType<LevelBuilder>();
        Assert.IsNotNull(builder, $"{scene}: LevelBootstrap phải dựng LevelBuilder");
    }

    private void Teleport(Vector2 p)
    {
        player.Rigidbody.position = p;
        player.transform.position = p;
        player.Rigidbody.velocity = Vector2.zero;
    }

    [UnityTest]
    public IEnumerator Arena_BuiltFromLayout_PillarsHidden([Values("Level1", "Level2", "Level3", "Level4", "Level5", "Level6", "Level7", "Level8")] string scene)
    {
        yield return Load(scene);
        var layout = builder.Layout;
        var encounter = builder.Encounter;
        Assert.IsNotNull(encounter, "phải giữ BossEncounter của boss màn");
        Assert.AreEqual(layout.ArenaTriggerX, encounter.transform.position.x, 0.01f, "trigger dời vào đấu trường");
        Assert.AreEqual(layout.ArenaBossX, encounter.Boss.transform.position.x, 0.01f, "boss dời vào đấu trường");
        Assert.IsNotNull(builder.Pillars);
        Assert.AreEqual(2, builder.Pillars.Count);
        Assert.IsFalse(builder.Pillars.Solid, "cột chưa vào trận phải chìm, không chặn");
        Assert.AreEqual(0f, builder.Pillars.Progress);
    }

    // LV-05: màn 3 / 4 trong build, dựng đủ 2 cổng có bia, player ở điểm xuất phát, bầu trời theo theme
    [UnityTest]
    public IEnumerator LaterLevels_Build_GatesWired_ThemeApplied([Values("Level3", "Level4", "Level5", "Level6", "Level7", "Level8")] string scene)
    {
        Assert.IsTrue(Application.CanStreamedLevelBeLoaded(scene), $"{scene} phải có trong Build Settings");
        yield return Load(scene);
        var layout = builder.Layout;
        Assert.AreEqual(scene, layout.id);
        Assert.AreEqual(layout.startX, player.transform.position.x, 0.6f, "player dời về điểm xuất phát");
        Assert.AreEqual(2, Object.FindObjectsOfType<Gate>().Length, "2 câu đố bia / cổng");
        Assert.AreEqual(2, Object.FindObjectsOfType<BowTarget>().Length);
        Assert.AreEqual(layout.PlacementsOf("CheckpointShrine").Count(), Object.FindObjectsOfType<CheckpointShrine>().Length);
        var theme = LevelRegistrySO.Load().FindTheme(layout.theme);
        Assert.IsNotNull(theme);
        var sky = Object.FindObjectsOfType<ParallaxLayer>().Select(l => l.GetComponent<SpriteRenderer>())
            .FirstOrDefault(sr => sr != null && sr.name == "Sky");
        Assert.IsNotNull(sky, "scene phải có lớp nền Sky");
        Assert.AreEqual(theme.sky, sky.sprite, "bầu trời theo theme");
    }

    [UnityTest]
    public IEnumerator Pillars_RiseOnEncounter_SinkWhenPlayerDies()
    {
        yield return Load("Level1");
        var layout = builder.Layout;
        var pillars = builder.Pillars;
        Teleport(new Vector2(layout.ArenaTriggerX, LevelLayout.ArenaFloorY + LevelLayout.PlayerPivotHeight));

        for (float end = Time.time + 2f; Time.time < end && !pillars.Raised;) yield return null;
        Assert.IsTrue(builder.Encounter.InProgress, "bước vào trigger phải bắt đầu trận");
        Assert.IsTrue(pillars.Raised && pillars.Solid, "cột phải trồi lên hết và chặn");
        foreach (var box in pillars.GetComponentsInChildren<BoxCollider2D>())
        {
            Assert.IsTrue(box.enabled);
            Assert.Greater(box.bounds.max.y, LevelLayout.ArenaFloorY + 6f, "cột cao chắn đường");
            Assert.AreEqual(10, box.gameObject.layer, "layer Wall như tường đấu trường cũ");
        }
        float left = pillars.GetComponentsInChildren<BoxCollider2D>().Min(b => b.bounds.max.x);
        Assert.AreEqual(layout.arenaMinX, left, 0.1f, "mép trong cột trái = arenaMinX");

        player.Health.TakeDamage(player.Health.Current);
        for (float end = Time.time + 3f; Time.time < end && pillars.Progress > 0f;) yield return null;
        Assert.AreEqual(0f, pillars.Progress, "player chết => trận reset, cột hạ");
        Assert.IsFalse(pillars.Solid);
    }

    [UnityTest]
    public IEnumerator OneWayPlatform_JumpThroughFromBelow_LandsOnTop()
    {
        yield return Load("Level1");
        var platform = builder.GetComponentsInChildren<PlatformEffector2D>().Select(e => e.GetComponent<Collider2D>()).First();
        Assert.IsTrue(platform.usedByEffector);
        float cx = platform.bounds.min.x + 0.5f; // lệch khỏi hũ đặt giữa bệ
        var below = builder.Layout.terrain.First(t => t.type == TerrainPiece.Ground && t.x0 <= cx && t.x1 >= cx);
        Teleport(new Vector2(cx, below.top + LevelLayout.PlayerPivotHeight + 0.05f));
        yield return new WaitForSeconds(0.3f);
        Assert.IsTrue(player.GroundCheck.IsGrounded, "đứng trên nền dưới bệ");

        player.GetComponent<PlayerStateMachine>().ChangeState(player.States.Jump);
        bool wasAirborne = false;
        for (float end = Time.time + 1.5f; Time.time < end; )
        {
            yield return null;
            if (!player.GroundCheck.IsGrounded) wasAirborne = true;
            else if (wasAirborne && player.Rigidbody.velocity.y <= 0.01f) break;
            Assert.IsFalse(player.GroundCheck.IsTouchingWall, "cạnh / mặt dưới bệ không phải tường");
        }
        Assert.IsTrue(wasAirborne, "phải rời đất khi nhảy");
        Assert.IsTrue(player.GroundCheck.IsGrounded, "phải đáp xuống");
        Assert.GreaterOrEqual(player.GroundCheck.FeetPosition.y, platform.bounds.max.y - 0.1f, "phải đứng trên mặt bệ (nhảy xuyên từ dưới lên)");
    }

    [UnityTest]
    public IEnumerator OneWayPlatform_DownJump_DropsThrough()
    {
        yield return Load("Level1");
        var platform = builder.GetComponentsInChildren<PlatformEffector2D>().Select(e => e.GetComponent<Collider2D>()).First();
        float cx = platform.bounds.min.x + 0.5f;
        Teleport(new Vector2(cx, platform.bounds.max.y + LevelLayout.PlayerPivotHeight + 0.05f));
        yield return new WaitForSeconds(0.4f);
        Assert.AreSame(platform, player.GroundCheck.OneWayUnderfoot, "đứng trên bệ một chiều");
        var input = player.GetComponent<PlayerInputHandler>();
        typeof(PlayerInputHandler).GetProperty("MoveInput").GetSetMethod(true).Invoke(input, new object[] { Vector2.down });
        typeof(PlayerInputHandler).GetField("jumpPressedTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(input, Time.time);
        yield return new WaitForSeconds(0.6f);
        typeof(PlayerInputHandler).GetProperty("MoveInput").GetSetMethod(true).Invoke(input, new object[] { Vector2.zero });
        Assert.Less(player.GroundCheck.FeetPosition.y, platform.bounds.min.y, "xuống + nhảy => rơi xuyên xuống dưới bệ");
        Assert.IsTrue(player.GroundCheck.IsGrounded, "đáp xuống nền bên dưới");
        yield return new WaitForSeconds(0.3f);
        Assert.IsFalse(Physics2D.GetIgnoreCollision(player.Collider, platform), "hết thời gian thì va chạm lại với bệ");
    }

    [Test]
    public void Arrow_OneWay_BlocksOnlyFromAbove()
    {
        Assert.IsTrue(Arrow.BlocksOneWay(Vector2.up));
        Assert.IsFalse(Arrow.BlocksOneWay(Vector2.down), "bắn từ dưới lên: bay xuyên");
        Assert.IsFalse(Arrow.BlocksOneWay(Vector2.left), "trúng cạnh bệ: bay xuyên");
    }
}

using NUnit.Framework;

// Tiến độ báo hiệu đòn enemy (rung tăng dần): EnemyAttackState.TelegraphProgress
public class TelegraphTests
{
    [Test] public void Start_IsZero() => Assert.AreEqual(0f, EnemyAttackState.TelegraphProgress(0.5f, 0.5f));
    [Test] public void Half() => Assert.AreEqual(0.5f, EnemyAttackState.TelegraphProgress(0.25f, 0.5f), 1e-5f);
    [Test] public void End_ClampedToOne() => Assert.AreEqual(1f, EnemyAttackState.TelegraphProgress(-0.1f, 0.5f));
    [Test] public void NoTelegraph_IsOne() => Assert.AreEqual(1f, EnemyAttackState.TelegraphProgress(0f, 0f));
}

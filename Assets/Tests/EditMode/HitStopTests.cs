using NUnit.Framework;

// Hit-stop theo đòn (HitFeedback.StopFor): riêng của đòn > mặc định; chí mạng không ngắn hơn mức chí mạng
public class HitStopTests
{
    private static AttackData Data(float stop, bool crit) => new AttackData { hitStop = stop, isCritical = crit };

    [Test] public void NoOwnStop_UsesDefault() => Assert.AreEqual(0.06f, HitFeedback.StopFor(Data(0f, false), 0.06f, 0.11f));
    [Test] public void OwnStop_Overrides() => Assert.AreEqual(0.1f, HitFeedback.StopFor(Data(0.1f, false), 0.06f, 0.11f));
    [Test] public void Crit_AtLeastCritStop() => Assert.AreEqual(0.11f, HitFeedback.StopFor(Data(0.08f, true), 0.06f, 0.11f));
    [Test] public void Crit_KeepsLongerOwnStop() => Assert.AreEqual(0.14f, HitFeedback.StopFor(Data(0.14f, true), 0.06f, 0.11f));
}

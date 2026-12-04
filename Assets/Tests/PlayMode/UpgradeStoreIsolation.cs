using NUnit.Framework;

// Mọi PlayMode test dùng kho xu / nâng cấp trong bộ nhớ: không đọc nâng cấp đã mua khi chơi thử (damage / máu lệch),
// không ghi xu nhặt được trong test vào save thật.
[SetUpFixture]
public class UpgradeStoreIsolation
{
    private System.Func<IUpgradeStore> previous;

    [OneTimeSetUp]
    public void Isolate()
    {
        previous = PlayerController.UpgradeStoreFactory;
        PlayerController.UpgradeStoreFactory = () => new MemoryUpgradeStore();
    }

    [OneTimeTearDown]
    public void Restore() => PlayerController.UpgradeStoreFactory = previous;
}

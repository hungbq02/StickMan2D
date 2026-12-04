// Mã âm thanh hiệu ứng. Asset (AudioLibrary) serialize theo SỐ => mỗi giá trị giữ số cố định, thêm mới = số mới, không dùng lại số cũ.
public enum SfxId
{
    None = 0,
    Jump = 1,
    Land = 2,
    Dash = 3,
    Slide = 4,
    Footstep = 5,
    SwordSwing = 6,
    PunchSwing = 7,
    Kick = 8,
    HitFlesh = 9,
    HitCrit = 10,
    HitBlock = 11,
    BowDraw = 12,
    BowFull = 13,
    BowRelease = 14,
    ArrowHitWall = 15,
    ArrowStick = 16,
    EnemyDeath = 17,
    PlayerHurt = 18,
    PlayerDeath = 19,
    Explosion = 20,
    BombThrow = 21,
    FireLoop = 22,
    Spike = 23,
    PendulumWhoosh = 24,
    CrateBreak = 25,
    PotBreak = 26,
    PickupHealth = 27,
    Checkpoint = 28,
    GateOpen = 29,
    BossRoar = 30,
    UiClick = 31,
    SlamImpact = 32,
    SpecialWhoosh = 33,
    PickupCoin = 34,
    PickupPower = 35,
}

// Nhạc nền. Cùng quy tắc số cố định như SfxId.
public enum MusicId
{
    None = 0,
    Level = 1,
    Boss = 2,
}

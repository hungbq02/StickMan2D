using System.Collections.Generic;
using UnityEngine;

// Vừa đi vừa đánh (Fighter / Sword): AttackState báo hướng đi mỗi FixedUpdate (SetWalk). Mỗi LateUpdate, nếu đang đi và frame combo
// Animator vừa đặt có lớp tách sẵn (MeleeWalkSet) => nộp cho CharacterSpriteLayers: thân = thân đi bộ không tay theo nhịp bước,
// lớp phủ = tay + vũ khí của frame combo đó, đặt ở vai. Không đi / frame đá => không nộp => Animator hiện nguyên frame combo.
[RequireComponent(typeof(CharacterSpriteLayers))]
public class MeleeWalkRenderer : MonoBehaviour
{
    [SerializeField] private MeleeWalkSet set;

    private CharacterSpriteLayers layers;
    private readonly Dictionary<Sprite, Sprite> overlayOf = new Dictionary<Sprite, Sprite>();
    private readonly WalkCycle cycle = new WalkCycle();
    private int walkDir;          // +1 đi tới / -1 lùi / 0 đứng (so với hướng mặt)
    private Sprite lastAttackFrame; // phòng khi frame này Animator không ghi lại sprite (thân còn giữ sprite đã nộp)

    public bool IsWalking { get; private set; }
    // Frame combo đang phát bước được không (false = frame đá, chân là vũ khí) — AttackState không cho đi lúc này
    public bool FrameWalkable { get; private set; } = true;

    private void Awake()
    {
        layers = GetComponent<CharacterSpriteLayers>();
        if (set == null) return;
        for (int i = 0; i < set.attackFrames.Length && i < set.overlays.Length; i++)
            if (set.attackFrames[i] != null) overlayOf[set.attackFrames[i]] = set.overlays[i];
    }

    public void SetWalk(int dirRelativeToFacing) => walkDir = dirRelativeToFacing;

    private void OnDisable()
    {
        walkDir = 0;
        IsWalking = false;
    }

    private void LateUpdate()
    {
        IsWalking = false;
        if (set == null || set.body == null || !set.body.IsValid) return;
        Sprite current = layers.SourceSprite;
        if (current != null && overlayOf.ContainsKey(current)) lastAttackFrame = current;
        else if (!IsWalkBody(current)) lastAttackFrame = null; // không phải frame combo (đã rời đòn)
        Sprite overlay = null;
        FrameWalkable = lastAttackFrame == null || (overlayOf.TryGetValue(lastAttackFrame, out overlay) && overlay != null);
        if (walkDir == 0 || overlay == null) return;

        cycle.Advance(walkDir, set.body.fps, set.body.bodies.Length, Time.deltaTime);
        layers.SubmitBody(set.body.bodies[cycle.Frame]);
        layers.SubmitOverlay(BowPoseRenderer.WeaponOverlay, overlay, set.body.shoulders[cycle.Frame]);
        IsWalking = true;
    }

    private bool IsWalkBody(Sprite s)
    {
        if (s == null) return false;
        foreach (var b in set.body.bodies) if (b == s) return true;
        return false;
    }
}

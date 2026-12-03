using System;
using NUnit.Framework;
using UnityEngine;

// Âm thanh (GS-04): phần tính thuần (âm lượng, chọn clip, pan, giới hạn nhịp), tra mã -> clip, asset Resources/AudioLibrary đủ mã;
// juice đòn đặc biệt: đường cong zoom-punch, bảng thông số.
public class AudioAndComboFxTests
{
    // ---------------- AudioMath ----------------

    [Test]
    public void Effective_MuteIsZero_OtherwiseMasterTimesChannelClamped()
    {
        Assert.AreEqual(0f, AudioMath.Effective(1f, 1f, true));
        Assert.AreEqual(0.35f, AudioMath.Effective(0.5f, 0.7f, false), 1e-5f);
        Assert.AreEqual(1f, AudioMath.Effective(2f, 3f, false), 1e-5f);
        Assert.AreEqual(0f, AudioMath.Effective(-1f, 1f, false), 1e-5f);
    }

    [Test]
    public void PickClipIndex_EmptyAndSingle()
    {
        Assert.AreEqual(-1, AudioMath.PickClipIndex(0, -1, 0.5f));
        Assert.AreEqual(0, AudioMath.PickClipIndex(1, 0, 0.99f));
        Assert.AreEqual(0, AudioMath.PickClipIndex(1, -1, 0f));
    }

    [Test]
    public void PickClipIndex_NeverRepeatsLast_AndReachesAllOthers()
    {
        const int count = 3;
        for (int last = 0; last < count; last++)
        {
            var seen = new bool[count];
            for (int k = 0; k <= 100; k++)
            {
                int i = AudioMath.PickClipIndex(count, last, k / 100f);
                Assert.That(i, Is.InRange(0, count - 1));
                Assert.AreNotEqual(last, i, $"lặp clip {last}");
                seen[i] = true;
            }
            for (int i = 0; i < count; i++)
                if (i != last) Assert.IsTrue(seen[i], $"không bao giờ chọn clip {i} (last {last})");
        }
    }

    [Test]
    public void PickClipIndex_NoLast_CoversWholeRange()
    {
        Assert.AreEqual(0, AudioMath.PickClipIndex(3, -1, 0f));
        Assert.AreEqual(2, AudioMath.PickClipIndex(3, -1, 0.999f));
        Assert.AreEqual(2, AudioMath.PickClipIndex(3, -1, 1f));
        Assert.AreEqual(1, AudioMath.PickClipIndex(3, 7, 0.5f)); // last ngoài khoảng = như chưa có
    }

    [Test]
    public void Pan_ClampedToMaxAtScreenEdge()
    {
        Assert.AreEqual(0f, AudioMath.Pan(5f, 5f, 4f), 1e-5f);
        Assert.AreEqual(0.6f, AudioMath.Pan(9f, 5f, 4f), 1e-5f);
        Assert.AreEqual(-0.6f, AudioMath.Pan(-100f, 5f, 4f), 1e-5f);
        Assert.AreEqual(0.3f, AudioMath.Pan(7f, 5f, 4f), 1e-5f);
        Assert.AreEqual(0f, AudioMath.Pan(7f, 5f, 0f));
    }

    [Test]
    public void DistanceGain_FullOnScreen_FadesToZeroAtTwiceHalfWidth()
    {
        Assert.AreEqual(1f, AudioMath.DistanceGain(0f, 5f));
        Assert.AreEqual(1f, AudioMath.DistanceGain(-5f, 5f));
        Assert.AreEqual(0.5f, AudioMath.DistanceGain(7.5f, 5f), 1e-5f);
        Assert.AreEqual(0f, AudioMath.DistanceGain(10f, 5f), 1e-5f);
        Assert.AreEqual(0f, AudioMath.DistanceGain(-50f, 5f));
    }

    // ---------------- giới hạn nhịp ----------------

    [Test]
    public void RateLimiter_BlocksWithinInterval_PerId()
    {
        var limiter = new SfxRateLimiter();
        Assert.IsTrue(limiter.TryConsume(9, 1.00f, 0.05f));
        Assert.IsFalse(limiter.TryConsume(9, 1.03f, 0.05f), "cùng mã trong 50ms");
        Assert.IsTrue(limiter.TryConsume(10, 1.03f, 0.05f), "mã khác không bị chặn");
        Assert.IsTrue(limiter.TryConsume(9, 1.05f, 0.05f), "đủ khoảng => phát lại");
        Assert.IsFalse(limiter.TryConsume(9, 1.06f, 0.05f), "mốc tính lại từ lần phát được");
    }

    [Test]
    public void RateLimiter_ZeroInterval_AlwaysAllows_AndClearResets()
    {
        var limiter = new SfxRateLimiter();
        Assert.IsTrue(limiter.TryConsume(1, 2f, 0f));
        Assert.IsTrue(limiter.TryConsume(1, 2f, 0f));
        Assert.IsTrue(limiter.TryConsume(2, 2f, 10f));
        limiter.Clear();
        Assert.IsTrue(limiter.TryConsume(2, 2.1f, 10f));
    }

    // ---------------- thư viện ----------------

    [Test]
    public void Library_MapsIdToEntry_FirstWinsOnDuplicate_MissingIsNull()
    {
        var lib = ScriptableObject.CreateInstance<AudioLibrarySO>();
        try
        {
            var first = new AudioLibrarySO.SfxEntry { id = SfxId.Jump, volume = 0.3f };
            lib.sfx.Add(first);
            lib.sfx.Add(new AudioLibrarySO.SfxEntry { id = SfxId.Jump, volume = 0.9f });
            lib.music.Add(new AudioLibrarySO.MusicEntry { id = MusicId.Boss, volume = 0.4f });
            lib.Invalidate();
            Assert.AreSame(first, lib.GetSfx(SfxId.Jump));
            Assert.IsNull(lib.GetSfx(SfxId.Explosion));
            Assert.AreEqual(0.4f, lib.GetMusic(MusicId.Boss).volume);
            Assert.IsNull(lib.GetMusic(MusicId.Level));

            var added = new AudioLibrarySO.SfxEntry { id = SfxId.Explosion };
            lib.sfx.Add(added);
            lib.Invalidate();
            Assert.AreSame(added, lib.GetSfx(SfxId.Explosion));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(lib);
        }
    }

    // Asset viết tay bởi Tools/Audio/sfx_gen.py: script GUID + clip GUID phải nạp được
    [Test]
    public void ResourcesLibrary_HasClipsForEverySfxAndMusic()
    {
        var lib = Resources.Load<AudioLibrarySO>(AudioService.LibraryResourcePath);
        Assert.IsNotNull(lib, "Thiếu Resources/AudioLibrary.asset (hoặc sai GUID script)");
        foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
        {
            if (id == SfxId.None) continue;
            AudioLibrarySO.SfxEntry e = lib.GetSfx(id);
            Assert.IsNotNull(e, $"Chưa khai báo {id}");
            Assert.That(e.clips, Is.Not.Empty, $"{id} không có clip");
            foreach (AudioClip c in e.clips) Assert.IsNotNull(c, $"{id}: clip null (sai GUID .wav.meta?)");
            Assert.That(e.volume, Is.InRange(0.01f, 1f));
        }
        foreach (MusicId id in Enum.GetValues(typeof(MusicId)))
        {
            if (id == MusicId.None) continue;
            Assert.IsNotNull(lib.GetMusic(id)?.clip, $"Thiếu nhạc {id}");
        }
    }

    [Test]
    public void SfxAndMusic_WithoutService_AreNoOps()
    {
        Assert.IsTrue(AudioService.Instance == null); // == của Unity: object đã huỷ (sau Play mode) cũng là null
        Assert.DoesNotThrow(() => Sfx.Play(SfxId.HitFlesh, Vector2.zero));
        Assert.DoesNotThrow(() => Sfx.Play(SfxId.Jump));
        Assert.DoesNotThrow(() => Music.Play(MusicId.Boss));
        Assert.DoesNotThrow(Music.Stop);
    }

    // ---------------- juice đòn đặc biệt ----------------

    [Test]
    public void PunchCurve_ZeroAtEnds_PeaksQuickly_ThenEasesOut()
    {
        Assert.AreEqual(0f, CameraPunch.Curve(0f));
        Assert.AreEqual(0f, CameraPunch.Curve(1f));
        Assert.AreEqual(1f, CameraPunch.Curve(0.15f), 1e-4f);
        float prev = 1f;
        for (float t = 0.2f; t < 1f; t += 0.1f)
        {
            float v = CameraPunch.Curve(t);
            Assert.Less(v, prev);
            prev = v;
        }
    }

    [Test]
    public void ComboProfiles_ShortAndReadable()
    {
        foreach (SpecialKind kind in Enum.GetValues(typeof(SpecialKind)))
        {
            ComboFxProfile p = ComboFx.For(kind);
            if (kind == SpecialKind.None)
            {
                Assert.AreEqual(0f, p.flash);
                continue;
            }
            Assert.That(p.flash, Is.InRange(0.05f, 0.3f), $"{kind} flash");
            Assert.That(p.punch, Is.InRange(0f, 0.08f), $"{kind} punch");
            Assert.That(p.rays, Is.InRange(1, 8), $"{kind} rays");
            Assert.Greater(p.color.a, 0f);
        }
    }

    [Test]
    public void WorldAngle_MirrorsWhenFacingLeft()
    {
        Assert.AreEqual(30f, ComboFx.WorldAngle(30f, 1));
        Assert.AreEqual(150f, ComboFx.WorldAngle(30f, -1));
        Assert.AreEqual(90f, ComboFx.WorldAngle(90f, -1)); // thẳng lên không đổi
    }
}

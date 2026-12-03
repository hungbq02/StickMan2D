using System;
using System.Collections.Generic;
using UnityEngine;

// Thư viện âm thanh: mỗi SfxId -> các clip (chọn ngẫu nhiên, không lặp liền) + âm lượng + lệch cao độ + nhịp tối thiểu; nhạc theo MusicId.
// Asset nằm ở Resources/AudioLibrary (AudioService tự nạp, không cần kéo vào scene). Sinh lại bởi Tools/Audio/sfx_gen.py.
[CreateAssetMenu(fileName = "AudioLibrary", menuName = "Data/Audio Library")]
public class AudioLibrarySO : ScriptableObject
{
    [Serializable]
    public class SfxEntry
    {
        public SfxId id;
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Cao độ ngẫu nhiên ± tỉ lệ này (đỡ lặp tai)")]
        [Range(0f, 0.5f)] public float pitchJitter = 0.05f;
        [Tooltip("Cùng mã phát lại sớm hơn khoảng này (giây thật) thì bỏ")]
        public float minInterval = 0.04f;
    }

    [Serializable]
    public class MusicEntry
    {
        public MusicId id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.5f;
    }

    public List<SfxEntry> sfx = new List<SfxEntry>();
    public List<MusicEntry> music = new List<MusicEntry>();
    [Tooltip("Thời gian chuyển nhạc (giây thật)")]
    public float musicCrossfade = 0.8f;

    private Dictionary<SfxId, SfxEntry> sfxLookup;
    private Dictionary<MusicId, MusicEntry> musicLookup;

    private void OnEnable() => Invalidate();
    private void OnValidate() => Invalidate();

    /// <summary>Xoá bảng tra (sau khi sửa danh sách bằng code).</summary>
    public void Invalidate()
    {
        sfxLookup = null;
        musicLookup = null;
    }

    /// <summary>Mục của mã; null nếu chưa khai báo. Trùng mã => lấy mục đầu.</summary>
    public SfxEntry GetSfx(SfxId id)
    {
        if (sfxLookup == null)
        {
            sfxLookup = new Dictionary<SfxId, SfxEntry>();
            foreach (SfxEntry e in sfx)
                if (e != null && !sfxLookup.ContainsKey(e.id)) sfxLookup.Add(e.id, e);
        }
        return sfxLookup.TryGetValue(id, out SfxEntry entry) ? entry : null;
    }

    public MusicEntry GetMusic(MusicId id)
    {
        if (musicLookup == null)
        {
            musicLookup = new Dictionary<MusicId, MusicEntry>();
            foreach (MusicEntry e in music)
                if (e != null && !musicLookup.ContainsKey(e.id)) musicLookup.Add(e.id, e);
        }
        return musicLookup.TryGetValue(id, out MusicEntry entry) ? entry : null;
    }
}

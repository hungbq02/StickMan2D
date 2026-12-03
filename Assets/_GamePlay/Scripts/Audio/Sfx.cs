using UnityEngine;

// API tĩnh gọi từ gameplay. Chưa có AudioService (EditMode test, thiếu Resources/AudioLibrary) => không làm gì.
public static class Sfx
{
    /// <param name="pos">Vị trí nguồn (pan trái / phải + nhỏ dần khi ra khỏi khung hình); null = phát giữa, đủ âm lượng</param>
    public static void Play(SfxId id, Vector2? pos = null) => Play(id, pos, 1f);

    public static void Play(SfxId id, Vector2? pos, float volumeScale)
    {
        AudioService service = AudioService.Instance;
        if (service != null) service.PlaySfx(id, pos, volumeScale);
    }
}

public static class Music
{
    /// <summary>Chuyển nhạc (crossfade). Đang phát đúng bản đó thì giữ nguyên.</summary>
    public static void Play(MusicId id)
    {
        AudioService service = AudioService.Instance;
        if (service != null) service.PlayMusic(id);
    }

    public static void Stop()
    {
        AudioService service = AudioService.Instance;
        if (service != null) service.PlayMusic(MusicId.None);
    }
}

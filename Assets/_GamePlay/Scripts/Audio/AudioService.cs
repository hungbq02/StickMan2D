using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Âm thanh toàn game (GS-04). Tự tạo lúc vào scene đầu ([RuntimeInitializeOnLoadMethod]) nếu có Resources/AudioLibrary,
// sống qua mọi scene (DontDestroyOnLoad) => không cần đặt gì vào scene / prefab.
// - SFX: pool AudioSource 2D (pan theo vị trí so với camera), giới hạn nhịp theo từng mã, hết nguồn rảnh => cướp nguồn phát lâu nhất.
// - Nhạc: 2 nguồn crossfade theo thời gian thật (hit-stop không làm chậm). Vào scene => nhạc màn; BossEncounter.Started => nhạc boss
//   + tiếng gầm, Ended (boss chết / player chết) => về nhạc màn.
// - Âm lượng master / sfx / nhạc + tắt tiếng lưu PlayerPrefs.
public sealed class AudioService : MonoBehaviour
{
    public const string LibraryResourcePath = "AudioLibrary";
    private const int VoiceCount = 12;
    private const string KeyMaster = "audio.master";
    private const string KeySfx = "audio.sfx";
    private const string KeyMusic = "audio.music";
    private const string KeyMute = "audio.mute";

    public static AudioService Instance { get; private set; }

    // ---- cài đặt âm lượng (đọc PlayerPrefs lần đầu dùng) ----
    private static bool prefsLoaded;
    private static float master = 1f, sfxVolume = 1f, musicVolume = 0.7f;
    private static bool muted;

    public static float MasterVolume { get { LoadPrefs(); return master; } set { LoadPrefs(); master = Mathf.Clamp01(value); SavePrefs(); } }
    public static float SfxVolume { get { LoadPrefs(); return sfxVolume; } set { LoadPrefs(); sfxVolume = Mathf.Clamp01(value); SavePrefs(); } }
    public static float MusicVolume { get { LoadPrefs(); return musicVolume; } set { LoadPrefs(); musicVolume = Mathf.Clamp01(value); SavePrefs(); } }
    public static bool Muted { get { LoadPrefs(); return muted; } set { LoadPrefs(); muted = value; SavePrefs(); } }

    private AudioLibrarySO library;
    private AudioSource[] voices;
    private float[] voiceStart;
    private readonly SfxRateLimiter limiter = new SfxRateLimiter();
    private readonly Dictionary<SfxId, int> lastClip = new Dictionary<SfxId, int>();

    private AudioSource musicA, musicB; // musicA = bản đang lên / đang phát, musicB = bản đang tắt dần
    private AudioLibrarySO.MusicEntry currentMusic;
    private float musicFade = 1f;       // 0..1 tiến độ crossfade
    private float fadeOutStartVolume;

    public AudioLibrarySO Library => library;
    public MusicId CurrentMusic => currentMusic != null ? currentMusic.id : MusicId.None;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null) return;
        var lib = Resources.Load<AudioLibrarySO>(LibraryResourcePath);
        if (lib == null) return; // thiếu thư viện => cả game im lặng, không lỗi
        Create(lib);
    }

    public static AudioService Create(AudioLibrarySO lib)
    {
        if (Instance != null) return Instance;
        var go = new GameObject("[AudioService]");
        if (Application.isPlaying) DontDestroyOnLoad(go);
        var service = go.AddComponent<AudioService>();
        service.Init(lib);
        return service;
    }

    private void Init(AudioLibrarySO lib)
    {
        Instance = this;
        library = lib;
        voices = new AudioSource[VoiceCount];
        voiceStart = new float[VoiceCount];
        for (int i = 0; i < VoiceCount; i++) voices[i] = CreateSource("Sfx" + i, false);
        musicA = CreateSource("MusicA", true);
        musicB = CreateSource("MusicB", true);

        SceneManager.sceneLoaded += OnSceneLoaded;
        BossEncounter.Started += OnBossStarted;
        BossEncounter.Ended += OnBossEnded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private AudioSource CreateSource(string sourceName, bool loop)
    {
        var child = new GameObject(sourceName);
        child.transform.SetParent(transform, false);
        var src = child.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = 0f; // 2D: pan tự tính theo camera
        return src;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        BossEncounter.Started -= OnBossStarted;
        BossEncounter.Ended -= OnBossEnded;
        if (Instance == this) Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        // AudioSource 2D vẫn cần đúng 1 AudioListener: scene không có => tự gắn; scene mới đã có (camera) => bỏ cái tự gắn
        AudioListener own = GetComponent<AudioListener>();
        int count = FindObjectsOfType<AudioListener>().Length;
        if (count == 0) gameObject.AddComponent<AudioListener>();
        else if (own != null && count > 1) Destroy(own);
        PlayMusic(MusicId.Level);
    }

    private void OnBossStarted(BossEncounter encounter)
    {
        PlayMusic(MusicId.Boss);
        if (encounter != null && encounter.Boss != null) PlaySfx(SfxId.BossRoar, encounter.Boss.transform.position, 1f);
    }

    private void OnBossEnded(BossEncounter encounter) => PlayMusic(MusicId.Level);

    // ---------------- SFX ----------------

    public void PlaySfx(SfxId id, Vector2? pos, float volumeScale)
    {
        if (library == null || id == SfxId.None) return;
        AudioLibrarySO.SfxEntry entry = library.GetSfx(id);
        if (entry == null || entry.clips == null || entry.clips.Length == 0) return;

        float gain = entry.volume * volumeScale;
        float pan = 0f;
        Camera cam = Camera.main;
        if (pos.HasValue && cam != null && cam.orthographic)
        {
            float halfWidth = cam.orthographicSize * cam.aspect;
            float camX = cam.transform.position.x;
            gain *= AudioMath.DistanceGain(pos.Value.x - camX, halfWidth);
            pan = AudioMath.Pan(pos.Value.x, camX, halfWidth);
        }
        gain *= AudioMath.Effective(MasterVolume, SfxVolume, Muted);
        if (gain <= 0.001f) return; // ngoài màn / tắt tiếng: không chiếm nhịp
        if (!limiter.TryConsume((int)id, Time.unscaledTime, entry.minInterval)) return;

        int last = lastClip.TryGetValue(id, out int l) ? l : -1;
        int index = AudioMath.PickClipIndex(entry.clips.Length, last, Random.value);
        AudioClip clip = entry.clips[index];
        if (clip == null) return;
        lastClip[id] = index;

        int v = NextVoice();
        AudioSource src = voices[v];
        src.Stop();
        src.clip = clip;
        src.volume = gain;
        src.pitch = 1f + Random.Range(-entry.pitchJitter, entry.pitchJitter);
        src.panStereo = pan;
        src.Play();
        voiceStart[v] = Time.unscaledTime;
    }

    // Nguồn rảnh đầu tiên; hết thì nguồn bắt đầu sớm nhất
    private int NextVoice()
    {
        int oldest = 0;
        for (int i = 0; i < voices.Length; i++)
        {
            if (!voices[i].isPlaying) return i;
            if (voiceStart[i] < voiceStart[oldest]) oldest = i;
        }
        return oldest;
    }

    // ---------------- Nhạc ----------------

    public void PlayMusic(MusicId id)
    {
        if (library == null) return;
        AudioLibrarySO.MusicEntry entry = id == MusicId.None ? null : library.GetMusic(id);
        if (entry != null && entry.clip == null) entry = null;
        if (entry == currentMusic) return;

        // bản cũ sang nguồn B để tắt dần, bản mới lên ở nguồn A
        AudioSource old = musicA;
        musicA = musicB;
        musicB = old;
        fadeOutStartVolume = musicB.volume;
        currentMusic = entry;
        musicA.Stop();
        if (entry != null)
        {
            musicA.clip = entry.clip;
            musicA.volume = 0f;
            musicA.Play();
        }
        musicFade = library.musicCrossfade > 0f ? 0f : 1f;
        if (musicFade >= 1f) musicB.Stop();
        ApplyMusicVolume();
    }

    private void Update()
    {
        if (musicFade < 1f)
        {
            musicFade = Mathf.Min(1f, musicFade + Time.unscaledDeltaTime / Mathf.Max(0.01f, library.musicCrossfade));
            if (musicFade >= 1f) musicB.Stop();
        }
        ApplyMusicVolume();
    }

    private void ApplyMusicVolume()
    {
        float channel = AudioMath.Effective(MasterVolume, MusicVolume, Muted);
        musicA.volume = currentMusic != null ? currentMusic.volume * channel * musicFade : 0f;
        if (musicB.isPlaying) musicB.volume = fadeOutStartVolume * (1f - musicFade);
    }

    // ---------------- PlayerPrefs ----------------

    private static void LoadPrefs()
    {
        if (prefsLoaded) return;
        prefsLoaded = true;
        master = PlayerPrefs.GetFloat(KeyMaster, 1f);
        sfxVolume = PlayerPrefs.GetFloat(KeySfx, 1f);
        musicVolume = PlayerPrefs.GetFloat(KeyMusic, 0.7f);
        muted = PlayerPrefs.GetInt(KeyMute, 0) != 0;
    }

    private static void SavePrefs()
    {
        PlayerPrefs.SetFloat(KeyMaster, master);
        PlayerPrefs.SetFloat(KeySfx, sfxVolume);
        PlayerPrefs.SetFloat(KeyMusic, musicVolume);
        PlayerPrefs.SetInt(KeyMute, muted ? 1 : 0);
        PlayerPrefs.Save();
    }
}

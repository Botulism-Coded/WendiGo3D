using UnityEngine;
using System.Collections;

[System.Serializable]
public class MusicTrack
{
    public string title = "Untitled";
    public AudioClip clip;
    [TextArea(1, 3)] public string note;
}

/// <summary>
/// Music playback singleton — survives scene loads, so a track keeps playing
/// across death reloads and level restarts.
///
/// Crossfades between tracks on two AudioSources (ping-pong), so transitions
/// never click. Fades use UNSCALED time, so pausing (timeScale = 0) can't
/// freeze a fade halfway through.
///
/// Music keeps playing while the game is paused — by design. Silence on pause
/// is more jarring than a track continuing.
///
/// Volume persists to PlayerPrefs and multiplies with AudioListener.volume,
/// so the pause menu's master slider still governs everything.
///
/// WHERE TO PUT IT: on your persistent GameManager, or any object that already
/// survives scene loads. It also self-persists, so a standalone empty works.
/// </summary>
public class MusicManager : MonoBehaviour
{
    public static MusicManager Instance { get; private set; }

    [Header("Playlist")]
    public MusicTrack[] tracks;

    [Header("Playback")]
    public bool playOnStart = false;
    public bool autoAdvance = true;
    public bool shuffle = false;

    [Header("Mix")]
    [Range(0.1f, 5f)] public float crossfadeTime = 1.2f;
    [Range(0f, 1f)] public float musicVolume = 0.6f;

    private AudioSource sourceA;
    private AudioSource sourceB;
    private AudioSource active;
    private int currentIndex = -1;
    private Coroutine fadeRoutine;
    private bool stopping;

    private const string KEY_MUSIC_VOL = "opt_musicVolume";
    private const string KEY_TRACK     = "music_lastTrack";

    public int CurrentIndex => currentIndex;
    public bool IsPlaying  => active != null && active.isPlaying;

    public string CurrentTitle =>
    (currentIndex >= 0 && currentIndex < tracks.Length) ? tracks[currentIndex].title : "—";

    public int TrackCount => tracks != null ? tracks.Length : 0;

    // ======================================================================
    //  LIFECYCLE
    // ======================================================================

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        sourceA = gameObject.AddComponent<AudioSource>();
        sourceB = gameObject.AddComponent<AudioSource>();
        Configure(sourceA);
        Configure(sourceB);
        active = sourceA;

        musicVolume = PlayerPrefs.GetFloat(KEY_MUSIC_VOL, musicVolume);

        if (playOnStart && TrackCount > 0)
        {
            int idx = PlayerPrefs.GetInt(KEY_TRACK, 0);
            PlayTrack(Mathf.Clamp(idx, 0, TrackCount - 1));
        }
    }

    void Configure(AudioSource s)
    {
        s.playOnAwake   = false;
        s.loop          = false;
        s.spatialBlend  = 0f;      // 2D music
        s.volume        = 0f;
    }

    void Update()
    {
        if (!autoAdvance || stopping) return;
        if (TrackCount == 0 || currentIndex < 0) return;

        // track finished naturally → advance
        if (active != null && active.clip != null && !active.isPlaying)
            Next();
    }

    // ======================================================================
    //  TRANSPORT
    // ======================================================================

    public void PlayTrack(int index)
    {
        if (TrackCount == 0) return;
        index = Mathf.Clamp(index, 0, TrackCount - 1);
        if (tracks[index].clip == null) return;

        currentIndex = index;
        PlayerPrefs.SetInt(KEY_TRACK, index);

        AudioSource incoming = (active == sourceA) ? sourceB : sourceA;
        AudioSource outgoing = active;

        incoming.clip   = tracks[index].clip;
        incoming.volume = 0f;
        incoming.Play();
        active   = incoming;
        stopping = false;

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(Crossfade(outgoing, incoming));
    }

    public void Next()
    {
        if (TrackCount == 0) return;

        if (shuffle && TrackCount > 1)
        {
            int n;
            do { n = Random.Range(0, TrackCount); } while (n == currentIndex);
            PlayTrack(n);
        }
        else
        {
            PlayTrack((currentIndex + 1) % TrackCount);
        }
    }

    public void Previous()
    {
        if (TrackCount == 0) return;
        PlayTrack((currentIndex - 1 + TrackCount) % TrackCount);
    }

    /// <summary>Fade out and stop. Safe to call when already stopped.</summary>
    public void Stop()
    {
        stopping = true;
        currentIndex = -1;

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeOut(active));
    }

    /// <summary>Play if stopped, stop if playing — handy for a single button.</summary>
    public void TogglePlay()
    {
        if (IsPlaying) Stop();
        else
        {
            int idx = PlayerPrefs.GetInt(KEY_TRACK, 0);
            PlayTrack(Mathf.Clamp(idx, 0, Mathf.Max(0, TrackCount - 1)));
        }
    }

    public void SetVolume(float v)
    {
        musicVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KEY_MUSIC_VOL, musicVolume);

        // if no fade is running, apply straight away
        if (fadeRoutine == null && active != null)
            active.volume = musicVolume;
    }

    // ======================================================================
    //  FADES (unscaled — pause-proof)
    // ======================================================================

    IEnumerator Crossfade(AudioSource from, AudioSource to)
    {
        float dur = Mathf.Max(0.01f, crossfadeTime);
        float fromStart = from != null ? from.volume : 0f;
        float t = 0f;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);

            if (to != null)   to.volume   = Mathf.Lerp(0f, musicVolume, k);
            if (from != null) from.volume = Mathf.Lerp(fromStart, 0f, k);

            yield return null;
        }

        if (to != null) to.volume = musicVolume;
        if (from != null) { from.Stop(); from.clip = null; from.volume = 0f; }

        fadeRoutine = null;
    }

    IEnumerator FadeOut(AudioSource src)
    {
        if (src == null) { fadeRoutine = null; yield break; }

        float dur = Mathf.Max(0.01f, crossfadeTime * 0.6f);
        float start = src.volume;
        float t = 0f;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            src.volume = Mathf.Lerp(start, 0f, Mathf.Clamp01(t / dur));
            yield return null;
        }

        src.Stop();
        src.clip = null;
        src.volume = 0f;
        fadeRoutine = null;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}

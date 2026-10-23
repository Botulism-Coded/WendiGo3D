using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Defaults")]
    [Range(0f, 0.3f)] public float defaultPitchVariation = 0.08f;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>
    /// Play a one-shot 3D sound at a world position. Survives the source object
    /// being destroyed and the scene reloading. Pitch varies slightly each
    /// play so repeated sounds don't feel robotic.
    /// </summary>
    public void PlaySFX(AudioClip clip, Vector3 position, float volume = 1f,
                        float pitchVariation = -1f)
    {
        if (clip == null) return;

        // Temp audio source — dies when the clip ends
        GameObject host = new GameObject("TempSFX_" + clip.name);
        host.transform.position = position;

        var source = host.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.spatialBlend = 1f;                      // full 3D — fades with distance
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = 40f;
        source.pitch = 1f + Random.Range(
            -(pitchVariation < 0f ? defaultPitchVariation : pitchVariation),
                                         (pitchVariation < 0f ? defaultPitchVariation : pitchVariation));

        source.Play();
        Destroy(host, clip.length / source.pitch + 0.1f);
    }

    /// <summary>Convenience: play a UI sound (2D, no position).</summary>
    public void PlayUISFX(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        GameObject host = new GameObject("TempUI_SFX");
        var source = host.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.spatialBlend = 0f;   // 2D — same volume everywhere
        source.pitch = 1f + Random.Range(-defaultPitchVariation, defaultPitchVariation);
        source.Play();
        Destroy(host, clip.length + 0.1f);
    }
}

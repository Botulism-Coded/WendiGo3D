using UnityEngine;

/// <summary>
/// CrowRadio — turns a PictureFrame crow into a music-player interface.
/// Attach INSTEAD of PictureFrame (it extends PictureFrame, so the portrait,
/// frame geometry, flipbook and speaker name all keep working).
///
/// E-PRESS CYCLE (each press closes the previous announcement first, so
/// panels never stack):
///   1. Announce  — "Now playing: <track>" (starts the music if stopped)
///   2. Next      — skips forward, announces
///   3. Previous  — skips back, announces
///   4. Play/Pause— toggles playback, announces
///   ... then the cycle repeats. ESC closes the panel anytime; the base
///   PictureFrame's dialogue-line system is untouched.
///
/// REQUIRES a MusicManager somewhere persistent (your GameManager).
/// If none exists (or no tracks are loaded), the crow politely says so
/// instead of throwing.
///
/// ANNOUNCEMENTS go through the same DialogueUI panel the crow's normal
/// lines use. If DialogueUI is missing from this scene's Canvas, it falls
/// back to Debug.Log — same safety net as PictureFrame.
/// </summary>
public class CrowRadio : PictureFrame
{
    enum RadioStep { Announce, Next, Previous, TogglePlay }
    private RadioStep step = RadioStep.Announce;

    public override string InteractionPrompt =>
        MusicPlaying ? $"Ask {speakerName} about the music"
                     : $"Ask {speakerName} to play something";

    private bool MusicPlaying =>
        MusicManager.Instance != null && MusicManager.Instance.IsPlaying;

    public override void OnInteract(GameObject interactor)
    {
        // never stack panels — close whatever the last press opened
        if (DialogueUI.Instance != null) DialogueUI.Close();   // static — type name, not instance

        var mm = MusicManager.Instance;
        if (mm == null || mm.TrackCount == 0)
        {
            Announce("The crow tilts its head. No music was ever carried into this world.");
            return;
        }

        switch (step)
        {
            case RadioStep.Announce:
                if (!mm.IsPlaying) mm.TogglePlay();     // first press = start the radio
                Announce(mm.IsPlaying ? $"Now playing — {mm.CurrentTitle}."
                                      : "The hall falls silent.");
                break;

            case RadioStep.Next:
                mm.Next();
                Announce($"Skipping onward — {mm.CurrentTitle}.");
                break;

            case RadioStep.Previous:
                mm.Previous();
                Announce($"Turning back — {mm.CurrentTitle}.");
                break;

            case RadioStep.TogglePlay:
                mm.TogglePlay();
                Announce(mm.IsPlaying ? $"Once more — {mm.CurrentTitle}."
                                      : "The crow stops the music and looks unbearably smug.");
                break;
        }

        step = (RadioStep)(((int)step + 1) % 4);
    }

    void Announce(string msg)
    {
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.Show(CurrentFrame, msg, speakerName);
        else
            Debug.Log($"[{speakerName}] {msg}");       // fallback until the panel exists
    }
}

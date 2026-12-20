using UnityEngine;

public sealed partial class TableAnimator
{
    AudioManager Soundscape => duel.Audio;

    void CardSound() => Soundscape.Play(AudioManager.Cue.Whoosh, cfg.cardVolume);
    void Chime(int combo) => Soundscape.Play(AudioManager.Cue.Win, cfg.magicVolume,
        1 + Mathf.Clamp(combo - 1, 0, 8) * cfg.pitchStep);
    public void VoiceVerdict(bool correct) =>
        Soundscape.Play(correct ? AudioManager.Cue.Approve : AudioManager.Cue.Reject, cfg.magicVolume);
    void Thud() => Soundscape.Play(AudioManager.Cue.Lose, cfg.magicVolume);
}

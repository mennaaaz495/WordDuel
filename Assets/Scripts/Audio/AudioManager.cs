using System;
using UnityEngine;
using UnityEngine.Audio;

public sealed class AudioManager : MonoBehaviour
{
    public enum Bus { Master, Music, SFX, Voice, UI }
    public event Action<Cue> CuePlayed;
    public enum Cue {
        Hover, Click, KeyPress, KeySelect, Ask, Deal, Flip, Whoosh, Land,
        Win, Lose, Penalty, Shuffle, Page, Quill, Ink, Accepted, Rejected,
        Tick, MicStart, MicStop, Recording, Approve, Reject, Toast,
        Turn, Victory, Defeat, PanelIn, PanelOut, Cheer, Join
    }

    readonly AudioMixerGroup[] groups = new AudioMixerGroup[5];
    readonly float[] levels = new float[5];
    readonly AudioClip[] clips = new AudioClip[Enum.GetValues(typeof(Cue)).Length];
    readonly AudioSource[] effects = new AudioSource[8], ui = new AudioSource[5];
    readonly AudioSource[] music = new AudioSource[4];
    readonly float[] layerVolumes = new float[4];
    readonly AudioClip[] layers = new AudioClip[4];
    AudioMixer mixer;
    static readonly bool BackgroundScoreEnabled=false;
    int effectIndex, uiIndex, musicMode;
    bool capturing, narrating;
    float lastHover = -1;

    public void Bind(float defaultVolume)
    {
        AudioListener.volume = 1;
        mixer = Resources.Load<AudioMixer>("DuelMixer");
        foreach (Bus bus in Enum.GetValues(typeof(Bus))) {
            int i = (int)bus;
            var matches = mixer ? mixer.FindMatchingGroups(bus.ToString()) : Array.Empty<AudioMixerGroup>();
            groups[i] = Array.Find(matches, group => group.name == bus.ToString());
            levels[i] = Mathf.Clamp01(PlayerPrefs.GetFloat("DuelAudio." + bus,
                bus == Bus.Master ? PlayerPrefs.GetFloat("DuelVolume", defaultVolume) : 1));
        }
        for (int i = 0; i < effects.Length; i++) effects[i] = Source(Bus.SFX);
        for (int i = 0; i < ui.Length; i++) ui[i] = Source(Bus.UI);
        for (int i = 0; i < music.Length; i++) {
            if(!BackgroundScoreEnabled && i<3)continue;
            music[i] = Source(Bus.Music);
            music[i].loop = true;
            music[i].clip = layers[i] = MakeLayer(i);
            music[i].volume = 0;
            music[i].Play();
        }
    }

    void Start()
    {
        foreach (Bus bus in Enum.GetValues(typeof(Bus))) Apply(bus);
    }

    void Apply(Bus bus)
    {
        if (!mixer) return;
        float value = GetVolume(bus);
        mixer.SetFloat(bus.ToString(), value <= .0001f ? -80 : 20 * Mathf.Log10(value));
    }

    public float GetVolume(Bus bus) => levels[(int)bus];
    public float NativeVoiceVolume => GetVolume(Bus.Master) * GetVolume(Bus.Voice);

    public void SetVolume(Bus bus, float value)
    {
        levels[(int)bus] = Mathf.Clamp01(value);
        Apply(bus);
        PlayerPrefs.SetFloat("DuelAudio." + bus, GetVolume(bus));
    }

    public AudioSource Source(Bus bus)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = groups[(int)bus];
        return source;
    }

    public static bool IsInterface(Cue cue) =>
        cue == Cue.Hover || cue == Cue.Click || cue == Cue.KeyPress || cue == Cue.KeySelect ||
        cue == Cue.Toast || cue == Cue.PanelIn || cue == Cue.PanelOut || cue == Cue.Tick ||
        cue == Cue.MicStart || cue == Cue.MicStop || cue == Cue.Recording;

    public void Play(Cue cue, float gain = 1, float pitch = 1)
    {
        CuePlayed?.Invoke(cue);
        if (capturing && cue != Cue.Tick) return;
        if (cue == Cue.Hover) {
            if (Time.unscaledTime - lastHover < .065f) return;
            lastHover = Time.unscaledTime;
        }
        var pool = IsInterface(cue) ? ui : effects;
        int index = IsInterface(cue) ? uiIndex : effectIndex;
        if (IsInterface(cue)) uiIndex = (uiIndex + 1) % ui.Length;
        else effectIndex = (effectIndex + 1) % effects.Length;
        var source = pool[index];
        source.Stop();
        source.pitch = pitch;
        int id = (int)cue;
        if (!clips[id]) clips[id] = MakeCue(cue);
        source.clip = clips[id];
        source.volume = Mathf.Clamp01(gain * (IsInterface(cue) ? .29f : .44f));
        source.Play();
    }

    public void MatchState(OnlineDuel.State state)
    {
        musicMode = state?.phase == "Result" && state.winner == state.seat ? 2 :
            state?.phase != "Result" && !string.IsNullOrEmpty(state?.kind) ? 1 : 0;
    }

    public void SetNarrating(bool value)=>narrating=value;

    public void SetCapturing(bool value)
    {
        capturing = value;
        if (!value) return;
        foreach (var layer in music) if(layer)layer.volume = 0;
        foreach (var voice in effects) voice.Stop();
        foreach (var voice in ui) voice.Stop();
    }

    void Update()
    {
        int focusedMode = narrating ? 0 : musicMode;
        float level = narrating ? .55f : 1;
        for (int i = 0; i < music.Length; i++) {
            if(!music[i])continue;
            float target = i == 3 || i == focusedMode ? level : 0;
            layerVolumes[i] = Mathf.MoveTowards(layerVolumes[i], target, Time.unscaledDeltaTime);
            float volume = i == 3 ? .12f : .24f;
            music[i].volume = capturing ? 0 : layerVolumes[i] * volume;
        }
    }

    const float Tau = 2 * Mathf.PI;
    static float Tone(float time, float frequency) => Mathf.Sin(Tau * time * frequency);

    static AudioClip MakeCue(Cue cue)
    {
        var spec = cue switch {
            Cue.Hover => (.06f, 660f, 960f, .12f),
            Cue.Click => (.085f, 570f, 330f, .38f),
            Cue.KeyPress => (.065f, 260f, 170f, .48f),
            Cue.KeySelect => (.13f, 510f, 730f, .14f),
            Cue.Ask => (.26f, 430f, 780f, .21f),
            Cue.Deal => (.12f, 250f, 125f, .75f),
            Cue.Flip => (.11f, 1230f, 430f, .51f),
            Cue.Whoosh => (.23f, 370f, 290f, .87f),
            Cue.Land => (.13f, 151f, 77f, .44f),
            Cue.Win => (.35f, 740f, 1110f, .09f),
            Cue.Lose => (.24f, 131f, 60f, .37f),
            Cue.Penalty => (.29f, 126f, 104f, .48f),
            Cue.Shuffle => (.39f, 220f, 180f, .95f),
            Cue.Page => (.38f, 134f, 245f, .93f),
            Cue.Quill => (.30f, 470f, 210f, .85f),
            Cue.Ink => (.37f, 450f, 850f, .52f),
            Cue.Accepted => (.30f, 660f, 990f, .08f),
            Cue.Rejected => (.23f, 220f, 150f, .36f),
            Cue.Tick => (.045f, 802f, 706f, .13f),
            Cue.MicStart => (.16f, 570f, 945f, .11f),
            Cue.MicStop => (.16f, 930f, 520f, .11f),
            Cue.Recording => (.11f, 840f, 710f, .14f),
            Cue.Approve => (.22f, 660f, 1100f, .17f),
            Cue.Reject => (.21f, 370f, 185f, .37f),
            Cue.Toast => (.17f, 470f, 650f, .21f),
            Cue.Turn => (.31f, 392f, 586f, .18f),
            Cue.Victory => (1.55f, 523f, 1047f, .06f),
            Cue.Defeat => (.87f, 392f, 207f, .14f),
            Cue.Join => (.48f, 392f, 784f, .08f),
            Cue.PanelIn => (.20f, 310f, 440f, .82f),
            Cue.PanelOut => (.17f, 390f, 200f, .88f),
            _ => (1.1f, 180f, 350f, .96f)
        };
        var (seconds, first, last, noiseMix) = spec;
        return SampleClip(cue.ToString(), seconds, (s, t, noise) => {
            bool notes = cue == Cue.Victory || cue == Cue.Defeat || cue == Cue.Join;
            float beat = notes ? t * 5 : t;
            float hz = Mathf.Lerp(first, last, notes ? Mathf.Floor(beat) / 4 : t * .5f);
            float tone = .74f * Tone(s, hz) + .22f * Tone(s, hz * (cue == Cue.Penalty ? 2.08f : 2));
            float envelope = notes ? Mathf.Exp(-2 * Mathf.Repeat(beat, 1)) : Mathf.Exp(-4 * t);
            if (noiseMix > .7f) envelope = Mathf.Sin(Mathf.PI * t);
            if (cue == Cue.Shuffle || cue == Cue.Quill) envelope *= .45f + .55f * Mathf.Abs(Tone(s, 12));
            return Mathf.Clamp((tone * (1 - noiseMix) + noise * noiseMix) * envelope, -1, 1);
        });
    }

    static AudioClip MakeLayer(int layer)
    {
        string[] names = {"Library score", "Challenge tension", "Victory score", "Library ambience"};
        return SampleClip(names[layer], 8, (s, t, noise) => {
            if (layer == 3) {
                float fire = noise * (.26f + .32f * Mathf.Pow(Mathf.Abs(Tone(s, 2)), 8));
                float pages = noise * Mathf.Pow(Mathf.Max(0, Tone(s, .25f)), 16) * .33f;
                float creak = Tone(s, 72 + 2 * Tone(s, .25f)) * Mathf.Pow(Mathf.Max(0, Tone(s + 1, .125f)), 22) * .17f;
                return fire + pages + creak;
            }
            float root = layer == 1 ? 110 : layer == 2 ? 131 : 98;
            float chord = .18f * Tone(s, root) + .10f * Tone(s, root * 1.5f) +
                .06f * Tone(s, root * (layer == 1 ? 1.19f : 1.26f));
            float beat = s * (layer == 1 ? 2 : 1);
            float shimmer = .18f * Tone(s, root * (2 + Mathf.Floor(beat) % 4 * .26f)) *
                Mathf.Sin(Mathf.PI * Mathf.Repeat(beat, 1)) * Mathf.Exp(-1.7f * Mathf.Repeat(beat, 1));
            return chord * (.72f + .28f * Tone(s, .25f)) + shimmer;
        });
    }

    static AudioClip SampleClip(string label, float seconds, Func<float, float, float, float> sample)
    {
        const int rate = 24000;
        var data = new float[Mathf.Max(1, Mathf.RoundToInt(seconds * rate))];
        var random = new System.Random(23);
        float noise = 0;
        for (int i = 0; i < data.Length; i++) {
            noise = noise * .64f + (float)(random.NextDouble() - .5);
            float fade = Mathf.Clamp01(Mathf.Min(i, data.Length - 1 - i) / 120f);
            data[i] = sample(i / (float)rate, i / (float)data.Length, noise) * fade;
        }
        var clip = AudioClip.Create(label, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void OnDestroy()
    {
        foreach (var clip in clips) if (clip) Destroy(clip);
        foreach (var clip in layers) if (clip) Destroy(clip);
    }
}


using UnityEngine;

[CreateAssetMenu(menuName="Word Duel/Settings")]
public sealed class DuelSettings : ScriptableObject
{
    public string host="http://127.0.0.1:8766";
    public float poll=.8f, spinnerDelay=.3f, transition=.25f, scoreTime=.48f,
        shake=.28f, toastTime=3.5f, pulseSpeed=4, spinSpeed=220, pop=.18f, slide=38;
    public int timeout=55;
    public Vector2 thinking=new Vector2(1,2.2f);
    [Range(0,1)] public float volume=1;
    public Color cream=new Color(1,.94f,.82f), gold=new Color(1,.8f,.46f),
        ink=new Color(.065f,.065f,.11f,.98f), green=new Color(.52f,1,.63f),
        red=new Color(1,.36f,.32f), dim=new Color(.48f,.48f,.54f);
    [Header("Table choreography")]
    public float dolly=1.5f, shuffle=.42f, deal=.19f, askPop=.48f, capture=.63f,
        draw=.42f, dissolve=.48f, flare=1, reflow=.28f, banish=.68f, deckFade=.44f;
    public float arcHeight=.82f, fanWidth=1.55f, hoverLift=.115f, pileStep=.009f,
        cameraBreath=.006f, shakeStrength=.028f, handDrift=.013f, candleNoise=.13f,
        flutterInterval=12, flutterTime=.7f, dustLife=6, steamLife=1.7f, sparkLife=.55f;
    public bool cameraShake=true;
    public Color banishColor=new Color(.56f,.88f,1), parchment=new Color(.96f,.79f,.54f);
    [Range(0,1)] public float cardVolume=.32f, magicVolume=.42f;
    public float flickTime=.08f, whooshTime=.21f, chimeTime=.72f, thudTime=.3f, pitchStep=.09f;
    [Header("Computer")]
    public bool computerEmotes=true;
    public float botSpacing=1, headTilt=12, handHover=.16f, emoteTime=.85f, blipTime=.48f,
        writingSpeed=14, inkInterval=.08f;
    [Range(0,1)] public float blipVolume=.23f, computerVoiceVolume=.85f;
    public float computerActionTime=3.2f;
    public Color inkSpark=new Color(.35f,.8f,1);
    [Header("Phonics")]
    public bool perVowel=false,cloudPronunciation=false;
    [Range(.6f,2.2f)] public float syllableSeconds=1.45f;
    public float orbitSpeed=.14f;
    public float bookGlide=.8f, pageTurn=.36f, inkTime=.75f;
    [Header("Victory and story replay")]
    [Range(.1f,1)] public float victorySlowMotion=.35f;
    public float victoryOrbitTime=3.1f, victorySlowTime=.75f, victoryOrbitRadius=2.2f, victoryCameraHeight=1.25f,
        victoryOrbitAngle=58f, victoryBookLift=.48f, victoryBookTwist=12f, victoryFloatHeight=.045f,
        victoryFloatSpeed=2.5f, victoryRuneSpeed=52f, victoryRayIntensity=3f, victoryUiConfettiTime=2.3f;
    public int victoryConfettiCount=70, victoryBurstCount=100, victoryUiConfetti=38, victorySentenceSparks=18;
    public float victoryFanfareTime=2.4f, victoryCheerTime=2.1f, victoryMusicLoop=5.4f, victoryWordWhoosh=.12f;
    [Range(0,1)] public float victoryLoserDim=.38f, victoryVolume=.62f, victoryMusicVolume=.18f, victoryWhooshVolume=.33f;
    public int storyWindowsRate=-3;
    public float storyNativeRate=.82f, storyNativePitch=.92f, storyWordsPerMinute=132,
        storySentencePause=.38f, storyEndHold=1.1f, storyVoiceTimeout=8f;
    [Range(0,1)] public float storyLightDim=.46f, storyPushFraction=.27f, storyVoiceVolume=.84f;
    public Vector2 pingMilliseconds=new Vector2(150,450);
}

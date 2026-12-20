using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class DuelVisuals : MonoBehaviour
{
    public enum Quality { Low, Medium, High }
    public Quality CurrentQuality { get; private set; }
    public bool ReduceMotion { get; private set; }
    public float Density => CurrentQuality == Quality.High ? 1 : CurrentQuality == Quality.Medium ? .55f : .22f;
    public event Action Changed;

    VolumeProfile profile;
    Bloom bloom;
    Vignette vignette;
    DepthOfField depth;
    bool panel;
    float pulseAt = -10;

    public void Bind(Camera camera)
    {
        CurrentQuality = (Quality)Mathf.Clamp(PlayerPrefs.GetInt("DuelVisualQuality", 1), 0, 2);
        ReduceMotion = PlayerPrefs.GetInt("DuelReduceMotion", 0) != 0;
        var volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = profile;
        bloom = profile.Add<Bloom>(false);
        bloom.threshold.Override(1.1f);
        bloom.scatter.Override(.58f);
        vignette = profile.Add<Vignette>(false);
        vignette.intensity.Override(.135f);
        vignette.smoothness.Override(.56f);
        vignette.color.Override(new Color(.12f, .076f, .065f));
        var color = profile.Add<ColorAdjustments>(false);
        color.postExposure.Override(.10f);
        color.contrast.Override(3f);
        color.saturation.Override(-3f);
        depth = profile.Add<DepthOfField>(false);
        depth.mode.Override(DepthOfFieldMode.Off);
        depth.gaussianStart.Override(1.6f);
        depth.gaussianEnd.Override(4.8f);
        depth.gaussianMaxRadius.Override(.60f);
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        Apply();
    }

    public void SetQuality(Quality quality)
    {
        CurrentQuality = quality;
        PlayerPrefs.SetInt("DuelVisualQuality", (int)quality);
        PlayerPrefs.Save();
        Apply();
    }

    public void SetReduceMotion(bool value)
    {
        ReduceMotion = value;
        PlayerPrefs.SetInt("DuelReduceMotion", value ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
    }

    public void SetFullPanel(bool open)
    {
        panel = open;
        ApplyDepth();
    }

    public void TurnPulse()
    {
        if (!ReduceMotion) pulseAt = Time.unscaledTime;
    }

    void ApplyDepth() => depth.mode.value = panel && CurrentQuality == Quality.High && !ReduceMotion
        ? DepthOfFieldMode.Gaussian : DepthOfFieldMode.Off;

    void Apply()
    {
        bloom.intensity.Override(CurrentQuality == Quality.Low ? 0 : ReduceMotion ? .07f : .16f);
        if (ReduceMotion) pulseAt = -10;
        ApplyDepth();
        Changed?.Invoke();
    }

    void Update()
    {
        if (!vignette) return;
        float t = Mathf.Clamp01((Time.unscaledTime - pulseAt) / .54f);
        vignette.intensity.value = .135f + .075f * Mathf.Sin(t * Mathf.PI);
    }

    void OnDestroy()
    {
        if (!profile) return;
        foreach (var component in profile.components) Destroy(component);
        Destroy(profile);
    }
}


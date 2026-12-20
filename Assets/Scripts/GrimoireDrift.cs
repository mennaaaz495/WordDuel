using UnityEngine;

public sealed class GrimoireDrift : MonoBehaviour
{
    public float phase;
    public float lift = .055f;
    public float sway = 4f;
    Vector3 rest;
    Quaternion rotation;
    void OnEnable() { rest = transform.localPosition; rotation = transform.localRotation; }
    void Update() {
        float t = Time.time * .9f + phase;
        transform.localPosition = rest + Vector3.up * (lift * Mathf.Sin(t));
        transform.localRotation = rotation * Quaternion.Euler(sway * Mathf.Sin(t*.72f), sway * Mathf.Cos(t*.83f), sway*.6f*Mathf.Sin(t));
    }
    void OnDisable() { transform.localPosition = rest; transform.localRotation = rotation; }
}

using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Animates the layered title background: spinning sunburst, pulsing rings, twinkling sparkles.
/// Uses unscaled time so it keeps moving even if Time.timeScale is 0 on the menu.
/// </summary>
public class TitleBackgroundAnimator : MonoBehaviour
{
    [Header("Sunburst")]
    public RectTransform rays;
    [Tooltip("Degrees per second. Negative spins the other way.")]
    public float raySpeed = 6f;

    [Header("Rings")]
    public RectTransform[] rings;
    [Tooltip("How much the rings grow/shrink (0.03 = 3%).")]
    public float ringPulse = 0.03f;
    public float ringSpeed = 1.5f;

    [Header("Sparkles")]
    public Graphic[] sparkles;
    public float sparkleSpeed = 2.5f;
    [Range(0f, 1f)] public float sparkleMinAlpha = 0.25f;
    [Range(0f, 1f)] public float sparkleMaxAlpha = 0.9f;

    Vector3[] _sparkleBaseScale;

    void Awake()
    {
        _sparkleBaseScale = new Vector3[sparkles.Length];
        for (int i = 0; i < sparkles.Length; i++)
            if (sparkles[i]) _sparkleBaseScale[i] = sparkles[i].rectTransform.localScale;
    }

    void Update()
    {
        float t = Time.unscaledTime;

        if (rays) rays.Rotate(0f, 0f, -raySpeed * Time.unscaledDeltaTime);

        for (int i = 0; i < rings.Length; i++)
        {
            if (!rings[i]) continue;
            float s = 1f + Mathf.Sin(t * ringSpeed + i * 0.8f) * ringPulse;
            rings[i].localScale = new Vector3(s, s, 1f);
        }

        for (int i = 0; i < sparkles.Length; i++)
        {
            var g = sparkles[i];
            if (!g) continue;
            float k = (Mathf.Sin(t * sparkleSpeed + i * 1.7f) + 1f) * 0.5f; // 0..1, offset per sparkle
            float s = Mathf.Lerp(0.6f, 1.15f, k);
            g.rectTransform.localScale = _sparkleBaseScale[i] * s;
            g.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * 20f);
            var c = g.color;
            c.a = Mathf.Lerp(sparkleMinAlpha, sparkleMaxAlpha, k);
            g.color = c;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Endless falling confetti made of UI Images, so it works on any Canvas
/// (including Screen Space - Overlay, where Particle Systems don't render).
/// Put it on a full-screen stretched RectTransform.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIConfetti : MonoBehaviour
{
    public Sprite[] sprites;
    public Color[] colors =
    {
        new Color32(0xFF, 0x40, 0x57, 0xFF), // red
        new Color32(0xFF, 0xC5, 0x31, 0xFF), // yellow
        new Color32(0x2D, 0xD3, 0x6F, 0xFF), // green
        new Color32(0x2E, 0x8B, 0xFF, 0xFF), // blue
        new Color32(0xFF, 0x8A, 0x2A, 0xFF), // orange
        Color.white,
    };

    [Min(0)] public int count = 70;
    public Vector2 fallSpeed = new Vector2(30f, 90f);     // min/max units per second
    public Vector2 spinSpeed = new Vector2(-160f, 160f);  // degrees per second
    public Vector2 scale = new Vector2(0.6f, 1.2f);
    public Vector2 alpha = new Vector2(0.35f, 0.8f);
    public float swayAmount = 25f;
    public float swaySpeed = 1.2f;

    class Piece
    {
        public RectTransform rt;
        public float speed, spin, phase, x;
    }

    readonly List<Piece> _pieces = new List<Piece>();
    RectTransform _area;

    void Start()
    {
        _area = (RectTransform)transform;
        if (sprites == null || sprites.Length == 0) return;
        Rect r = _area.rect;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Confetti", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_area, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

            var img = go.GetComponent<Image>();
            img.sprite = sprites[Random.Range(0, sprites.Length)];
            img.raycastTarget = false;
            img.SetNativeSize();
            var c = colors.Length > 0 ? colors[Random.Range(0, colors.Length)] : Color.white;
            c.a = Random.Range(alpha.x, alpha.y);
            img.color = c;

            float s = Random.Range(scale.x, scale.y);
            rt.localScale = new Vector3(s, s, 1f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

            var p = new Piece
            {
                rt = rt,
                speed = Random.Range(fallSpeed.x, fallSpeed.y),
                spin = Random.Range(spinSpeed.x, spinSpeed.y),
                phase = Random.Range(0f, Mathf.PI * 2f),
                x = Random.Range(r.xMin, r.xMax),
            };
            rt.anchoredPosition = new Vector2(p.x, Random.Range(r.yMin, r.yMax));
            _pieces.Add(p);
        }
    }

    void Update()
    {
        Rect r = _area.rect;
        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        foreach (var p in _pieces)
        {
            Vector2 pos = p.rt.anchoredPosition;
            pos.y -= p.speed * dt;
            if (pos.y < r.yMin - 40f)
            {
                pos.y = r.yMax + 40f;
                p.x = Random.Range(r.xMin, r.xMax);
            }
            pos.x = p.x + Mathf.Sin(t * swaySpeed + p.phase) * swayAmount;
            p.rt.anchoredPosition = pos;
            p.rt.Rotate(0f, 0f, p.spin * dt);
        }
    }
}

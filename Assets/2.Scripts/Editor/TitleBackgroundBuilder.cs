using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Funky Cards > Build Title Background
/// Builds the layered, animated title background under the selected Canvas.
/// Positions assume a Canvas Scaler with a 1920x1080 reference resolution.
/// </summary>
public static class TitleBackgroundBuilder
{
    const string Dir = "Assets/Art/UI/Title/BackgroundLayers/";

    // Sunburst centre in the 1920x1080 artwork is (960, 464) from the top-left.
    static readonly Vector2 Center = new Vector2(0f, 540f - 464.4f);

    // x, y (top-left pixels in the 1920x1080 artwork), star radius
    static readonly Vector3[] SparkleSpots =
    {
        new Vector3(420, 150, 46), new Vector3(1520, 120, 38), new Vector3(1640, 560, 30),
        new Vector3(300, 560, 34), new Vector3(960, 1030, 28),
    };

    [MenuItem("Tools/Funky Cards/Build Title Background")]
    static void Build()
    {
        Transform parent = Selection.activeTransform;
        Canvas canvas = parent ? parent.GetComponentInParent<Canvas>() : null;
        if (canvas == null)
        {
            canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("Build Title Background",
                    "Add a Canvas to the scene (GameObject > UI > Canvas) and select it first.", "OK");
                return;
            }
            parent = canvas.transform;
        }

        var root = NewRect("TitleBackground", parent);
        Stretch(root);
        root.SetAsFirstSibling();

        Stretch(NewImage("Base", root, "bg_base").rectTransform);

        var rays = NewImage("Rays", root, "bg_rays");
        Centered(rays, Center);

        string[] ringNames = { "small", "medium", "large" };
        var rings = new RectTransform[ringNames.Length];
        for (int i = 0; i < ringNames.Length; i++)
        {
            var ring = NewImage("Ring_" + ringNames[i], root, "bg_ring_" + ringNames[i]);
            Centered(ring, Center);
            rings[i] = ring.rectTransform;
        }

        var confettiRt = NewRect("Confetti", root);
        Stretch(confettiRt);
        var confetti = confettiRt.gameObject.AddComponent<UIConfetti>();
        confetti.sprites = new[] { Load("confetti_strip"), Load("confetti_dot") };

        var sparkles = new Graphic[SparkleSpots.Length];
        for (int i = 0; i < SparkleSpots.Length; i++)
        {
            var s = SparkleSpots[i];
            var img = NewImage("Sparkle_" + i, root, "bg_sparkle");
            float size = s.z * 2f / 0.88f; // the star fills 88% of the sprite
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.anchoredPosition = new Vector2(s.x - 960f, 540f - s.y);
            sparkles[i] = img;
        }

        Stretch(NewImage("Vignette", root, "bg_vignette").rectTransform);

        var anim = root.gameObject.AddComponent<TitleBackgroundAnimator>();
        anim.rays = rays.rectTransform;
        anim.rings = rings;
        anim.sparkles = sparkles;

        Undo.RegisterCreatedObjectUndo(root.gameObject, "Build Title Background");
        Selection.activeGameObject = root.gameObject;
    }

    static Sprite Load(string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + name + ".png");
        if (sprite == null)
            Debug.LogWarning($"[TitleBackgroundBuilder] Missing sprite {Dir}{name}.png (is it imported as Sprite?)");
        return sprite;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static Image NewImage(string name, Transform parent, string sprite)
    {
        var rt = NewRect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = Load(sprite);
        img.raycastTarget = false;
        img.SetNativeSize();
        return img;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void Centered(Image img, Vector2 pos)
    {
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
    }
}

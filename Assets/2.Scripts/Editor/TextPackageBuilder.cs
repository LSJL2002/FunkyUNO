using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Tools > Funky Cards > Build Text Package
/// Creates TextMeshPro font assets for the game fonts plus material presets that match the
/// chunky outlined UI art. Output: Assets/3.Art/Fonts/TMP. Safe to re-run (rebuilds presets,
/// keeps existing font assets so references in your scenes stay intact).
/// </summary>
public static class TextPackageBuilder
{
    const string FontDir = "Assets/3.Art/Fonts/";
    const string OutDir = "Assets/3.Art/Fonts/TMP/";
    const string Chars =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~…·•×÷±°";

    static readonly Color Ink = Hex("#1C0E3A");       // the outline colour used across the UI art
    static readonly Color SoftWhite = Hex("#F4ECFF");
    static readonly Color Muted = Hex("#6B5A8C");

    [MenuItem("Tools/Funky Cards/Build Text Package")]
    static void Build()
    {
        Directory.CreateDirectory(OutDir);

        var lilita = MakeFontAsset("LilitaOne-Regular.ttf", "Lilita One SDF");
        var semi = MakeFontAsset("Fredoka-SemiBold.ttf", "Fredoka SemiBold SDF");
        var bold = MakeFontAsset("Fredoka-Bold.ttf", "Fredoka Bold SDF");
        if (!lilita || !semi || !bold) return;

        // ---- Lilita One: titles, headers, buttons, badges
        Preset(lilita, "Title", Color.white, outline: 0.32f, dilate: 0.32f, underlayY: -0.9f, underlayDilate: 0.32f);
        Preset(lilita, "Button", Color.white, outline: 0.26f, dilate: 0.26f, underlayY: -0.55f, underlayDilate: 0.26f);
        Preset(lilita, "Badge", Color.white, outline: 0.2f, dilate: 0.18f);
        Preset(lilita, "Dark", Ink);

        // ---- Fredoka: readable body text
        Preset(semi, "Light", SoftWhite);
        Preset(semi, "Dark", Ink);
        Preset(semi, "Muted", Muted);
        Preset(semi, "Outline", Color.white, outline: 0.18f, dilate: 0.15f);
        Preset(bold, "Dark", Ink);
        Preset(bold, "Outline", Color.white, outline: 0.22f, dilate: 0.2f);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = lilita;
        EditorGUIUtility.PingObject(lilita);
        Debug.Log("[TextPackageBuilder] Font assets and presets written to " + OutDir);
    }

    static TMP_FontAsset MakeFontAsset(string ttf, string assetName)
    {
        string path = OutDir + assetName + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing) return existing;

        var font = AssetDatabase.LoadAssetAtPath<Font>(FontDir + ttf);
        if (!font)
        {
            Debug.LogError("[TextPackageBuilder] Missing font " + FontDir + ttf);
            return null;
        }

        // Big padding so the thick outlines and drop shadows have room in the SDF.
        var fa = TMP_FontAsset.CreateFontAsset(font, 72, 14, GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, true);
        fa.name = assetName;
        AssetDatabase.CreateAsset(fa, path);

        fa.material.name = assetName + " Material";
        AssetDatabase.AddObjectToAsset(fa.material, fa);
        foreach (var tex in fa.atlasTextures)
        {
            tex.name = assetName + " Atlas";
            AssetDatabase.AddObjectToAsset(tex, fa);
        }

        fa.TryAddCharacters(Chars, out _);
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        return fa;
    }

    /// <summary>Material presets are picked up by TMP when named "&lt;Font Asset&gt; - &lt;Preset&gt;".</summary>
    static void Preset(TMP_FontAsset fa, string presetName, Color face, float outline = 0f, float dilate = 0f,
        float underlayY = 0f, float underlayDilate = 0f)
    {
        string path = OutDir + fa.name + " - " + presetName + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew) mat = new Material(fa.material);
        else mat.CopyPropertiesFromMaterial(fa.material);
        mat.name = fa.name + " - " + presetName;

        mat.SetColor(ShaderUtilities.ID_FaceColor, face);
        mat.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
        mat.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
        mat.SetFloat(ShaderUtilities.ID_OutlineWidth, outline);
        if (outline > 0f) mat.EnableKeyword("OUTLINE_ON"); else mat.DisableKeyword("OUTLINE_ON");

        if (underlayY != 0f)
        {
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor(ShaderUtilities.ID_UnderlayColor, Ink);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, underlayY);
            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, underlayDilate);
            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
        }
        else
        {
            mat.DisableKeyword("UNDERLAY_ON");
        }

        ShaderUtilities.UpdateShaderRatios(mat);
        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }
}

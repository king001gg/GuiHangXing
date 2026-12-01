using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// 开源外部字体（OFL）：Barlow Condensed（标题/英文标签）+ JetBrains Mono（数字/键位）。
/// 字体源文件放在 Assets/Fonts/External，本类在编辑器里生成可序列化的 TMP 字体资产。
/// 中文继续使用 Noto Sans SC。
/// </summary>
public static class GuiHangXingExternalFontBuilder
{
    public const string DisplaySource = "Assets/Fonts/External/BarlowCondensed-Regular.ttf";
    public const string MonoSource = "Assets/Fonts/External/JetBrainsMono-Regular.ttf";
    public const string DisplayAsset = "Assets/Fonts/BarlowCondensed SDF.asset";
    public const string MonoAsset = "Assets/Fonts/JetBrainsMono SDF.asset";

    private const string Charset =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;·—-–_/\\%+×°()[]<>|&@#!?*'\"=" +
        "→←↑↓T−S";

    public static void EnsureFonts(out TMP_FontAsset display, out TMP_FontAsset mono)
    {
        display = EnsureFont(DisplaySource, DisplayAsset, "BarlowCondensed SDF");
        mono = EnsureFont(MonoSource, MonoAsset, "JetBrainsMono SDF");
    }

    private static TMP_FontAsset EnsureFont(string sourcePath, string assetPath, string assetName)
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null)
        {
            Prewarm(existing);
            return existing;
        }

        Font source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
        if (source == null)
        {
            Debug.LogWarning("GuiHangXing: 外部字体源文件缺失 -> " + sourcePath);
            return null;
        }

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            source, 90, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, true);
        if (fontAsset == null) return null;

        fontAsset.name = assetName;
        AssetDatabase.CreateAsset(fontAsset, assetPath);

        if (fontAsset.atlasTextures != null)
        {
            for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
            {
                Texture2D atlas = fontAsset.atlasTextures[i];
                if (atlas == null) continue;
                atlas.name = assetName + " Atlas " + i;
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            }
        }

        if (fontAsset.material != null)
        {
            fontAsset.material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        }

        Prewarm(fontAsset);
        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        return fontAsset;
    }

    private static void Prewarm(TMP_FontAsset fontAsset)
    {
        if (fontAsset == null) return;
        fontAsset.TryAddCharacters(Charset, out string _);
        if (fontAsset.atlasTexture != null) EditorUtility.SetDirty(fontAsset.atlasTexture);
        if (fontAsset.material != null) EditorUtility.SetDirty(fontAsset.material);
        EditorUtility.SetDirty(fontAsset);
    }

    /// <summary>
    /// 按名字把英文标题/数字标签替换成外部字体；含中文的文本保持 Noto Sans SC。
    /// </summary>
    public static void ApplySpecialFonts(Transform root)
    {
        if (root == null) return;
        EnsureFonts(out TMP_FontAsset display, out TMP_FontAsset mono);
        if (display == null && mono == null) return;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null || string.IsNullOrEmpty(text.text)) continue;
            if (ContainsChinese(text.text)) continue;

            string name = text.name;
            TMP_FontAsset target = null;

            if (IsDisplayName(name)) target = display;
            else if (IsMonoName(name)) target = mono;

            if (target == null) continue;
            ApplyFont(text, target);
        }
    }

    private static void ApplyFont(TMP_Text text, TMP_FontAsset font)
    {
        if (text == null || font == null) return;
        text.font = font;

        SerializedObject data = new SerializedObject(text);
        SerializedProperty fontAsset = data.FindProperty("m_fontAsset");
        if (fontAsset != null) fontAsset.objectReferenceValue = font;

        SerializedProperty sharedMaterial = data.FindProperty("m_sharedMaterial");
        if (sharedMaterial != null && font.material != null) sharedMaterial.objectReferenceValue = font.material;

        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(text);
    }

    private static bool ContainsChinese(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] >= 0x2E80) return true;
        }
        return false;
    }

    private static bool IsDisplayName(string name)
    {
        return name.Contains("Eyebrow") || name.Contains("Top Right") ||
               name.Contains("Mission Tag") || name.Contains("Tape Title") ||
               name.Contains("Legend") || name.Contains("Chart Title") ||
               name.Contains("Debrief Eyebrow") || name.Contains("Range") ||
               name.Contains("Desc") || name.Contains("Arrow") ||
               name.Contains("Action Label") || name.Contains("Launch Hint") ||
               name.Contains("Control Hint") || name.Contains("Launch Button") ||
               name.Contains("Start Button") || name.Contains("Prototype Button") ||
               name.Contains("Instructions Button") || name.Contains("Mission Button") ||
               name.Contains("Label") || name.Contains("Title");
    }

    private static bool IsMonoName(string name)
    {
        return name.Contains("Value") || name.Contains("Clock") || name.Contains("Tick") ||
               name.Contains("Countdown") || name.Contains("Number") || name.Contains("Key Hint") ||
               name.Contains("Key") || name.Contains("Stat Unit") || name.Contains("Seal") ||
               name.Contains("Meta") || name.Contains("Altitude Current") ||
               name.Contains("Altitude Next") || name.Contains("Pitch") ||
               name.Contains("Result Title") || name.Contains("CV");
    }

    public static List<string> MissingFonts()
    {
        List<string> missing = new List<string>();
        if (AssetDatabase.LoadAssetAtPath<Font>(DisplaySource) == null) missing.Add(DisplaySource);
        if (AssetDatabase.LoadAssetAtPath<Font>(MonoSource) == null) missing.Add(MonoSource);
        return missing;
    }
}

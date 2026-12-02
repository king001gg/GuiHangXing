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
    public const string DisplaySource = "Assets/Fonts/External/BarlowCondensed-Medium.ttf";
    public const string MonoSource = "Assets/Fonts/External/JetBrainsMono-Medium.ttf";
    public const string DisplayAsset = "Assets/Fonts/BarlowCondensed Medium SDF.asset";
    public const string MonoAsset = "Assets/Fonts/JetBrainsMono Medium SDF.asset";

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
    /// 兼容原有场景构建入口：保存各语义角色的字形与字体引用。
    /// </summary>
    public static void ApplySpecialFonts(Transform root)
    {
        // 角色已在创建文本时显式赋予；不再按名称猜测并覆盖字体。
        GuiHangXingUiTypography.PrewarmAndSave(root);
    }
    public static List<string> MissingFonts()
    {
        List<string> missing = new List<string>();
        if (AssetDatabase.LoadAssetAtPath<Font>(DisplaySource) == null) missing.Add(DisplaySource);
        if (AssetDatabase.LoadAssetAtPath<Font>(MonoSource) == null) missing.Add(MonoSource);
        return missing;
    }
}

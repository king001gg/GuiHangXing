using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>静态真实字重，避免 Unity 将可变中文字体解析成 Thin。</summary>
public static class GuiHangXingFontBuilder
{
    public const string SourceFontPath = "Assets/Fonts/NotoSansSC-Regular.ttf";
    public const string SemiboldSourcePath = "Assets/Fonts/NotoSansSC-SemiBold.ttf";
    public const string FontAssetPath = "Assets/Fonts/NotoSansSC Regular SDF.asset";
    public const string SemiboldAssetPath = "Assets/Fonts/NotoSansSC SemiBold SDF.asset";
    public const string FontAssetName = "NotoSansSC Regular SDF";
    private static TMP_FontAsset regularFont;
    private static TMP_FontAsset semiboldFont;

    [MenuItem("Tools/GuiHangXing/Rebuild Chinese TMP Font", false, 40)]
    public static void BuildFontMenu() { BuildFontAsset(); }

    public static void BuildFromCommandLine()
    {
        EnsureFonts(out TMP_FontAsset regular, out TMP_FontAsset semibold);
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(regular != null && semibold != null ? 0 : 1);
    }

    public static TMP_FontAsset BuildFontAsset()
    {
        EnsureFonts(out TMP_FontAsset regular, out TMP_FontAsset _);
        return regular;
    }

    public static void EnsureFonts(out TMP_FontAsset regular, out TMP_FontAsset semibold)
    {
        if (regularFont == null) regularFont = EnsureFont(SourceFontPath, FontAssetPath, FontAssetName);
        if (semiboldFont == null) semiboldFont = EnsureFont(SemiboldSourcePath, SemiboldAssetPath, "NotoSansSC SemiBold SDF");
        regular = regularFont;
        semibold = semiboldFont;
    }

    private static TMP_FontAsset EnsureFont(string sourcePath, string assetPath, string assetName)
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;
        Font source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
        if (source == null)
        {
            Debug.LogError("GuiHangXing: 静态字体缺失，请先运行 py tools/build_ui_fonts.py: " + sourcePath);
            return null;
        }
        TrueTypeFontImporter importer = AssetImporter.GetAtPath(sourcePath) as TrueTypeFontImporter;
        if (importer != null && (!importer.includeFontData || importer.fontTextureCase != FontTextureCase.Dynamic))
        {
            importer.includeFontData = true;
            importer.fontTextureCase = FontTextureCase.Dynamic;
            importer.SaveAndReimport();
            source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
        }
        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA,
            2048, 2048, AtlasPopulationMode.Dynamic, true);
        if (asset == null) return null;
        asset.name = assetName;
        AssetDatabase.CreateAsset(asset, assetPath);
        asset.TryAddCharacters(" 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz:/.-%+°−→←Δv·，。！？：；（）/发射任务成功失败桂航星油门分离姿态高度速度返回重试", out string _);
        foreach (Texture2D atlas in asset.atlasTextures)
        {
            if (atlas == null) continue;
            atlas.name = assetName + " Atlas";
            if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, asset);
            EditorUtility.SetDirty(atlas);
        }
        asset.material.name = assetName + " Material";
        if (!AssetDatabase.Contains(asset.material)) AssetDatabase.AddObjectToAsset(asset.material, asset);
        EditorUtility.SetDirty(asset.material);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        Debug.Log("GuiHangXing: 真实中文字体 " + asset.faceInfo.styleName + " -> " + assetPath);
        return asset;
    }
}

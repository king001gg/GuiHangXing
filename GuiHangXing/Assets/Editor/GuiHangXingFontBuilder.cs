using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// 从随工程分发的 Noto Sans SC 字体生成 TextMeshPro 字体资产。
/// 生成的字体资产供 HUD、任务简报、按钮等中文 UI 使用。
/// </summary>
public static class GuiHangXingFontBuilder
{
    public const string SourceFontPath = "Assets/Fonts/NotoSansSC-VF.ttf";
    public const string FontAssetPath = "Assets/Fonts/NotoSansSC SDF.asset";
    public const string FontAssetName = "NotoSansSC SDF";

    [MenuItem("Tools/GuiHangXing/Rebuild Chinese TMP Font", false, 40)]
    public static void BuildFontMenu()
    {
        BuildFontAsset();
    }

    public static void BuildFromCommandLine()
    {
        TMP_FontAsset fontAsset = BuildFontAsset();
        EditorApplication.Exit(fontAsset != null ? 0 : 1);
    }

    public static TMP_FontAsset BuildFontAsset()
    {
        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (sourceFont == null)
        {
            Debug.LogError("GuiHangXing: 找不到中文字体：" + SourceFontPath);
            return null;
        }

        EnsureFontImportSettings();

        // 动态字体资产：UI 中出现的字符会按需加入 SDF 图集。
        // 这里先预热基础 ASCII 和少量常用汉字，减少运行时首次排版的压力。
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            sourceFont,
            90,
            9,
            GlyphRenderMode.SDFAA,
            2048,
            2048,
            AtlasPopulationMode.Dynamic,
            true);

        if (fontAsset == null)
        {
            Debug.LogError("GuiHangXing: TMP 无法加载字体，请确认字体文件有效：" + SourceFontPath);
            return null;
        }

        fontAsset.name = FontAssetName;

        // 预热：只包含 ASCII 和少量标点，中文交给运行时动态生成。
        fontAsset.TryAddCharacters(" 0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz:/.-%+°", out string missing);

        if (!string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning("GuiHangXing: 字体预热缺少字符：" + missing);
        }

        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath) != null)
        {
            AssetDatabase.DeleteAsset(FontAssetPath);
        }

        AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

        // 字体图集与材质作为子资产写入 .asset 文件，否则重新打开工程会丢失。
        Texture2D atlas = fontAsset.atlasTextures[0];
        if (atlas != null)
        {
            atlas.name = FontAssetName + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, fontAsset);
        }

        Material material = fontAsset.material;
        if (material != null)
        {
            material.name = FontAssetName + " Material";
            AssetDatabase.AddObjectToAsset(material, fontAsset);
        }

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(FontAssetPath);

        TMP_FontAsset savedAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (savedAsset == null)
        {
            Debug.LogError("GuiHangXing: 字体资产保存失败：" + FontAssetPath);
            return null;
        }

        Debug.Log("GuiHangXing: 中文 TMP 字体资产已生成 -> " + FontAssetPath);
        return savedAsset;
    }

    private static void EnsureFontImportSettings()
    {
        TrueTypeFontImporter importer = AssetImporter.GetAtPath(SourceFontPath) as TrueTypeFontImporter;
        if (importer == null) return;

        // 让字体数据随工程提供，保证打包后动态生成 glyph 时仍可读取字体源。
        importer.includeFontData = true;
        importer.fontTextureCase = FontTextureCase.Dynamic;
        importer.SaveAndReimport();
    }
}

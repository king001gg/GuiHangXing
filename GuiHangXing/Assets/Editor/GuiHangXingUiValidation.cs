using System;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>编辑器内的字体/场景验证；不包含运行期测试入口。</summary>
public static class GuiHangXingUiValidation
{
    private static readonly string[] Scenes = {
        "Assets/Scenes/GuiHangXingEntry.unity",
        "Assets/Scenes/GuiHangXingLevel2.unity",
        "Assets/Scenes/GuiHangXingPrototype.unity"
    };

    public static void RebuildAllFromCommandLine()
    {
        Run(() => {
            GuiHangXingFontBuilder.EnsureFonts(out TMP_FontAsset regular, out TMP_FontAsset semibold);
            Require(regular != null && semibold != null, "Static Chinese fonts missing");
            Rebuild(typeof(GuiHangXingEntrySceneBuilder), "RebuildEntryScene");
            Rebuild(typeof(GuiHangXingLevel2SceneBuilder), "RebuildLevel2Scene");
            Rebuild(typeof(GuiHangXingSceneBuilder), "RebuildScene");
            ValidateFonts();
            ValidateScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("CINEMATIC_UI_REBUILD_OK");
        });
    }

    public static void ValidateFontsFromCommandLine() { Run(ValidateFonts); }
    public static void ValidateScenesFromCommandLine() { Run(ValidateScenes); }

    private static void Run(Action action)
    {
        try { action(); Debug.Log("CINEMATIC_UI_VALIDATION_OK"); EditorApplication.Exit(0); }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }

    private static void Rebuild(Type builder, string method)
    {
        MethodInfo entry = builder.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
        Require(entry != null, "Builder entry not found: " + builder.Name + "." + method);
        Require((bool)entry.Invoke(null, new object[] { false }), "Scene rebuild failed: " + builder.Name);
    }

    private static void ValidateFonts()
    {
        foreach (string path in new[] { GuiHangXingFontBuilder.FontAssetPath, GuiHangXingFontBuilder.SemiboldAssetPath })
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            Require(font != null, "Font missing: " + path);
            Require(!font.faceInfo.styleName.Contains("Thin"), "Thin font still present: " + path);
            Require(font.sourceFontFile != null && font.material != null && font.atlasTexture != null,
                "Font source/material/atlas not persistent: " + path);
            const string sample = "桂航星发射入轨成功失败油门分离手动锁定姿态重试返回菜单0123456789 −→←Δv°%";
            bool hasGlyphs = font.HasCharacters(sample, out uint[] missing, false, true);
            Require(hasGlyphs, "Font glyphs missing in " + path + ": " + string.Join(",", missing ?? new uint[0]));
            Debug.Log("FONT_OK " + font.name + " / " + font.faceInfo.styleName);
        }
        TMP_FontAsset regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingFontBuilder.FontAssetPath);
        TMP_FontAsset mono = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingExternalFontBuilder.MonoAsset);
        Require(mono != null && mono.fallbackFontAssetTable != null && mono.fallbackFontAssetTable.Contains(regular),
            "Mixed Chinese/numeric text requires Chinese fallback");
    }

    private static void ValidateScenes()
    {
        EditorBuildSettingsScene[] settings = EditorBuildSettings.scenes;
        Require(settings.Length == Scenes.Length, "Build must contain exactly three scenes");
        for (int i = 0; i < Scenes.Length; i++)
        {
            Require(settings[i].enabled && settings[i].path == Scenes[i], "Build scene order differs at " + i);
            var scene = EditorSceneManager.OpenScene(Scenes[i], OpenSceneMode.Single);
            int textCount = 0, buttons = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                        "Missing script in " + scene.name + ": " + child.name);
                foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    Require(text.font != null && text.fontSharedMaterial != null, "Missing text font/material: " + text.name);
                    Require(!text.font.faceInfo.styleName.Contains("Thin"), "Thin text remains: " + text.name);
                    textCount++;
                }
                buttons += root.GetComponentsInChildren<Button>(true).Length;
            }
            Require(textCount > 10 && buttons >= 3, "Incomplete UI scene: " + scene.name);
            Debug.Log("SCENE_OK " + scene.name + " / texts=" + textCount + " / buttons=" + buttons);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

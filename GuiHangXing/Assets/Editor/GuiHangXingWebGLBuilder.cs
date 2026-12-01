using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// “桂航星”WebGL 构建入口。
/// 既可在编辑器菜单中点击，也可在批处理模式下调用：
///   Unity.exe -batchmode -quit -projectPath ... -buildTarget WebGL
///             -executeMethod GuiHangXingWebGLBuilder.BuildFromCommandLine
/// 输出目录固定为 <工程根目录>/Builds/WebGL。
///
/// 场景顺序：
///   1. GuiHangXingEntry      —— 游戏入口（主菜单，启动场景）
///   2. GuiHangXingLevel2     —— 第二关：发射入轨
///   3. GuiHangXingPrototype  —— 第一版原型（四关卡）
/// 缺失的场景会自动跳过；如果入口场景尚未生成，则按第二关/原型的顺序启动。
/// </summary>
public static class GuiHangXingWebGLBuilder
{
    private const string EntryScenePath = "Assets/Scenes/GuiHangXingEntry.unity";
    private const string Level2ScenePath = "Assets/Scenes/GuiHangXingLevel2.unity";
    private const string PrototypeScenePath = "Assets/Scenes/GuiHangXingPrototype.unity";
    private const string OutputFolder = "Builds/WebGL";

    [MenuItem("Tools/GuiHangXing/Build WebGL", false, 30)]
    public static void BuildWebGLMenu()
    {
        BuildWebGL(false);
    }

    /// <summary>命令行批处理入口。</summary>
    public static void BuildFromCommandLine()
    {
        BuildWebGL(true);
    }

    private static void BuildWebGL(bool fromCommandLine)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string outputPath = Path.Combine(projectRoot, OutputFolder);

        bool hasLevel2 = File.Exists(Path.Combine(projectRoot, Level2ScenePath));
        bool hasPrototype = File.Exists(Path.Combine(projectRoot, PrototypeScenePath));

        List<string> sceneList = new List<string>();
        if (File.Exists(Path.Combine(projectRoot, EntryScenePath))) sceneList.Add(EntryScenePath);
        if (hasLevel2) sceneList.Add(Level2ScenePath);
        if (hasPrototype) sceneList.Add(PrototypeScenePath);

        if (sceneList.Count == 0)
        {
            Fail("找不到任何可构建场景。请先运行 Tools > GuiHangXing > Rebuild Playable Scene。", fromCommandLine);
            return;
        }

        string[] scenes = sceneList.ToArray();

        // 诊断用：GHX_BUILD_SCENES 环境变量可覆盖构建场景列表（分号分隔）。
        string sceneOverride = Environment.GetEnvironmentVariable("GHX_BUILD_SCENES");
        if (!string.IsNullOrEmpty(sceneOverride))
        {
            List<string> overrideList = new List<string>();
            string[] parts = sceneOverride.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (trimmed.Length > 0 && File.Exists(Path.Combine(projectRoot, trimmed)))
                {
                    overrideList.Add(trimmed);
                }
            }
            if (overrideList.Count > 0)
            {
                scenes = overrideList.ToArray();
                Debug.Log("GuiHangXing: 诊断构建覆盖场景 = " + sceneOverride);
            }
        }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            Debug.Log("GuiHangXing: 正在切换构建目标到 WebGL...");
            bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.WebGL,
                BuildTarget.WebGL);

            if (!switched)
            {
                Fail("切换 WebGL 构建目标失败。请确认已安装 WebGL Build Support。", fromCommandLine);
                return;
            }
        }

        // WebGL 平台必须使用 IL2CPP。
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.WebGL, ScriptingImplementation.IL2CPP);

        // 本地预览不启用压缩，避免浏览器因服务器未配置 Content-Encoding 而无法加载。
        // 正式部署时可改为 Brotli / Gzip，并在 Web 服务器配置对应响应头。
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.threadsSupport = false;

        // 关闭 WebGL 的 IndexedDB 数据缓存：
        // 2022.3 的 WebGL 在“构建后首次加载 / 切换场景”时偶发
        // “The file 'level0' is corrupted” 的缓存竞态，关闭缓存可稳定加载。
        PlayerSettings.WebGL.dataCaching = false;

        // 明确关闭开发构建/调试符号，避免 IL2CPP 生成体积更大的 debug wasm，
        // 同时降低 WebGL 链接阶段耗时。
        EditorUserBuildSettings.development = false;
        EditorUserBuildSettings.allowDebugging = false;
        EditorUserBuildSettings.connectProfiler = false;

        // 使用工程自带的响应式模板，让游戏填满浏览器而不是固定 960×600 画布。
        PlayerSettings.WebGL.template = "PROJECT:GuiHangXing";

        if (Directory.Exists(outputPath))
        {
            Debug.Log("GuiHangXing: 清理旧 WebGL 构建目录：" + outputPath);
            Directory.Delete(outputPath, true);
        }
        Directory.CreateDirectory(outputPath);

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        Debug.Log("GuiHangXing: 开始构建 WebGL -> " + outputPath +
                  "，场景 = " + string.Join(", ", scenes));
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        Debug.Log(
            "GuiHangXing: WebGL 构建结束。Result=" + summary.result +
            "，Errors=" + summary.totalErrors +
            "，Warnings=" + summary.totalWarnings +
            "，Size=" + (summary.totalSize / (1024.0 * 1024.0)).ToString("F1") + " MB");

        if (summary.result != BuildResult.Succeeded)
        {
            Fail("WebGL 构建失败，请查看 Editor 日志。", fromCommandLine);
            return;
        }

        Debug.Log("GuiHangXing: WebGL 构建成功。进入 Builds/WebGL 后启动本地 HTTP 服务即可预览。");

        if (fromCommandLine)
        {
            EditorApplication.Exit(0);
        }
        else
        {
            EditorUtility.RevealInFinder(outputPath);
        }
    }

    private static void Fail(string message, bool fromCommandLine)
    {
        Debug.LogError("GuiHangXing: " + message);

        if (fromCommandLine)
        {
            EditorApplication.Exit(1);
        }
        else
        {
            EditorUtility.DisplayDialog("GuiHangXing WebGL", message, "OK");
        }
    }
}

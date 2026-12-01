using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 生成《桂航星》游戏入口（主菜单）场景。
///
/// 入口页内容：
///   - 背景：黄昏发射场 + 静态火箭模型，相机缓慢漂移；
///   - 左侧：标题、副标题、玩法简介、开始按钮、原型任务、操作说明、版本号；
///   - 右下：第二关任务目标卡片；
///   - 操作说明弹层：键位说明（第二关 + 原型任务）。
///
/// 构建顺序：入口场景 → 第二关 → 原型场景（入口为 WebGL 启动场景）。
///
/// 命令行入口：
///   Unity.exe -batchmode -quit -nographics -projectPath <工程目录>
///     -executeMethod GuiHangXingEntrySceneBuilder.RebuildEntryFromCommandLine
/// </summary>
public static class GuiHangXingEntrySceneBuilder
{
    public const string EntryScenePath = "Assets/Scenes/GuiHangXingEntry.unity";
    public const string Level2ScenePath = "Assets/Scenes/GuiHangXingLevel2.unity";
    public const string PrototypeScenePath = "Assets/Scenes/GuiHangXingPrototype.unity";

    private const string ScenesFolder = "Assets/Scenes";
    private const string MaterialsFolder = "Assets/Materials";
    private const float RocketStartHeight = 1.35f;

    private static Sprite uiSprite;

    private static readonly Color HudCyan = new Color(0.52f, 1f, 0.88f);
    private static readonly Color HudGold = new Color(1f, 0.77f, 0.3f);
    private static readonly Color HudWhite = new Color(0.86f, 0.93f, 0.96f);
    private static readonly Color HudDim = new Color(0.62f, 0.71f, 0.76f);
    private static readonly Color PanelDarker = new Color(0.006f, 0.014f, 0.024f, 0.94f);
    private static readonly Color PanelDark = new Color(0.008f, 0.025f, 0.042f, 0.82f);
    private static readonly Color ButtonTeal = new Color(0.04f, 0.33f, 0.36f, 0.96f);
    private static readonly Color ButtonGold = new Color(0.55f, 0.34f, 0.08f, 0.96f);

    private sealed class UiRefs
    {
        public GameObject canvasObject;
        public Button startButton;
        public Button prototypeButton;
        public Button instructionsButton;
        public Button closeInstructionsButton;
        public GameObject instructionsPanel;
    }

    [MenuItem("Tools/GuiHangXing/Rebuild Entry Scene", false, 15)]
    public static void RebuildEntryMenu()
    {
        RebuildEntryScene(true);
    }

    public static void RebuildEntryFromCommandLine()
    {
        bool ok = RebuildEntryScene(false);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    private static bool RebuildEntryScene(bool fromMenu)
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            if (fromMenu) EditorApplication.delayCall += RebuildEntryMenu;
            return false;
        }

        if (fromMenu && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

        TMP_FontAsset chineseFont = GuiHangXingSceneBuilder.LoadOrCreateChineseFont();
        if (chineseFont == null)
        {
            Debug.LogError("GuiHangXing: 中文字体资产不可用，入口场景生成中止。");
            return false;
        }

        GuiHangXingBuildUtility.EnsureFolder(ScenesFolder);
        GuiHangXingBuildUtility.EnsureFolder(MaterialsFolder);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientLight = new Color(0.24f, 0.28f, 0.34f);
        RenderSettings.ambientMode = AmbientMode.Flat;

        Material skyMaterial;
        GameObject starfield;
        ParticleSystem starParticles;
        GuiHangXingSceneBuilder.BuildSky(out skyMaterial, out starfield, out starParticles);

        Light sun = GuiHangXingSceneBuilder.CreateSun();
        GameObject launchSiteRoot = GuiHangXingSceneBuilder.BuildLaunchSite();

        // ---------------- 背景：静态火箭 ----------------

        GuiHangXingRocketBuilder.Result rocketResult =
            GuiHangXingRocketBuilder.Build(new Vector3(0f, RocketStartHeight, 0f));

        GameObject rocketRoot = rocketResult.root;

        // 入口页只做展示：移除原型玩法脚本，保留模型与粒子对象。
        RemoveComponentsInChildren<RocketController>(rocketRoot);
        RemoveComponentsInChildren<RocketVisualController>(rocketRoot);
        RemoveComponentsInChildren<DetachedStage>(rocketRoot);
        RemoveComponentsInChildren<RocketBoosterVisuals>(rocketRoot);

        // 与第二关一致的两助推构型。
        SetActiveDeep(rocketRoot.transform, "Booster Outer Left", false);
        SetActiveDeep(rocketRoot.transform, "Booster Outer Right", false);

        // ---------------- 相机 ----------------

        Camera camera = GuiHangXingSceneBuilder.CreateCamera(rocketRoot.transform);
        Transform cameraRig = GuiHangXingSceneBuilder.GetCameraRig(camera);

        PrototypeCameraFollow legacyFollow = cameraRig != null ? cameraRig.GetComponent<PrototypeCameraFollow>() : null;
        if (legacyFollow != null) Object.DestroyImmediate(legacyFollow);

        if (cameraRig != null)
        {
            cameraRig.position = new Vector3(-7f, 6.5f, -25f);
            cameraRig.rotation = Quaternion.identity;
            cameraRig.gameObject.AddComponent<EntryCameraDrift>();
        }

        camera.transform.localPosition = Vector3.zero;
        camera.transform.localRotation = Quaternion.identity;
        camera.fieldOfView = 55f;
        camera.farClipPlane = 5000f;

        // 高级感：自研后处理 + 镜头反馈。
        Shader postShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/GuiHangXingPost.shader");
        CinematicPostFX postFx = camera.gameObject.AddComponent<CinematicPostFX>();
        SerializedObject postData = new SerializedObject(postFx);
        if (postShader != null) postData.FindProperty("postShader").objectReferenceValue = postShader;
        postData.ApplyModifiedPropertiesWithoutUndo();
        camera.gameObject.AddComponent<CameraFeedback>();

        // ---------------- UI ----------------

        // 新建场景后重新加载字体，避免批处理模式下引用失效。
        chineseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingFontBuilder.FontAssetPath);
        if (chineseFont == null)
        {
            chineseFont = GuiHangXingSceneBuilder.LoadOrCreateChineseFont();
        }
        if (chineseFont == null)
        {
            Debug.LogError("GuiHangXing: 入口场景 UI 字体加载失败。");
            return false;
        }

        UiRefs ui = BuildUi(chineseFont);

        // 标题 / 按钮的编排入场动画。
        EntryIntro intro = ui.canvasObject.AddComponent<EntryIntro>();
        SerializedObject introData = new SerializedObject(intro);
        SerializedProperty elements = introData.FindProperty("elements");
        string[] elementNames =
        {
            "Eyebrow", "Title", "Title Rule", "Subtitle", "Tagline",
            "Start Button", "Prototype Button", "Instructions Button",
            "Meta Strip", "Annotation", "Top Right"
        };
        elements.arraySize = elementNames.Length;
        for (int i = 0; i < elementNames.Length; i++)
        {
            Transform element = FindDeep(ui.canvasObject.transform, elementNames[i]);
            elements.GetArrayElementAtIndex(i).objectReferenceValue = element as RectTransform;
        }
        introData.ApplyModifiedPropertiesWithoutUndo();

        TMP_FontAsset finalFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingFontBuilder.FontAssetPath);
        if (finalFont == null) finalFont = chineseFont;
        ApplyFontToAllTexts(ui.canvasObject.transform, finalFont);
        PrewarmFont(finalFont, ui.canvasObject.transform);

        if (sun != null && RenderSettings.sun != sun) RenderSettings.sun = sun;

        bool saved = EditorSceneManager.SaveScene(scene, EntryScenePath);
        if (!saved)
        {
            Debug.LogError("GuiHangXing: 入口场景保存失败：" + EntryScenePath);
            return false;
        }

        ConfigureBuildSettings();
        AssetDatabase.SaveAssets();

        Debug.Log("GuiHangXing: 游戏入口场景已生成 -> " + EntryScenePath);

        if (fromMenu)
        {
            EditorUtility.DisplayDialog(
                "GuiHangXing",
                "游戏入口场景已生成并打开：\n" + EntryScenePath + "\n\n点击 Play 运行，或执行 Build WebGL。",
                "开始");
        }

        return true;
    }

    // ---------------- UI 构建 ----------------

    private static UiRefs BuildUi(TMP_FontAsset font)
    {
        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        UiRefs ui = new UiRefs();

        GameObject canvasObject = new GameObject(
            "HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        CreateEventSystem();
        ui.canvasObject = canvasObject;

        // ===== 电影黑边 / 取景框 =====
        CreateLetterbox(canvasObject.transform);
        CreateCornerMarks(canvasObject.transform);

        // ===== 压暗渐变 =====
        Sprite leftGradient = GuiHangXingProceduralTextures.GetOrCreateScrimSprite(
            "UiLeftScrim",
            new Color(0.016f, 0.024f, 0.039f, 0.985f),
            0.48f, 1.35f);
        CreateGradientImage(
            canvasObject.transform, "Left Scrim", leftGradient,
            new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, 0f);

        Sprite bottomGradient = GuiHangXingProceduralTextures.GetOrCreateGradientSprite(
            "UiBottomScrim",
            new Color(0.016f, 0.020f, 0.028f, 0.95f),
            new Color(0.016f, 0.020f, 0.028f, 0f),
            true);
        CreateGradientImage(
            canvasObject.transform, "Bottom Scrim", bottomGradient,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), 380f);

        Sprite topGradient = GuiHangXingProceduralTextures.GetOrCreateGradientSprite(
            "UiTopScrim",
            new Color(0.016f, 0.020f, 0.028f, 0.55f),
            new Color(0.016f, 0.020f, 0.028f, 0f),
            true);
        CreateGradientImage(
            canvasObject.transform, "Top Scrim", topGradient,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), 220f);

        // ===== 右上 / 左上信息 =====
        CreateTrackedText(
            canvasObject.transform, "Top Right",
            "发射场 02\n2026 / 黄昏", font, 14f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-115f, -100f), new Vector2(460f, 64f), 8f, 1.6f);

        // ===== 标题区 =====
        CreateTrackedText(
            canvasObject.transform, "Eyebrow", "桂航星 · 运载火箭模拟",
            font, 18f, GuiHangXingUiTheme.Ice,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(115f, -150f), new Vector2(900f, 30f), 12f, 1f);

        CreateTrackedText(
            canvasObject.transform, "Title", "桂航星",
            font, 150f, new Color(0.957f, 0.925f, 0.867f),
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(106f, -188f), new Vector2(900f, 210f), 22f, 1f);

        CreateRule(
            canvasObject.transform, "Title Rule",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(115f, -412f), new Vector2(560f, 2f),
            new Color(0.941f, 0.722f, 0.376f, 0.55f));

        CreateTrackedText(
            canvasObject.transform, "Subtitle", "运载火箭发射模拟",
            font, 36f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(115f, -438f), new Vector2(760f, 52f), 10f, 1f);

        CreateTrackedText(
            canvasObject.transform, "Tagline",
            "点火升空 · 重力转向 · 控制 MAX Q · 级间分离",
            font, 16f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(115f, -504f), new Vector2(760f, 30f), 6f, 1f);

        // ===== 编号菜单 =====
        Vector2 rowSize = new Vector2(780f, 86f);
        ui.startButton = CreateMenuRow(
            canvasObject.transform, "Start Button", "01", "开始发射 · 第二关",
            "目标 70 公里 · 2000 米/秒", font, new Vector2(106f, -566f), rowSize);

        UiMenuRow startRow = ui.startButton.GetComponent<UiMenuRow>();
        if (startRow != null)
        {
            SerializedObject startRowData = new SerializedObject(startRow);
            startRowData.FindProperty("activeByDefault").boolValue = true;
            startRowData.ApplyModifiedPropertiesWithoutUndo();
        }

        ui.prototypeButton = CreateMenuRow(
            canvasObject.transform, "Prototype Button", "02", "原型任务 · 四关卡",
            "可玩原型 · 四关卡", font, new Vector2(106f, -652f), rowSize);

        ui.instructionsButton = CreateMenuRow(
            canvasObject.transform, "Instructions Button", "03", "操作说明 · 键位",
            "键位与操作说明", font, new Vector2(106f, -738f), rowSize);

        // ===== 底部元数据 =====
        CreateRule(
            canvasObject.transform, "Meta Rule",
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(115f, 132f), new Vector2(780f, 1f), GuiHangXingUiTheme.Hair(0.14f));

        CreateTrackedText(
            canvasObject.transform, "Meta Strip",
            "V2.0 · UNITY 2022.3 · WEBGL", font, 13f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.BottomLeft,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(115f, 96f), new Vector2(520f, 24f), 8f, 1f);

        CreateTrackedText(
            canvasObject.transform, "Meta Right",
            "1920 × 1080 · 目标 60 帧", font, 13f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.BottomRight,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(615f, 96f), new Vector2(280f, 24f), 8f, 1f);

        // ===== 右下角发射场注释 =====
        CreateRule(
            canvasObject.transform, "Annotation Rule",
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-115f, 186f), new Vector2(300f, 1f), GuiHangXingUiTheme.Hair(0.22f));

        CreateTrackedText(
            canvasObject.transform, "Annotation",
            "发射场 02 · 黄昏", font, 15f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.BottomRight,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-115f, 146f), new Vector2(300f, 26f), 8f, 1f);

        CreateTrackedText(
            canvasObject.transform, "Annotation WIND",
            "风速 3.2 米/秒 · 能见度 12 公里", font, 13f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.BottomRight,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-115f, 118f), new Vector2(300f, 24f), 6f, 1f);

        // ===== 操作说明弹层 =====
        GameObject instructionsPanel = CreatePanel(
            canvasObject.transform, "Instructions Panel",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1100f, 720f), GuiHangXingUiTheme.PanelDeep, true);
        CreateBorder(instructionsPanel.transform, GuiHangXingUiTheme.Hair(0.2f), 1f);
        ui.instructionsPanel = instructionsPanel;

        CreateTrackedText(
            instructionsPanel.transform, "Instructions Title", "操作说明",
            font, 42f, GuiHangXingUiTheme.Gold, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(56f, -46f), new Vector2(600f, 56f), 10f, 1f);

        CreateTrackedText(
            instructionsPanel.transform, "Instructions Eyebrow", "键位说明 · 桂航星",
            font, 13f, GuiHangXingUiTheme.Ice, TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-56f, -52f), new Vector2(400f, 26f), 10f, 1f);

        CreateText(
            instructionsPanel.transform, "Instructions Body",
            "<b>第二关 · 发射入轨</b>\n" +
            "A / D 或 ← / → ：压杆（按住临时手动，松开后锁定姿态）\n" +
            "W / S 或 ↑ / ↓ ：连续调节油门\n" +
            "1 / 2 / 3 / 0 ：油门预设 100% / 70% / 50% / 0%\n" +
            "Space ：分离（助推器 → 抛整流罩 → 抛芯一级）\n" +
            "T ：切换 SAS 模式（锁定姿态 / 顺行 / 逆行 / 地平线）\n" +
            "R ：重开关卡    Esc ：返回入口    M ：地图轨迹\n\n" +
            "<b>原型任务 · 第一版四关卡</b>\n" +
            "选择任务与火箭配置 → 开始倒计时 → Enter 或按钮发射\n" +
            "A / D 压杆 · Space 级间分离 · R 重开    Esc ：返回入口",
            font, 22f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -136f), new Vector2(960f, 440f), true);

        ui.closeInstructionsButton = CreateGhostButton(
            instructionsPanel.transform, "Close Button", "关闭", "ESC", font,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 56f), new Vector2(260f, 62f));

        // ===== 入口页控制器 =====
        EntryMenuController controller = canvasObject.AddComponent<EntryMenuController>();
        SerializedObject controllerData = new SerializedObject(controller);
        controllerData.FindProperty("startButton").objectReferenceValue = ui.startButton;
        controllerData.FindProperty("prototypeButton").objectReferenceValue = ui.prototypeButton;
        controllerData.FindProperty("instructionsButton").objectReferenceValue = ui.instructionsButton;
        controllerData.FindProperty("closeInstructionsButton").objectReferenceValue = ui.closeInstructionsButton;
        controllerData.FindProperty("instructionsPanel").objectReferenceValue = ui.instructionsPanel;
        controllerData.ApplyModifiedPropertiesWithoutUndo();

        return ui;
    }

    // ---------------- U1 新版 UI 控件 ----------------

    private static void CreateLetterbox(Transform parent)
    {
        CreatePanel(
            parent, "Letterbox Top",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 40f), new Color(0.008f, 0.012f, 0.020f, 1f), false);
        CreatePanel(
            parent, "Letterbox Bottom",
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, 40f), new Color(0.008f, 0.012f, 0.020f, 1f), false);
    }

    private static void CreateCornerMarks(Transform parent)
    {
        float inset = 56f;
        float length = 16f;
        Color color = GuiHangXingUiTheme.Hair(0.30f);

        CreateRule(parent, "Corner TL H", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(inset, -inset), new Vector2(length, 1f), color);
        CreateRule(parent, "Corner TL V", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(inset, -inset), new Vector2(1f, length), color);

        CreateRule(parent, "Corner TR H", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-inset, -inset), new Vector2(length, 1f), color);
        CreateRule(parent, "Corner TR V", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-inset, -inset), new Vector2(1f, length), color);

        CreateRule(parent, "Corner BL H", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(inset, inset), new Vector2(length, 1f), color);
        CreateRule(parent, "Corner BL V", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(inset, inset), new Vector2(1f, length), color);

        CreateRule(parent, "Corner BR H", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-inset, inset), new Vector2(length, 1f), color);
        CreateRule(parent, "Corner BR V", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-inset, inset), new Vector2(1f, length), color);
    }

    private static void CreateGradientImage(
        Transform parent, string name, Sprite sprite,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, float height)
    {
        GameObject gradient = new GameObject(name, typeof(RectTransform), typeof(Image));
        gradient.transform.SetParent(parent, false);

        RectTransform rect = gradient.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;

        if (height > 0f)
        {
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, height);
        }
        else
        {
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        Image image = gradient.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.color = Color.white;
        image.raycastTarget = false;
        image.preserveAspect = false;
    }

    private static void CreateRule(
        Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPosition, Vector2 size, Color color)
    {
        GameObject rule = new GameObject(name, typeof(RectTransform), typeof(Image));
        rule.transform.SetParent(parent, false);

        RectTransform rect = rule.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Image image = rule.GetComponent<Image>();
        image.sprite = uiSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
    }

    private static void CreateBorder(Transform parent, Color color, float thickness)
    {
        CreateRule(parent, "Border Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, thickness), color);
        CreateRule(parent, "Border Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, thickness), color);
        CreateRule(parent, "Border Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(thickness, 0f), color);
        CreateRule(parent, "Border Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
            Vector2.zero, new Vector2(thickness, 0f), color);
    }

    private static TMP_Text CreateTrackedText(
        Transform parent, string objectName, string content, TMP_FontAsset font, float fontSize,
        Color color, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPosition, Vector2 size, float tracking, float lineSpacing)
    {
        TMP_Text text = CreateText(
            parent, objectName, content, font, fontSize, color, alignment,
            anchorMin, anchorMax, pivot, anchoredPosition, size, false);

        TMP_Text tmp = text;
        tmp.characterSpacing = tracking;
        tmp.lineSpacing = (lineSpacing - 1f) * 100f;
        return tmp;
    }

    private static Button CreateMenuRow(
        Transform parent, string objectName, string number, string label, string description,
        TMP_FontAsset font, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject rowObject = CreatePanel(
            parent, objectName,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            anchoredPosition, size, new Color(0f, 0f, 0f, 0f), true);

        Image rowImage = rowObject.GetComponent<Image>();
        rowImage.raycastTarget = true;

        Button button = rowObject.AddComponent<Button>();
        button.targetGraphic = rowImage;
        button.transition = Selectable.Transition.None;

        Image hoverFill = CreatePanel(
            rowObject.transform, "Hover Fill",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero,
            new Color(0.941f, 0.722f, 0.376f, 0f), false).GetComponent<Image>();

        Image hoverBar = CreatePanel(
            rowObject.transform, "Hover Bar",
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(2f, 0f),
            new Color(0.941f, 0.722f, 0.376f, 0f), false).GetComponent<Image>();

        TMP_Text numberText = CreateTrackedText(
            rowObject.transform, "Number", number, font, 18f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(8f, -26f), new Vector2(56f, 30f), 6f, 1f);

        TMP_Text labelText = CreateTrackedText(
            rowObject.transform, "Label", label, font, 38f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(76f, -16f), new Vector2(600f, 52f), 6f, 1f);

        TMP_Text descText = CreateTrackedText(
            rowObject.transform, "Desc", description, font, 15f, new Color(0.941f, 0.722f, 0.376f, 0.62f),
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(76f, -62f), new Vector2(600f, 24f), 6f, 1f);

        TMP_Text arrowText = CreateTrackedText(
            rowObject.transform, "Arrow", "→", font, 26f, new Color(0.941f, 0.722f, 0.376f, 0f),
            TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-10f, 0f), new Vector2(60f, 40f), 0f, 1f);

        UiMenuRow row = rowObject.AddComponent<UiMenuRow>();
        SerializedObject rowData = new SerializedObject(row);
        rowData.FindProperty("hoverFill").objectReferenceValue = hoverFill;
        rowData.FindProperty("hoverBar").objectReferenceValue = hoverBar;
        rowData.FindProperty("number").objectReferenceValue = numberText;
        rowData.FindProperty("label").objectReferenceValue = labelText;
        rowData.FindProperty("description").objectReferenceValue = descText;
        rowData.FindProperty("arrow").objectReferenceValue = arrowText;
        rowData.ApplyModifiedPropertiesWithoutUndo();

        return button;
    }

    private static Button CreateGhostButton(
        Transform parent, string objectName, string label, string keyHint,
        TMP_FontAsset font,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPosition, Vector2 size)
    {
        GameObject buttonObject = CreatePanel(
            parent, objectName, anchorMin, anchorMax, pivot, anchoredPosition, size,
            GuiHangXingUiTheme.GhostButtonFill, true);

        Image image = buttonObject.GetComponent<Image>();
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;

        CreateBorder(buttonObject.transform, GuiHangXingUiTheme.WithAlpha(GuiHangXingUiTheme.Ice, 0.26f), 1f);

        CreateTrackedText(
            buttonObject.transform, "Label", label, font, 22f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(22f, 0f), new Vector2(size.x - 120f, 34f), 4f, 1f);

        CreateTrackedText(
            buttonObject.transform, "Key Hint", keyHint, font, 12f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-18f, 0f), new Vector2(100f, 24f), 6f, 1f);

        return button;
    }
    // ---------------- 构建顺序 ----------------

    private static void ConfigureBuildSettings()
    {
        string[] desiredOrder = { EntryScenePath, Level2ScenePath, PrototypeScenePath };

        List<EditorBuildSettingsScene> result = new List<EditorBuildSettingsScene>();
        for (int i = 0; i < desiredOrder.Length; i++)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(desiredOrder[i]) != null)
            {
                result.Add(new EditorBuildSettingsScene(desiredOrder[i], true));
            }
        }

        // 保留其他已有场景（追加在最后），避免误删工程里的其他配置。
        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            bool alreadyAdded = false;
            for (int j = 0; j < desiredOrder.Length; j++)
            {
                if (existing[i].path == desiredOrder[j]) alreadyAdded = true;
            }
            if (!alreadyAdded)
            {
                result.Add(existing[i]);
            }
        }

        EditorBuildSettings.scenes = result.ToArray();
    }

    // ---------------- 场景辅助 ----------------

    private static void RemoveComponentsInChildren<T>(GameObject root) where T : Component
    {
        T[] components = root.GetComponentsInChildren<T>(true);
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] != null) Object.DestroyImmediate(components[i]);
        }
    }

    private static void SetActiveDeep(Transform root, string name, bool active)
    {
        Transform target = FindDeep(root, name);
        if (target != null) target.gameObject.SetActive(active);
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    // ---------------- 字体 ----------------

    private static void ApplyFontToAllTexts(Transform root, TMP_FontAsset font)
    {
        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        int applied = 0;

        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null) continue;

            if (font != null)
            {
                text.font = font;

                SerializedObject data = new SerializedObject(text);
                SerializedProperty fontAsset = data.FindProperty("m_fontAsset");
                if (fontAsset != null) fontAsset.objectReferenceValue = font;

                SerializedProperty sharedMaterial = data.FindProperty("m_sharedMaterial");
                if (sharedMaterial != null && font.material != null)
                {
                    sharedMaterial.objectReferenceValue = font.material;
                }

                data.ApplyModifiedPropertiesWithoutUndo();
                applied++;
            }

            EditorUtility.SetDirty(text);
        }

        Debug.Log("GuiHangXing: 入口页 UI 字体 = " + (font != null ? font.name : "null") +
                  "，已应用文本数 = " + applied + "/" + texts.Length);
    }

    private static void PrewarmFont(TMP_FontAsset font, Transform root)
    {
        if (font == null) return;

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        System.Text.StringBuilder builder = new System.Text.StringBuilder();
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i].text != null) builder.Append(texts[i].text);
        }

        builder.Append("0123456789.-:%/· ");
        builder.Append("开始发射第二关原型任务操作说明运载火箭模拟点火升空重力转向控制级间分离目标穿过大气层把载荷送入预定轨道");
        builder.Append("键位压杆按住临时手动松开后锁定姿态连续调节油门预设分离助推器抛整流罩芯一级切换模式顺行逆行地平线重开关卡返回入口地图轨迹");
        builder.Append("选择配置倒计时按钮发射科普原型任务高度水平速度注意动压超限时把油门降到以下");

        font.TryAddCharacters(builder.ToString(), out string missing);
        if (!string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning("GuiHangXing: 入口页字体缺少字符，运行时动态补字：" + missing);
        }

        EditorUtility.SetDirty(font);
    }

    // ---------------- UI 基础控件 ----------------

    private static void CreateEventSystem()
    {
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private static GameObject CreatePanel(
        Transform parent,
        string name,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size,
        Color color,
        bool blocksRaycasts)
    {
        GameObject panelObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Image image = panelObject.GetComponent<Image>();
        image.sprite = uiSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = blocksRaycasts;

        return panelObject;
    }

    private static void CreateAccent(Transform parent, Color color, float leftFactor)
    {
        GameObject accent = new GameObject("Accent", typeof(RectTransform), typeof(Image));
        accent.transform.SetParent(parent, false);

        RectTransform rect = accent.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 0f);
        rect.sizeDelta = new Vector2(6f, 0f);

        Image image = accent.GetComponent<Image>();
        image.sprite = uiSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
    }

    private static TMP_Text CreateText(
        Transform parent,
        string objectName,
        string content,
        TMP_FontAsset font,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size,
        bool allowWrapping)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = fontSize;
        text.text = content;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableWordWrapping = allowWrapping;
        text.overflowMode = TextOverflowModes.Overflow;

        return text;
    }

    private static Button CreateButton(
        Transform parent,
        string objectName,
        string label,
        TMP_FontAsset font,
        float fontSize,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 size,
        Color baseColor)
    {
        GameObject buttonObject = CreatePanel(
            parent, objectName, anchorMin, anchorMax, pivot, anchoredPosition, size, baseColor, true);

        Button button = buttonObject.AddComponent<Button>();
        Image image = buttonObject.GetComponent<Image>();
        button.targetGraphic = image;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.84f, 1f, 1f, 1f);
        colors.pressedColor = new Color(0.68f, 0.94f, 0.94f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.35f, 0.4f, 0.4f, 0.6f);
        colors.colorMultiplier = 1f;
        button.colors = colors;

        // 悬停微交互。
        buttonObject.AddComponent<UiButtonHover>();

        CreateText(
            buttonObject.transform, "Label", label, font, fontSize, Color.white,
            TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, false);

        return button;
    }
}

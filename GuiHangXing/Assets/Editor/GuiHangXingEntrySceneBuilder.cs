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
    private static readonly Color HudDim = new Color(0.78f, 0.84f, 0.88f);
    private static readonly Color PanelDarker = new Color(0.075f, 0.085f, 0.10f, 0.94f);
    private static readonly Color PanelDark = new Color(0.09f, 0.11f, 0.13f, 0.84f);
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
            "Brand", "Eyebrow", "Title", "Title Rule", "Subtitle", "Tagline",
            "Start Button", "Prototype Button", "Instructions Button",
            "Meta Strip", "Mission Rule", "Mission Eyebrow", "Mission Altitude", "Mission Altitude Unit",
            "Mission Speed", "Mission Speed Unit", "Top Right"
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
        GuiHangXingUiTypography.PrewarmAndSave(ui.canvasObject.transform);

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

        // ===== 轻量电影画幅 =====
        CreateLetterbox(canvasObject.transform);

        // 电影构图：标题区保持深色、右侧发射场自然显露。
        Sprite leftGradient = GuiHangXingProceduralTextures.GetOrCreateScrimSprite(
            "UiCinematicEntryLeftScrim",
            new Color(0.028f, 0.035f, 0.043f, 0.98f),
            0.30f, 0.55f);
        CreateGradientImage(
            canvasObject.transform, "Left Scrim", leftGradient,
            new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, 0f);

        Sprite bottomGradient = GuiHangXingProceduralTextures.GetOrCreateGradientSprite(
            "UiCinematicEntryBottomScrim",
            new Color(0.025f, 0.029f, 0.034f, 0.92f),
            new Color(0.025f, 0.029f, 0.034f, 0f),
            true);
        CreateGradientImage(
            canvasObject.transform, "Bottom Scrim", bottomGradient,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), 380f);

        Sprite topGradient = GuiHangXingProceduralTextures.GetOrCreateGradientSprite(
            "UiCinematicEntryTopScrim",
            new Color(0.025f, 0.029f, 0.034f, 0f),
            new Color(0.025f, 0.029f, 0.034f, 0.48f),
            true);
        CreateGradientImage(
            canvasObject.transform, "Top Scrim", topGradient,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), 220f);

        // ===== 右上任务编号 =====
        CreateTrackedText(
            canvasObject.transform, "Top Right",
            "MISSION 02\n发射准备", font, 13f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-110f, -84f), new Vector2(300f, 54f), 4f, 1.3f);

        CreateTrackedText(
            canvasObject.transform, "Brand", "桂航星   |   AEROSPACE SIMULATION",
            font, 15f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(110f, -84f), new Vector2(680f, 30f), 2f, 1f);

        // ===== 品牌与主标题 =====
        CreateTrackedText(
            canvasObject.transform, "Eyebrow", "每一次仰望，都可以成为启航。",
            font, 16f, GuiHangXingUiTheme.Gold,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(110f, -212f), new Vector2(780f, 28f), 4f, 1f);

        CreateTrackedText(
            canvasObject.transform, "Title", "桂航星",
            font, 138f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(96f, -244f), new Vector2(680f, 185f), 3f, 1f);
        GuiHangXingUiTypography.Apply(
            canvasObject.transform.Find("Title").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Heading);

        CreateRule(
            canvasObject.transform, "Title Rule",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(110f, -424f), new Vector2(330f, 1f), GuiHangXingUiTheme.WithAlpha(GuiHangXingUiTheme.Gold, 0.72f));

        CreateTrackedText(
            canvasObject.transform, "Subtitle", "运载火箭发射模拟",
            font, 32f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(110f, -455f), new Vector2(700f, 48f), 2f, 1f);
        GuiHangXingUiTypography.Apply(
            canvasObject.transform.Find("Subtitle").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Heading);

        CreateTrackedText(
            canvasObject.transform, "Tagline", "从地面，飞向星海。\n亲手完成你的第一次发射入轨。",
            font, 20f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(110f, -526f), new Vector2(570f, 76f), 0f, 1.5f);

        // ===== 唯一主操作 =====
        ui.startButton = CreateLaunchAction(
            canvasObject.transform, "Start Button", "开始发射", "第二关 · 发射入轨", "ENTER",
            font, new Vector2(110f, -665f), new Vector2(610f, 126f));

        UiMenuRow startRow = ui.startButton.GetComponent<UiMenuRow>();
        if (startRow != null)
        {
            SerializedObject startRowData = new SerializedObject(startRow);
            startRowData.FindProperty("activeByDefault").boolValue = true;
            startRowData.ApplyModifiedPropertiesWithoutUndo();
        }

        ui.prototypeButton = CreateSecondaryAction(
            canvasObject.transform, "Prototype Button", "02", "原型任务", "P",
            font, new Vector2(110f, -824f), new Vector2(245f, 58f));

        ui.instructionsButton = CreateSecondaryAction(
            canvasObject.transform, "Instructions Button", "03", "操作说明", "I",
            font, new Vector2(377f, -824f), new Vector2(245f, 58f));

        // ===== 低调版本信息 =====
        CreateRule(
            canvasObject.transform, "Meta Rule",
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(110f, 88f), new Vector2(560f, 1f), GuiHangXingUiTheme.Hair(0.15f));

        CreateTrackedText(
            canvasObject.transform, "Meta Strip",
            "GUIHANGXING  ·  FLIGHT SIMULATOR  ·  V2.0", font, 12f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.BottomLeft,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(110f, 54f), new Vector2(480f, 20f), 2f, 1f);
        GuiHangXingUiTypography.Apply(
            canvasObject.transform.Find("Meta Strip").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Caption);

        // ===== 右下角轨道任务摘要 =====
        CreateRule(
            canvasObject.transform, "Mission Rule",
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-110f, 176f), new Vector2(520f, 1f), GuiHangXingUiTheme.Hair(0.35f));

        CreateTrackedText(
            canvasObject.transform, "Mission Eyebrow", "ORBITAL FLIGHT  ·  任务 02",
            font, 13f, GuiHangXingUiTheme.Gold, TextAlignmentOptions.TopLeft,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-630f, 148f), new Vector2(520f, 24f), 3f, 1f);
        GuiHangXingUiTypography.Apply(
            canvasObject.transform.Find("Mission Eyebrow").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Caption);

        CreateTrackedText(
            canvasObject.transform, "Mission Altitude", "70",
            font, 54f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-630f, 76f), new Vector2(140f, 70f), 0f, 1f);
        GuiHangXingUiTypography.Apply(
            canvasObject.transform.Find("Mission Altitude").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Numeric);

        CreateTrackedText(
            canvasObject.transform, "Mission Altitude Unit", "KM   目标高度",
            font, 13f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-630f, 55f), new Vector2(180f, 22f), 1f, 1f);
        GuiHangXingUiTypography.Apply(
            canvasObject.transform.Find("Mission Altitude Unit").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Caption);

        CreateTrackedText(
            canvasObject.transform, "Mission Speed", "2000",
            font, 54f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-412f, 76f), new Vector2(190f, 70f), 0f, 1f);
        GuiHangXingUiTypography.Apply(
            canvasObject.transform.Find("Mission Speed").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Numeric);

        CreateTrackedText(
            canvasObject.transform, "Mission Speed Unit", "M/S   水平速度",
            font, 13f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-412f, 55f), new Vector2(190f, 22f), 1f, 1f);
        GuiHangXingUiTypography.Apply(
            canvasObject.transform.Find("Mission Speed Unit").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Caption);

        // ===== 操作说明弹层 =====
        GameObject instructionsPanel = CreatePanel(
            canvasObject.transform, "Instructions Panel",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1100f, 720f), GuiHangXingUiTheme.PanelDeep, true);
        CreateBorder(instructionsPanel.transform, GuiHangXingUiTheme.Hair(0.2f), 1f);
        ui.instructionsPanel = instructionsPanel;

        CreateTrackedText(
            instructionsPanel.transform, "Instructions Title", "操作说明",
            font, 42f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(56f, -46f), new Vector2(600f, 68f), 1f, 1f);
        GuiHangXingUiTypography.Apply(
            instructionsPanel.transform.Find("Instructions Title").GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Heading);

        CreateTrackedText(
            instructionsPanel.transform, "Instructions Eyebrow", "键位说明 · 桂航星",
            font, 14f, GuiHangXingUiTheme.Gold, TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-56f, -60f), new Vector2(400f, 26f), 2f, 1f);

        TMP_Text instructionsBody = CreateText(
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
        instructionsBody.lineSpacing = 12f;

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

    private static Button CreateLaunchAction(
        Transform parent, string objectName, string label, string description, string keyHint,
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
            GuiHangXingUiTheme.WithAlpha(GuiHangXingUiTheme.Gold, 0f), false).GetComponent<Image>();

        Image hoverBar = CreatePanel(
            rowObject.transform, "Hover Bar",
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(3f, 78f),
            GuiHangXingUiTheme.WithAlpha(GuiHangXingUiTheme.Gold, 0f), false).GetComponent<Image>();

        CreateRule(rowObject.transform, "Top Rule",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 1f), GuiHangXingUiTheme.WithAlpha(GuiHangXingUiTheme.Gold, 0.6f));
        CreateRule(rowObject.transform, "Bottom Rule",
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, 1f), GuiHangXingUiTheme.Hair(0.2f));

        TMP_Text labelText = CreateTrackedText(
            rowObject.transform, "Label", label, font, 38f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -24f), new Vector2(400f, 58f), 0f, 1f);
        GuiHangXingUiTypography.Apply(labelText, GuiHangXingUiTextRole.Heading);

        TMP_Text descText = CreateTrackedText(
            rowObject.transform, "Desc", description, font, 17f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(33f, -83f), new Vector2(430f, 30f), 1f, 1f);

        TMP_Text keyText = CreateTrackedText(
            rowObject.transform, "Key Hint", keyHint, font, 12f, GuiHangXingUiTheme.Gold,
            TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-93f, 0f), new Vector2(90f, 24f), 0f, 1f);
        GuiHangXingUiTypography.Apply(keyText, GuiHangXingUiTextRole.Keycap);

        TMP_Text arrowText = CreateTrackedText(
            rowObject.transform, "Arrow", "→", font, 38f, GuiHangXingUiTheme.Gold,
            TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-20f, 0f), new Vector2(60f, 52f), 0f, 1f);
        GuiHangXingUiTypography.Apply(arrowText, GuiHangXingUiTextRole.Numeric);

        UiMenuRow row = rowObject.AddComponent<UiMenuRow>();
        SerializedObject rowData = new SerializedObject(row);
        rowData.FindProperty("hoverFill").objectReferenceValue = hoverFill;
        rowData.FindProperty("hoverBar").objectReferenceValue = hoverBar;
        rowData.FindProperty("label").objectReferenceValue = labelText;
        rowData.FindProperty("description").objectReferenceValue = descText;
        rowData.FindProperty("arrow").objectReferenceValue = arrowText;
        rowData.ApplyModifiedPropertiesWithoutUndo();

        return button;
    }

    private static Button CreateSecondaryAction(
        Transform parent, string objectName, string number, string label, string keyHint,
        TMP_FontAsset font, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject rowObject = CreatePanel(
            parent, objectName, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            anchoredPosition, size, Color.clear, true);
        Button button = rowObject.AddComponent<Button>();
        button.targetGraphic = rowObject.GetComponent<Image>();
        button.transition = Selectable.Transition.None;

        TMP_Text numberText = CreateTrackedText(
            rowObject.transform, "Number", number, font, 13f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.Left, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, 0f, 1f);
        numberText.rectTransform.offsetMin = new Vector2(0f, 0f);
        numberText.rectTransform.offsetMax = new Vector2(-(size.x - 30f), 0f);
        GuiHangXingUiTypography.Apply(numberText, GuiHangXingUiTextRole.Numeric);

        TMP_Text labelText = CreateTrackedText(
            rowObject.transform, "Label", label, font, 23f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.Left, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, 0f, 1f);
        labelText.rectTransform.offsetMin = new Vector2(35f, 0f);
        labelText.rectTransform.offsetMax = new Vector2(-37f, 0f);

        TMP_Text keyText = CreateTrackedText(
            rowObject.transform, "Key Hint", keyHint, font, 12f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.Right, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, 0f, 1f);
        keyText.rectTransform.offsetMin = new Vector2(size.x - 30f, 0f);
        GuiHangXingUiTypography.Apply(keyText, GuiHangXingUiTextRole.Keycap);

        Image hoverBar = CreatePanel(
            rowObject.transform, "Hover Bar", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, 1f), Color.clear, false).GetComponent<Image>();
        UiMenuRow row = rowObject.AddComponent<UiMenuRow>();
        SerializedObject data = new SerializedObject(row);
        data.FindProperty("hoverBar").objectReferenceValue = hoverBar;
        data.FindProperty("number").objectReferenceValue = numberText;
        data.FindProperty("label").objectReferenceValue = labelText;
        data.FindProperty("labelBaseColor").colorValue = GuiHangXingUiTheme.InkDim;
        data.FindProperty("labelHoverColor").colorValue = GuiHangXingUiTheme.Ink;
        data.ApplyModifiedPropertiesWithoutUndo();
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

        CreateBorder(buttonObject.transform, GuiHangXingUiTheme.WithAlpha(GuiHangXingUiTheme.Gold, 0.36f), 1f);

        TMP_Text buttonLabel = CreateTrackedText(
            buttonObject.transform, "Label", label, font, 22f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(22f, 0f), new Vector2(size.x - 120f, 34f), 0f, 1f);
        GuiHangXingUiTypography.Apply(buttonLabel, GuiHangXingUiTextRole.Heading);

        TMP_Text buttonKey = CreateTrackedText(
            buttonObject.transform, "Key Hint", keyHint, font, 12f, GuiHangXingUiTheme.InkFaint,
            TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-18f, 0f), new Vector2(100f, 24f), 0f, 1f);
        GuiHangXingUiTypography.Apply(buttonKey, GuiHangXingUiTextRole.Keycap);

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.94f, 0.82f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.72f, 0.65f, 0.5f, 1f);
        button.colors = colors;
        button.transition = Selectable.Transition.ColorTint;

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

            if (font != null && text.font == null)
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
        GuiHangXingUiTypography.Apply(text, GuiHangXingUiTextRole.Body);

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

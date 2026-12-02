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
/// 生成《桂航星》第二关“发射入轨”场景。
///
/// 场景内容：
///   - 发射场、天空、太阳、完整火箭模型（复用第一版原型的美术资源）；
///   - 第二关飞行系统：KspPhysics + SASController + StagingManager + AerodynamicsSystem，
///     LaunchRocketController / StagingSystem 作为关卡适配层，
///     TelemetryHUD 负责左侧遥测，Level2HUD 负责简报/倒计时/目标/结算；
///   - 可交互 UI：压杆、油门、分离、SAS、重试、返回原型。
///
/// 命令行入口：
///   Unity.exe -batchmode -quit -nographics -projectPath <工程目录>
///     -executeMethod GuiHangXingLevel2SceneBuilder.RebuildLevel2FromCommandLine
/// </summary>
public static class GuiHangXingLevel2SceneBuilder
{
    public const string ScenePath = "Assets/Scenes/GuiHangXingLevel2.unity";
    private const string ScenesFolder = "Assets/Scenes";
    private const string MaterialsFolder = "Assets/Materials";
    private const string PrototypeScenePath = "Assets/Scenes/GuiHangXingPrototype.unity";

    private const float RocketStartHeight = 1.35f;
    private const float CountdownSeconds = 10f;
    private const float WorldUnitsPerMeter = 0.001f;

    private static Sprite uiSprite;

    private static readonly Color HudCyan = GuiHangXingUiTheme.InkDim;
    private static readonly Color HudGold = GuiHangXingUiTheme.Gold;
    private static readonly Color HudRed = GuiHangXingUiTheme.Red;
    private static readonly Color HudWhite = GuiHangXingUiTheme.Ink;
    private static readonly Color PanelDark = GuiHangXingUiTheme.Panel;
    private static readonly Color PanelDarker = GuiHangXingUiTheme.PanelDeep;
    private static readonly Color ButtonTeal = new Color(0.04f, 0.33f, 0.36f, 0.96f);
    private static readonly Color ButtonGold = new Color(0.55f, 0.34f, 0.08f, 0.96f);

    private sealed class UiRefs
    {
        public GameObject canvasObject;
        public TelemetryHUD telemetry;
        public Level2HUD hud;
        public Level2InputController input;

        public TMP_Text altitudeText;
        public TMP_Text speedText;
        public TMP_Text twrText;
        public TMP_Text deltaVText;
        public TMP_Text batteryText;
        public Image deltaVFill;
        public Image batteryFill;
        public TMP_Text[] stageStackLabels;

        public GameObject briefingPanel;
        public TMP_Text briefingTitleText;
        public TMP_Text briefingDvText;
        public TMP_Text briefingTwrText;
        public GameObject countdownRoot;
        public TMP_Text countdownText;

        public GameObject flightPanel;
        public TMP_Text objectiveText;
        public TMP_Text pressureText;
        public TMP_Text throttleText;
        public TMP_Text stageText;
        public TMP_Text sasText;
        public TMP_Text hintText;
        public TMP_Text warningText;
        public TMP_Text flightTimeText;
        public TMP_Text pitchText;
        public Image altitudeFill;
        public Image horizontalFill;

        public GameObject resultPanel;
        public TMP_Text resultTitle;
        public TMP_Text resultTitleCn;
        public TMP_Text resultReason;
        public TMP_Text resultStats;
        public TMP_Text resultTimeValue;
        public TMP_Text resultAltitudeValue;
        public TMP_Text resultSpeedValue;
        public TMP_Text resultPressureValue;
        public TMP_Text resultSeal;
        public GameObject resultWarningTag;
        public Button retryButton;
        public Button backButton;
        public Level2TelemetryChart chart;
        public CanvasGroup chartGroup;

        public Button separationButton;
        public Button sasButton;
        public TMP_Text sasButtonLabel;

        public Level2TechHUD techHud;
        public TMP_Text[] altitudeTapeLabels;
        public TMP_Text[] speedTapeLabels;
        public RectTransform pitchPointer;
        public TMP_Text pitchValueText;
        public TMP_Text[] eventLines;
        public GameObject telemetryPanel;
        public GameObject controlBar;
        public GameObject altitudeTapePanel;
        public GameObject speedTapePanel;
        public GameObject pitchLadderPanel;
        public GameObject eventLogPanel;
        public TMP_Text briefingBodyText;

        // U2 新版飞行 HUD
        public Level2DashboardHUD dashboard;
        public TMP_Text spineAltValue;
        public RectTransform spineAltRect;
        public UiNumberRoller spineAltitudeRoller;
        public TMP_Text spineSpeed;
        public TMP_Text spineTime;
        public TMP_Text spineThrottle;
        public TMP_Text spineStage;
        public TMP_Text spineDeltaV;
        public TMP_Text spineBattery;
        public TMP_Text stateMaxQ;
        public TMP_Text stateThrottle;
        public TMP_Text stateStage;
        public TMP_Text stateSas;
        public GameObject missionWarningGroup;
        public TMP_Text missionWarning;
        public Graphic warningBar;
        public TMP_Text topClock;
    }

    [MenuItem("Tools/GuiHangXing/Rebuild Level 2 Scene", false, 20)]
    public static void RebuildLevel2Menu()
    {
        RebuildLevel2Scene(true);
    }

    public static void RebuildLevel2FromCommandLine()
    {
        bool ok = RebuildLevel2Scene(false);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    private static bool RebuildLevel2Scene(bool fromMenu)
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            if (fromMenu) EditorApplication.delayCall += RebuildLevel2Menu;
            return false;
        }

        if (fromMenu && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

        TMP_FontAsset chineseFont = GuiHangXingSceneBuilder.LoadOrCreateChineseFont();
        if (chineseFont == null)
        {
            Debug.LogError("GuiHangXing: 中文字体资产不可用，第二关场景生成中止。");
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

        // ---------------- 火箭 ----------------

        GuiHangXingRocketBuilder.Result rocketResult =
            GuiHangXingRocketBuilder.Build(new Vector3(0f, RocketStartHeight, 0f));

        GameObject rocketRoot = rocketResult.root;

        // 旧版原型玩法组件不再参与第二关：移除它们，保留全部几何体与粒子对象。
        RemoveComponentsInChildren<RocketController>(rocketRoot);
        RemoveComponentsInChildren<RocketVisualController>(rocketRoot);
        RemoveComponentsInChildren<DetachedStage>(rocketRoot);
        RemoveComponentsInChildren<RocketBoosterVisuals>(rocketRoot);

        // 第二关采用两助推构型：隐藏外侧一对助推器。
        SetActiveDeep(rocketRoot.transform, "Booster Outer Left", false);
        SetActiveDeep(rocketRoot.transform, "Booster Outer Right", false);

        Transform firstStage = FindDeep(rocketRoot.transform, "First Stage");
        Transform boosterLeft = FindDeep(rocketRoot.transform, "Booster Left");
        Transform boosterRight = FindDeep(rocketRoot.transform, "Booster Right");
        Transform payloadFairing = FindDeep(rocketRoot.transform, "Payload Fairing");
        Transform fairingTip = FindDeep(rocketRoot.transform, "Fairing Tip");

        // ---------------- 第二关核心组件 ----------------

        KspPhysics physics = rocketRoot.AddComponent<KspPhysics>();
        AerodynamicsSystem aerodynamics = rocketRoot.AddComponent<AerodynamicsSystem>();
        SASController sas = rocketRoot.AddComponent<SASController>();
        StagingManager stagingManager = rocketRoot.AddComponent<StagingManager>();
        LaunchRocketController rocketController = rocketRoot.AddComponent<LaunchRocketController>();
        StagingSystem stagingSystem = rocketRoot.AddComponent<StagingSystem>();
        Level2RocketVisuals rocketVisuals = rocketRoot.AddComponent<Level2RocketVisuals>();

        ConfigurePhysics(physics);
        ConfigureSas(sas, physics);
        ConfigureStagingManager(stagingManager, physics, firstStage, boosterLeft, boosterRight, rocketResult.separationSmoke);
        ConfigureRocketController(rocketController, physics, aerodynamics, sas);
        ConfigureStagingSystem(stagingSystem, rocketController, physics, stagingManager, payloadFairing, fairingTip, rocketResult.separationSmoke);
        ConfigureRocketVisuals(rocketVisuals, physics, rocketResult);

        // 尾焰增强（光晕/闪烁/发动机点光）。
        EngineFlameFX flameFx = rocketRoot.AddComponent<EngineFlameFX>();
        ConfigureEngineFlameFX(flameFx, physics, rocketResult.flameRoot, rocketResult.engineGlow);

        // ---------------- 关卡管理 / 输入 / 环境 ----------------

        GameObject managerObject = new GameObject("Level Manager");
        LaunchLevelManager levelManager = managerObject.AddComponent<LaunchLevelManager>();
        Level2InputController inputController = managerObject.AddComponent<Level2InputController>();
        Level2EnvironmentController environmentController = managerObject.AddComponent<Level2EnvironmentController>();

        SerializedObject levelData = new SerializedObject(levelManager);
        levelData.FindProperty("rocket").objectReferenceValue = rocketController;
        levelData.FindProperty("staging").objectReferenceValue = stagingSystem;
        levelData.FindProperty("countdownSeconds").floatValue = CountdownSeconds;
        levelData.FindProperty("telemetryInterval").floatValue = 0.1f;
        levelData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject inputData = new SerializedObject(inputController);
        inputData.FindProperty("level").objectReferenceValue = levelManager;
        inputData.FindProperty("rocket").objectReferenceValue = rocketController;
        inputData.FindProperty("sas").objectReferenceValue = sas;
        inputData.FindProperty("physics").objectReferenceValue = physics;
        inputData.FindProperty("throttleRate").floatValue = 0.6f;
        inputData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject environmentData = new SerializedObject(environmentController);
        environmentData.FindProperty("physics").objectReferenceValue = physics;
        environmentData.FindProperty("launchSiteRoot").objectReferenceValue = launchSiteRoot;
        environmentData.FindProperty("starfield").objectReferenceValue = starfield;
        environmentData.FindProperty("starParticles").objectReferenceValue = starParticles;
        environmentData.FindProperty("showStarsAltitude").floatValue = 12000f;
        environmentData.FindProperty("hideSiteAltitude").floatValue = 30000f;
        environmentData.FindProperty("spaceAltitude").floatValue = 24000f;
        environmentData.FindProperty("cloudFadeRange").floatValue = 2200f;
        environmentData.FindProperty("cloudVisibleBelow").floatValue = 6500f;
        environmentData.FindProperty("cloudVisibleAbove").floatValue = 14000f;
        environmentData.FindProperty("cloudOverlayStrength").floatValue = 0.32f;
        environmentData.ApplyModifiedPropertiesWithoutUndo();

        // P3：8 km 云层（低空时不显示，接近 8 km 时激活）。
        Material sootMaterial;
        Material plaqueMaterial;
        Material cloudMaterial;
        GuiHangXingProceduralTextures.EnsureWeatheringAssets(
            out sootMaterial, out plaqueMaterial, out cloudMaterial);
        GameObject cloudLayer = BuildCloudLayer(cloudMaterial);
        SerializedObject cloudData = new SerializedObject(environmentController);
        cloudData.FindProperty("cloudLayer").objectReferenceValue = cloudLayer;
        cloudData.ApplyModifiedPropertiesWithoutUndo();

        // 程序化音效：倒计时 / 点火 / 引擎 / 分离 / 成功失败 + 镜头反馈。
        Level2AudioBridge audioBridge = managerObject.AddComponent<Level2AudioBridge>();
        SerializedObject audioData = new SerializedObject(audioBridge);
        audioData.FindProperty("level").objectReferenceValue = levelManager;
        audioData.FindProperty("rocket").objectReferenceValue = rocketController;
        audioData.FindProperty("physics").objectReferenceValue = physics;
        audioData.FindProperty("staging").objectReferenceValue = stagingSystem;
        audioData.ApplyModifiedPropertiesWithoutUndo();

        // ---------------- 相机 ----------------

        Camera camera = GuiHangXingSceneBuilder.CreateCamera(rocketRoot.transform);
        camera.fieldOfView = 55f;
        camera.farClipPlane = 20000f;

        Transform cameraRig = GuiHangXingSceneBuilder.GetCameraRig(camera);
        PrototypeCameraFollow follow = cameraRig != null ? cameraRig.GetComponent<PrototypeCameraFollow>() : null;
        if (follow != null)
        {
            SerializedObject followData = new SerializedObject(follow);
            followData.FindProperty("target").objectReferenceValue = rocketRoot.transform;
            followData.FindProperty("offset").vector3Value = new Vector3(-4.5f, 5.0f, -24f);
            followData.FindProperty("followSmoothing").floatValue = 10f;
            followData.ApplyModifiedPropertiesWithoutUndo();
        }

        // 高级感：自研后处理 + 镜头反馈（抖动/FOV 冲击）。
        Shader postShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/GuiHangXingPost.shader");
        CinematicPostFX postFx = camera.gameObject.AddComponent<CinematicPostFX>();
        SerializedObject postData = new SerializedObject(postFx);
        if (postShader != null) postData.FindProperty("postShader").objectReferenceValue = postShader;
        postData.FindProperty("quality").enumValueIndex = 1;
        postData.FindProperty("bloomThreshold").floatValue = 0.84f;
        postData.FindProperty("bloomStrength").floatValue = 0.55f;
        postData.FindProperty("bloomKnee").floatValue = 0.22f;
        postData.FindProperty("exposure").floatValue = 1.03f;
        postData.FindProperty("contrast").floatValue = 1.12f;
        postData.FindProperty("saturation").floatValue = 1.08f;
        postData.FindProperty("vignette").floatValue = 0.30f;
        postData.FindProperty("grain").floatValue = 0.006f;
        postData.ApplyModifiedPropertiesWithoutUndo();
        camera.gameObject.AddComponent<CameraFeedback>();

        // ---------------- UI ----------------

        // 新建场景并构建完世界后，批处理模式下最早加载的字体引用可能已经失效，
        // 因此创建 UI 前从磁盘重新加载一次（与原型 UI 构建器的做法一致）。
        chineseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingFontBuilder.FontAssetPath);
        if (chineseFont == null)
        {
            chineseFont = GuiHangXingSceneBuilder.LoadOrCreateChineseFont();
        }
        if (chineseFont == null)
        {
            Debug.LogError("GuiHangXing: 第二关 UI 字体加载失败，场景生成中止。");
            return false;
        }
        Debug.Log("GuiHangXing: 第二关 UI 字体 = " + chineseFont.name);

        UiRefs ui = BuildUi(chineseFont, inputController);
        WireHud(ui, levelManager, rocketController, stagingSystem, stagingManager, sas, physics, rocketVisuals);

        // ===== P2：科技 HUD（刻度带/俯仰梯/事件流）=====
        SerializedObject techData = new SerializedObject(ui.techHud);
        techData.FindProperty("level").objectReferenceValue = levelManager;
        techData.FindProperty("physics").objectReferenceValue = physics;
        techData.FindProperty("rocket").objectReferenceValue = rocketController;
        techData.FindProperty("staging").objectReferenceValue = stagingSystem;
        SetObjectArray(techData.FindProperty("altitudeLabels"), ui.altitudeTapeLabels);
        SetObjectArray(techData.FindProperty("speedLabels"), ui.speedTapeLabels);
        techData.FindProperty("pitchPointer").objectReferenceValue = ui.pitchPointer;
        techData.FindProperty("pitchValueText").objectReferenceValue = ui.pitchValueText;
        SetObjectArray(techData.FindProperty("eventLines"), ui.eventLines);
        SetObjectArray(techData.FindProperty("resultHiddenRoots"),
            new Object[] { ui.altitudeTapePanel, ui.speedTapePanel, ui.pitchLadderPanel, ui.eventLogPanel });
        techData.ApplyModifiedPropertiesWithoutUndo();

        // ===== P2：结算遥测曲线 =====
        SerializedObject hudData = new SerializedObject(ui.hud);
        hudData.FindProperty("chart").objectReferenceValue = ui.chart;
        hudData.FindProperty("chartGroup").objectReferenceValue = ui.chartGroup;
        hudData.FindProperty("telemetryPanel").objectReferenceValue = null;
        hudData.FindProperty("controlBar").objectReferenceValue = ui.controlBar;
        hudData.ApplyModifiedPropertiesWithoutUndo();

        // ===== P2：电影化运镜 =====
        Level2CameraDirector director = managerObject.AddComponent<Level2CameraDirector>();
        Transform rigTransform = GuiHangXingSceneBuilder.GetCameraRig(camera);
        SerializedObject directorData = new SerializedObject(director);
        directorData.FindProperty("level").objectReferenceValue = levelManager;
        directorData.FindProperty("rocket").objectReferenceValue = rocketRoot.transform;
        directorData.FindProperty("cameraRig").objectReferenceValue = rigTransform;
        directorData.FindProperty("follow").objectReferenceValue = follow;
        directorData.FindProperty("feedback").objectReferenceValue = camera.GetComponent<CameraFeedback>();
        directorData.ApplyModifiedPropertiesWithoutUndo();

        // P3：把后处理接到音效桥，用于尾焰热浪。
        SerializedObject bridgeData = new SerializedObject(audioBridge);
        bridgeData.FindProperty("postFx").objectReferenceValue = camera.GetComponent<CinematicPostFX>();
        bridgeData.ApplyModifiedPropertiesWithoutUndo();

        // UI 微动效：面板入场、警告呼吸、按钮悬停（按钮悬停由 CreateButton 统一加）。
        AddPanelEntrance(ui.briefingPanel, 0.05f);
        AddPanelEntrance(ui.flightPanel, 0.02f);
        AddPanelEntrance(ui.resultPanel, 0.05f);
        AddPanelEntrance(ui.countdownRoot, 0f);
        if (ui.warningText != null) ui.warningText.gameObject.AddComponent<UiPulse>();

        // P3：云层白闪 overlay（放在 HUD 最底层，穿过 8 km 云层时淡入淡出）。
        CanvasGroup cloudOverlay = BuildCloudOverlay(ui.canvasObject);
        SerializedObject cloudOverlayData = new SerializedObject(environmentController);
        cloudOverlayData.FindProperty("cloudOverlay").objectReferenceValue = cloudOverlay;
        cloudOverlayData.ApplyModifiedPropertiesWithoutUndo();

        // 让脚本在场景里显示为可读的引用（编辑器里方便排查）。
        levelManager.gameObject.name = "Level Manager";

        if (sun != null && RenderSettings.sun != sun) RenderSettings.sun = sun;

        // 应用字体前再取一次磁盘引用，确保写进场景的字体引用有效。
        TMP_FontAsset finalFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingFontBuilder.FontAssetPath);
        if (finalFont == null) finalFont = chineseFont;

        ApplyFontToAllTexts(ui.canvasObject.transform, finalFont);
        GuiHangXingExternalFontBuilder.ApplySpecialFonts(ui.canvasObject.transform);
        AddLegibilityShadows(ui.canvasObject.transform);
        PrewarmFont(finalFont, ui.canvasObject.transform);

        // 常驻“返回菜单”按钮：运行时由 MenuBackButton 生成独立 Overlay Canvas，
        // 简报/飞行显示，结算由 Level2HUD 隐藏以避免重复返回入口。
        MenuBackButton menuBack = ui.canvasObject.AddComponent<MenuBackButton>();
        SerializedObject menuBackData = new SerializedObject(menuBack);
        menuBackData.FindProperty("font").objectReferenceValue = finalFont;
        menuBackData.FindProperty("label").stringValue = "← 返回菜单";
        menuBackData.FindProperty("anchor").vector2Value = new Vector2(1f, 0f);
        menuBackData.FindProperty("pivot").vector2Value = new Vector2(1f, 0f);
        menuBackData.FindProperty("anchoredPosition").vector2Value = new Vector2(-140f, 150f);
        menuBackData.FindProperty("size").vector2Value = new Vector2(250f, 58f);
        menuBackData.FindProperty("entrySceneName").stringValue = "GuiHangXingEntry";
        menuBackData.FindProperty("backgroundColor").colorValue = new Color(0.051f, 0.071f, 0.086f, 0.86f);
        menuBackData.FindProperty("textColor").colorValue = GuiHangXingUiTheme.InkDim;
        menuBackData.ApplyModifiedPropertiesWithoutUndo();

        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (!saved)
        {
            Debug.LogError("GuiHangXing: 第二关场景保存失败：" + ScenePath);
            return false;
        }

        AddSceneToBuildSettingsFirst(ScenePath);
        AssetDatabase.SaveAssets();

        Selection.activeGameObject = rocketRoot;
        Debug.Log(
            "GuiHangXing: 第二关场景已生成 -> " + ScenePath + "\n" +
            "KspPhysics + SASController + StagingManager + AerodynamicsSystem + " +
            "LaunchRocketController + StagingSystem + TelemetryHUD + LaunchLevelManager 已接入。");

        if (fromMenu)
        {
            EditorUtility.DisplayDialog(
                "GuiHangXing",
                "第二关场景已生成并打开：\n" + ScenePath + "\n\n点击 Play 运行，或执行 Build WebGL。",
                "开始");
        }

        return true;
    }

    // ---------------- 组件配置 ----------------

    private static void ConfigurePhysics(KspPhysics physics)
    {
        SerializedObject data = new SerializedObject(physics);

        SerializedProperty stages = data.FindProperty("stages");
        stages.arraySize = 3;
        ConfigureStage(stages.GetArrayElementAtIndex(0), "助推器", 4000f, 24000f, 7000000f, 280f);
        ConfigureStage(stages.GetArrayElementAtIndex(1), "芯一级", 5000f, 30000f, 3000000f, 320f);
        ConfigureStage(stages.GetArrayElementAtIndex(2), "上面级", 3000f, 12000f, 900000f, 350f);

        data.FindProperty("gravity").floatValue = 9.81f;
        data.FindProperty("seaLevelDensity").floatValue = 1.225f;
        data.FindProperty("scaleHeight").floatValue = 8500f;
        data.FindProperty("atmosphereHeight").floatValue = 70000f;
        data.FindProperty("dragCoefficient").floatValue = 0.5f;
        data.FindProperty("maxPitchAngle").floatValue = 85f;
        data.FindProperty("worldUnitsPerMeter").floatValue = WorldUnitsPerMeter;
        data.FindProperty("positionSmoothing").floatValue = 14f;
        data.FindProperty("rotationSmoothing").floatValue = 10f;

        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureStage(
        SerializedProperty stage, string displayName, float dryMass, float fuelMass, float thrust, float isp)
    {
        stage.FindPropertyRelative("displayName").stringValue = displayName;
        stage.FindPropertyRelative("dryMass").floatValue = dryMass;
        stage.FindPropertyRelative("fuelMass").floatValue = fuelMass;
        stage.FindPropertyRelative("thrust").floatValue = thrust;
        stage.FindPropertyRelative("specificImpulse").floatValue = isp;
        stage.FindPropertyRelative("fuelBurnRate").floatValue = 0f;
        stage.FindPropertyRelative("minThrottle").floatValue = 0f;
    }

    private static void ConfigureSas(SASController sas, KspPhysics physics)
    {
        SerializedObject data = new SerializedObject(sas);
        data.FindProperty("physics").objectReferenceValue = physics;
        data.FindProperty("kp").floatValue = 1.2f;
        data.FindProperty("kd").floatValue = 0.9f;
        data.FindProperty("maxAngularAccelerationDeg").floatValue = 8f;
        data.FindProperty("manualAngularAccelerationDeg").floatValue = 2.5f;
        data.FindProperty("initialMode").intValue = (int)SASMode.HoldAttitude;
        data.FindProperty("readLegacyInput").boolValue = false;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureStagingManager(
        StagingManager stagingManager,
        KspPhysics physics,
        Transform firstStage,
        Transform boosterLeft,
        Transform boosterRight,
        ParticleSystem separationSmoke)
    {
        SerializedObject data = new SerializedObject(stagingManager);
        data.FindProperty("physics").objectReferenceValue = physics;
        data.FindProperty("readLegacyInput").boolValue = false;
        data.FindProperty("detachedLifetime").floatValue = 10f;

        SerializedProperty actions = data.FindProperty("actions");
        actions.arraySize = 3;

        SerializedProperty boosterAction = actions.GetArrayElementAtIndex(0);
        boosterAction.FindPropertyRelative("displayName").stringValue = "助推器";
        SerializedProperty boosterGroups = boosterAction.FindPropertyRelative("separationGroups");
        boosterGroups.arraySize = 2;
        boosterGroups.GetArrayElementAtIndex(0).objectReferenceValue = boosterLeft;
        boosterGroups.GetArrayElementAtIndex(1).objectReferenceValue = boosterRight;
        boosterAction.FindPropertyRelative("ejectionLocalDirection").vector3Value = new Vector3(0f, -1f, 0f);
        boosterAction.FindPropertyRelative("ejectionSpeed").floatValue = 8f;
        boosterAction.FindPropertyRelative("ejectionSpinDegPerSecond").floatValue = 25f;
        boosterAction.FindPropertyRelative("separationFx").objectReferenceValue = separationSmoke;
        boosterAction.FindPropertyRelative("engineVisuals").arraySize = 0;

        SerializedProperty coreAction = actions.GetArrayElementAtIndex(1);
        coreAction.FindPropertyRelative("displayName").stringValue = "芯一级";
        SerializedProperty coreGroups = coreAction.FindPropertyRelative("separationGroups");
        if (firstStage != null)
        {
            coreGroups.arraySize = 1;
            coreGroups.GetArrayElementAtIndex(0).objectReferenceValue = firstStage;
        }
        else
        {
            coreGroups.arraySize = 0;
        }
        coreAction.FindPropertyRelative("ejectionLocalDirection").vector3Value = new Vector3(0f, -1f, 0f);
        coreAction.FindPropertyRelative("ejectionSpeed").floatValue = 6f;
        coreAction.FindPropertyRelative("ejectionSpinDegPerSecond").floatValue = 12f;
        coreAction.FindPropertyRelative("separationFx").objectReferenceValue = separationSmoke;
        coreAction.FindPropertyRelative("engineVisuals").arraySize = 0;

        SerializedProperty payloadAction = actions.GetArrayElementAtIndex(2);
        payloadAction.FindPropertyRelative("displayName").stringValue = "上面级";
        payloadAction.FindPropertyRelative("separationGroups").arraySize = 0;
        payloadAction.FindPropertyRelative("ejectionLocalDirection").vector3Value = new Vector3(0f, -1f, 0f);
        payloadAction.FindPropertyRelative("ejectionSpeed").floatValue = 0f;
        payloadAction.FindPropertyRelative("ejectionSpinDegPerSecond").floatValue = 0f;
        payloadAction.FindPropertyRelative("separationFx").objectReferenceValue = null;
        payloadAction.FindPropertyRelative("engineVisuals").arraySize = 0;

        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureRocketController(
        LaunchRocketController controller,
        KspPhysics physics,
        AerodynamicsSystem aerodynamics,
        SASController sas)
    {
        SerializedObject data = new SerializedObject(controller);
        data.FindProperty("physics").objectReferenceValue = physics;
        data.FindProperty("aerodynamics").objectReferenceValue = aerodynamics;
        data.FindProperty("sas").objectReferenceValue = sas;
        data.FindProperty("maxQGraceSeconds").floatValue = 1.5f;
        data.FindProperty("maxQThrottleLimit").floatValue = 0.7f;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureStagingSystem(
        StagingSystem stagingSystem,
        LaunchRocketController controller,
        KspPhysics physics,
        StagingManager stagingManager,
        Transform payloadFairing,
        Transform fairingTip,
        ParticleSystem separationSmoke)
    {
        SerializedObject data = new SerializedObject(stagingSystem);
        data.FindProperty("rocket").objectReferenceValue = controller;
        data.FindProperty("physics").objectReferenceValue = physics;
        data.FindProperty("stagingManager").objectReferenceValue = stagingManager;
        data.FindProperty("fairingRoot").objectReferenceValue =
            payloadFairing != null ? payloadFairing.gameObject : null;
        data.FindProperty("fairingTip").objectReferenceValue =
            fairingTip != null ? fairingTip.gameObject : null;
        data.FindProperty("fairingSmoke").objectReferenceValue = separationSmoke;
        data.FindProperty("readLegacyInput").boolValue = true;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureRocketVisuals(
        Level2RocketVisuals visuals, KspPhysics physics, GuiHangXingRocketBuilder.Result rocketResult)
    {
        SerializedObject data = new SerializedObject(visuals);
        data.FindProperty("physics").objectReferenceValue = physics;
        data.FindProperty("flameRoot").objectReferenceValue = rocketResult.flameRoot;
        data.FindProperty("engineGlow").objectReferenceValue = rocketResult.engineGlow;
        data.FindProperty("exhaustParticles").objectReferenceValue = rocketResult.exhaustParticles;
        data.FindProperty("launchDust").objectReferenceValue = rocketResult.launchDust;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigureEngineFlameFX(
        EngineFlameFX flameFx, KspPhysics physics, Transform flameRoot, Light engineGlow)
    {
        SerializedObject data = new SerializedObject(flameFx);
        data.FindProperty("physics").objectReferenceValue = physics;
        data.FindProperty("flameRoot").objectReferenceValue = flameRoot;
        data.FindProperty("engineGlow").objectReferenceValue = engineGlow;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AddPanelEntrance(GameObject panel, float delay)
    {
        if (panel == null) return;
        UiEntrance entrance = panel.AddComponent<UiEntrance>();
        SerializedObject data = new SerializedObject(entrance);
        data.FindProperty("delay").floatValue = delay;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetObjectArray(SerializedProperty property, Object[] values)
    {
        if (property == null || values == null) return;
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    // ---------------- P3 环境资源 ----------------

    private static GameObject BuildCloudLayer(Material material)
    {
        if (material == null) return null;

        // 注意：第二关的视觉缩放是 worldUnitsPerMeter = 0.001，
        // 8 km 的世界高度是 8 个 Unity 单位，云层必须按这个比例摆放。
        const float cloudWorldY = 8000f * 0.001f;
        GameObject root = new GameObject("Cloud Layer");
        for (int i = 0; i < 3; i++)
        {
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Cloud Deck " + i;
            plane.transform.SetParent(root.transform, false);
            plane.transform.position = new Vector3(0f, cloudWorldY + i * 0.28f, 0f);
            plane.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
            plane.transform.localScale = new Vector3(24f, 1f, 24f);

            MeshRenderer renderer = plane.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            Collider collider = plane.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
        }

        root.SetActive(false);
        return root;
    }

    private static CanvasGroup BuildCloudOverlay(GameObject canvasObject)
    {
        GameObject overlay = new GameObject(
            "Cloud Overlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        overlay.transform.SetParent(canvasObject.transform, false);

        RectTransform rect = overlay.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = overlay.GetComponent<Image>();
        image.color = new Color(0.86f, 0.90f, 0.95f);
        image.raycastTarget = false;

        CanvasGroup group = overlay.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        overlay.transform.SetAsFirstSibling();
        return group;
    }

    // ---------------- UI 构建 ----------------

    private static UiRefs BuildUi(TMP_FontAsset font, Level2InputController inputController)
    {
        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        UiRefs ui = new UiRefs();
        ui.input = inputController;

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
        ui.telemetry = canvasObject.AddComponent<TelemetryHUD>();
        ui.hud = canvasObject.AddComponent<Level2HUD>();
        ui.techHud = canvasObject.AddComponent<Level2TechHUD>();

        // ===== 左侧遥测面板（TelemetryHUD 负责填充） =====
        GameObject telemetryPanel = CreatePanel(
            canvasObject.transform, "Telemetry Panel",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(128f, -36f), new Vector2(420f, 400f), PanelDark, false);
        ui.telemetryPanel = telemetryPanel;
        CreateAccent(telemetryPanel.transform, HudCyan, 0f);

        CreateText(telemetryPanel.transform, "Title", "遥测", font, 22f, HudGold,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -14f), new Vector2(200f, 30f), false);

        ui.altitudeText = CreateText(telemetryPanel.transform, "Altitude", "高度 0.0 km", font, 30f, HudCyan,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -48f), new Vector2(372f, 40f), false);

        ui.speedText = CreateText(telemetryPanel.transform, "Speed", "速度 0 m/s", font, 26f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -92f), new Vector2(372f, 34f), false);

        ui.twrText = CreateText(telemetryPanel.transform, "Twr", "推重比 0.00", font, 26f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -128f), new Vector2(372f, 34f), false);

        ui.deltaVText = CreateText(telemetryPanel.transform, "DeltaV", "剩余DV 0 m/s", font, 24f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -164f), new Vector2(372f, 30f), false);

        ui.deltaVFill = CreateProgressBar(
            telemetryPanel.transform, "DeltaV Bar", new Vector2(24f, -198f), new Vector2(330f, 10f),
            new Color(0.1f, 0.16f, 0.2f, 0.8f), HudGold);

        ui.batteryText = CreateText(telemetryPanel.transform, "Battery", "电池 100%", font, 24f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -220f), new Vector2(372f, 30f), false);

        ui.batteryFill = CreateProgressBar(
            telemetryPanel.transform, "Battery Bar", new Vector2(24f, -254f), new Vector2(330f, 10f),
            new Color(0.1f, 0.16f, 0.2f, 0.8f), HudCyan);

        CreateText(telemetryPanel.transform, "Stack Label", "分级堆栈", font, 20f, HudGold,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -278f), new Vector2(200f, 28f), false);

        ui.stageStackLabels = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            ui.stageStackLabels[i] = CreateText(
                telemetryPanel.transform, "Stage " + i, "级 " + (i + 1), font, 22f, HudWhite,
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -306f - i * 26f), new Vector2(372f, 26f), false);
        }

        // 旧版遥测面板隐藏（U2 新版飞行 HUD 替代；保留对象避免旧引用丢失）。
        telemetryPanel.SetActive(false);

        // ===== 右上角：任务目标 + 飞行数据（随飞行阶段显示） =====
        GameObject flightPanel = new GameObject("Flight HUD Group", typeof(RectTransform));
        flightPanel.transform.SetParent(canvasObject.transform, false);
        RectTransform flightRect = flightPanel.GetComponent<RectTransform>();
        flightRect.anchorMin = Vector2.zero;
        flightRect.anchorMax = Vector2.one;
        flightRect.offsetMin = Vector2.zero;
        flightRect.offsetMax = Vector2.zero;
        ui.flightPanel = flightPanel;

        GameObject objectivePanel = CreatePanel(
            flightPanel.transform, "Objective Panel",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-128f, -36f), new Vector2(420f, 190f), PanelDark, false);
        CreateAccent(objectivePanel.transform, HudGold, 0f);

        ui.objectiveText = CreateText(objectivePanel.transform, "Objective", "任务目标：高度 > 70 km 且水平速度 > 2000 m/s",
            font, 21f, HudCyan, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -14f), new Vector2(400f, 30f), false);

        CreateText(objectivePanel.transform, "Alt Label", "高度目标 70 km", font, 20f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -52f), new Vector2(260f, 26f), false);
        ui.altitudeFill = CreateProgressBar(
            objectivePanel.transform, "Alt Bar", new Vector2(20f, -84f), new Vector2(380f, 12f),
            new Color(0.1f, 0.16f, 0.2f, 0.8f), HudCyan);

        CreateText(objectivePanel.transform, "HSpeed Label", "水平速度目标 2000 m/s", font, 20f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -104f), new Vector2(300f, 26f), false);
        ui.horizontalFill = CreateProgressBar(
            objectivePanel.transform, "HSpeed Bar", new Vector2(20f, -136f), new Vector2(380f, 12f),
            new Color(0.1f, 0.16f, 0.2f, 0.8f), HudGold);

        CreateText(objectivePanel.transform, "Hint", "动压 > 45 kPa 时必须把油门降到 70% 以下",
            font, 18f, new Color(0.75f, 0.82f, 0.86f), TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -158f), new Vector2(400f, 24f), false);

        GameObject infoPanel = CreatePanel(
            flightPanel.transform, "Flight Info Panel",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-128f, -242f), new Vector2(420f, 250f), PanelDark, false);
        CreateAccent(infoPanel.transform, HudCyan, 0f);

        ui.pressureText = CreateText(infoPanel.transform, "Pressure", "动压 0.0 kPa", font, 25f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -16f), new Vector2(380f, 30f), false);

        ui.throttleText = CreateText(infoPanel.transform, "Throttle", "油门 100%", font, 25f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -54f), new Vector2(380f, 30f), false);

        ui.stageText = CreateText(infoPanel.transform, "Stage", "分级 1/3", font, 25f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -92f), new Vector2(380f, 30f), false);

        ui.sasText = CreateText(infoPanel.transform, "Sas", "SAS: 锁定姿态", font, 25f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -130f), new Vector2(380f, 30f), false);

        ui.flightTimeText = CreateText(infoPanel.transform, "FlightTime", "T+ 00:00.0", font, 25f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -168f), new Vector2(380f, 30f), false);

        ui.pitchText = CreateText(infoPanel.transform, "Pitch", "俯仰 0.0°", font, 25f, HudWhite,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -206f), new Vector2(380f, 30f), false);
        objectivePanel.SetActive(false);
        infoPanel.SetActive(false);

        // ===== 底部提示 / 警告 =====
        ui.hintText = CreateText(flightPanel.transform, "Hint Text", "", font, 26f, HudCyan,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 250f), new Vector2(1400f, 40f), false);
        ui.hintText.gameObject.SetActive(false);

        ui.warningText = CreateText(flightPanel.transform, "Warning Text", "",
            font, 30f, HudRed, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -44f), new Vector2(1400f, 44f), false);
        ui.warningText.gameObject.SetActive(false);

        // ===== U2 新版飞行 HUD：旧卡片面板隐藏，改用细线仪表布局 =====
        ui.hintText.gameObject.SetActive(false);
        ui.warningText.gameObject.SetActive(false);
        BuildFlightHud(flightPanel.transform, font, ui);

        // ===== 倒计时 =====
        GameObject countdownRoot = new GameObject("Countdown Root", typeof(RectTransform));
        countdownRoot.transform.SetParent(canvasObject.transform, false);
        RectTransform countdownRect = countdownRoot.GetComponent<RectTransform>();
        countdownRect.anchorMin = Vector2.zero;
        countdownRect.anchorMax = Vector2.one;
        countdownRect.offsetMin = Vector2.zero;
        countdownRect.offsetMax = Vector2.zero;
        ui.countdownRoot = countdownRoot;

        ui.countdownText = CreateText(countdownRoot.transform, "Countdown", "T−10", font, 170f,
            GuiHangXingUiTheme.Ink, TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-280f, -10f), new Vector2(900f, 200f), false);
        ui.countdownText.characterSpacing = 2f;
        GuiHangXingUiTypography.Apply(ui.countdownText, GuiHangXingUiTextRole.Numeric);

        UiSpacingPulse countdownPulse = ui.countdownText.gameObject.AddComponent<UiSpacingPulse>();
        SerializedObject countdownPulseData = new SerializedObject(countdownPulse);
        countdownPulseData.FindProperty("target").objectReferenceValue = ui.countdownText;
        countdownPulseData.FindProperty("baseSpacing").floatValue = 2f;
        countdownPulseData.FindProperty("amplitude").floatValue = 5f;
        countdownPulseData.FindProperty("frequency").floatValue = 1f;
        countdownPulseData.ApplyModifiedPropertiesWithoutUndo();

        TMP_Text countdownHint = CreateText(countdownRoot.transform, "Countdown Hint",
            "自动点火序列", font, 18f, GuiHangXingUiTheme.Gold,
            TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-280f, -190f), new Vector2(800f, 32f), false);
        countdownHint.characterSpacing = 2f;

        CreatePanel(countdownRoot.transform, "Countdown Rule",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-280f, -166f), new Vector2(520f, 1f), GuiHangXingUiTheme.Hair(0.3f), false);

        // ===== 电影航天简报：高不透明信息区，右侧布局避让火箭 =====
        GameObject briefingPanel = CreatePanel(
            canvasObject.transform, "Briefing Panel",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-80f, -20f), new Vector2(720f, 760f),
            new Color(0.051f, 0.071f, 0.086f, 0.98f), false);
        CreateBorder(briefingPanel.transform, GuiHangXingUiTheme.Hair(0.15f), 1f);
        ui.briefingPanel = briefingPanel;
        CreatePanel(briefingPanel.transform, "Briefing Accent",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -30f), new Vector2(44f, 2f), GuiHangXingUiTheme.Gold, false);

        TMP_Text briefEyebrow = CreateText(briefingPanel.transform, "Briefing Eyebrow",
            "MISSION 02  /  FLIGHT BRIEFING", font, 15f, GuiHangXingUiTheme.Gold,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(92f, -20f), new Vector2(590f, 24f), false);
        GuiHangXingUiTypography.Apply(briefEyebrow, GuiHangXingUiTextRole.Caption);
        briefEyebrow.characterSpacing = 2f;

        ui.briefingTitleText = CreateText(briefingPanel.transform, "Title", "第二关 · 发射入轨",
            font, 42f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -60f), new Vector2(656f, 60f), false);
        GuiHangXingUiTypography.Apply(ui.briefingTitleText, GuiHangXingUiTextRole.Heading);

        ui.briefingBodyText = CreateText(briefingPanel.transform, "Body",
            "任务目标：高度 70 km，水平速度超过 2000 m/s。\n" +
            "50 km 以上按序分离：助推器 → 整流罩 → 芯一级。",
            font, 22f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -136f), new Vector2(656f, 84f), true);
        ui.briefingBodyText.lineSpacing = 8f;
        UiTypewriter briefingTypewriter = ui.briefingBodyText.gameObject.AddComponent<UiTypewriter>();
        SerializedObject typewriterData = new SerializedObject(briefingTypewriter);
        typewriterData.FindProperty("target").objectReferenceValue = ui.briefingBodyText;
        typewriterData.FindProperty("charactersPerSecond").floatValue = 58f;
        typewriterData.FindProperty("startDelay").floatValue = 0.25f;
        typewriterData.ApplyModifiedPropertiesWithoutUndo();

        CreatePanel(briefingPanel.transform, "MaxQ Accent",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -238f), new Vector2(2f, 60f), GuiHangXingUiTheme.Amber, false);
        TMP_Text maxQTitle = CreateText(briefingPanel.transform, "MaxQ Title", "MAX Q · 动压警告",
            font, 20f, GuiHangXingUiTheme.Gold, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(48f, -232f), new Vector2(624f, 30f), false);
        GuiHangXingUiTypography.Apply(maxQTitle, GuiHangXingUiTextRole.Heading);
        CreateText(briefingPanel.transform, "MaxQ Detail", "动压超过 45 kPa 时，将油门控制在 70% 以下。",
            font, 20f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(48f, -270f), new Vector2(624f, 40f), true);

        string[] briefingCardNames = { "Dv Card", "Twr Card" };
        for (int i = 0; i < briefingCardNames.Length; i++)
        {
            GameObject card = CreatePanel(briefingPanel.transform, briefingCardNames[i],
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(32f + i * 336f, -336f), new Vector2(320f, 110f),
                new Color(0.075f, 0.094f, 0.106f, 1f), false);
            CreateBorder(card.transform, GuiHangXingUiTheme.Hair(0.13f), 1f);
        }
        CreateText(briefingPanel.transform, "Dv Caption", "全箭 Δv",
            font, 17f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(48f, -352f), new Vector2(280f, 26f), false);
        ui.briefingDvText = CreateText(briefingPanel.transform, "Dv Value", "0",
            font, 38f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(48f, -383f), new Vector2(225f, 52f), false);
        GuiHangXingUiTypography.Apply(ui.briefingDvText, GuiHangXingUiTextRole.Numeric);
        TMP_Text dvUnit = CreateText(briefingPanel.transform, "Dv Unit", "m/s",
            font, 15f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(270f, -405f), new Vector2(66f, 24f), false);
        GuiHangXingUiTypography.Apply(dvUnit, GuiHangXingUiTextRole.Numeric);
        CreateText(briefingPanel.transform, "Twr Caption", "起飞推重比",
            font, 17f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(384f, -352f), new Vector2(280f, 26f), false);
        ui.briefingTwrText = CreateText(briefingPanel.transform, "Twr Value", "0.00",
            font, 38f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(384f, -383f), new Vector2(280f, 52f), false);
        GuiHangXingUiTypography.Apply(ui.briefingTwrText, GuiHangXingUiTextRole.Numeric);

        TMP_Text checklistHeading = CreateText(briefingPanel.transform, "Checklist Title", "任务清单",
            font, 16f, GuiHangXingUiTheme.Gold, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -472f), new Vector2(300f, 26f), false);
        GuiHangXingUiTypography.Apply(checklistHeading, GuiHangXingUiTextRole.Heading);
        string[] checklist = { "高度达到 70 km", "水平速度超过 2000 m/s", "安全通过 Max Q" };
        for (int i = 0; i < checklist.Length; i++)
        {
            float y = -510f - i * 31f;
            GameObject box = CreatePanel(briefingPanel.transform, "Checkbox " + i,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, y), new Vector2(13f, 13f), Color.clear, false);
            CreateBorder(box.transform, GuiHangXingUiTheme.Hair(0.42f), 1f);
            CreateText(briefingPanel.transform, "Checklist Item " + i, checklist[i],
                font, 18f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(60f, y + 4f), new Vector2(610f, 26f), false);
        }

        TMP_Text keysHeading = CreateText(briefingPanel.transform, "Keys Title", "飞行控制",
            font, 16f, GuiHangXingUiTheme.Gold, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -614f), new Vector2(300f, 26f), false);
        GuiHangXingUiTypography.Apply(keysHeading, GuiHangXingUiTextRole.Heading);
        string[] keyCaps = { "A / D", "W / S", "SPACE", "T", "R" };
        string[] keyDescs = { "压杆", "油门", "分离", "SAS", "重开" };
        for (int i = 0; i < keyCaps.Length; i++)
        {
            int column = i < 3 ? 0 : 1;
            int row = i < 3 ? i : i - 3;
            float x = 32f + column * 336f;
            float y = -650f - row * 29f;
            GameObject keyChip = CreatePanel(briefingPanel.transform, "Key Chip " + i,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, y), new Vector2(78f, 24f), new Color(0.09f, 0.11f, 0.12f, 1f), false);
            CreateBorder(keyChip.transform, GuiHangXingUiTheme.Hair(0.20f), 1f);
            TMP_Text keyLabel = CreateText(keyChip.transform, "Key Label", keyCaps[i], font, 12f,
                GuiHangXingUiTheme.InkDim, TextAlignmentOptions.Center,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(78f, 24f), false);
            GuiHangXingUiTypography.Apply(keyLabel, GuiHangXingUiTextRole.Keycap);
            CreateText(briefingPanel.transform, "Key Desc " + i, keyDescs[i],
                font, 17f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x + 94f, y + 2f), new Vector2(220f, 26f), false);
        }
        // ===== 结算复盘（U3 编辑式布局） =====
        GameObject resultPanel = CreatePanel(
            canvasObject.transform, "Result Panel",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero,
            new Color(0.051f, 0.071f, 0.086f, 0.97f), true);
        ui.resultPanel = resultPanel;
        CreateBorder(resultPanel.transform, GuiHangXingUiTheme.Hair(0.14f), 1f);

        TMP_Text debriefEyebrow = CreateText(resultPanel.transform, "Debrief Eyebrow",
            "MISSION 02  /  FLIGHT DEBRIEF", font, 16f, GuiHangXingUiTheme.Gold,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(96f, -96f), new Vector2(520f, 22f), false);
        debriefEyebrow.characterSpacing = 2f;
        GuiHangXingUiTypography.Apply(debriefEyebrow, GuiHangXingUiTextRole.Caption);

        ui.resultTitle = CreateText(resultPanel.transform, "Result Title", "发射失败",
            font, 76f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(96f, -160f), new Vector2(610f, 114f), false);
        ui.resultTitle.characterSpacing = 2f;
        GuiHangXingUiTypography.Apply(ui.resultTitle, GuiHangXingUiTextRole.Heading);

        ui.resultTitleCn = CreateText(resultPanel.transform, "Result Title CN", "FAILURE",
            font, 30f, GuiHangXingUiTheme.Red, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(100f, -286f), new Vector2(520f, 44f), false);
        ui.resultTitleCn.characterSpacing = 3f;
        GuiHangXingUiTypography.Apply(ui.resultTitleCn, GuiHangXingUiTextRole.Caption);

        ui.resultReason = CreateText(resultPanel.transform, "Result Reason", "",
            font, 22f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(100f, -356f), new Vector2(540f, 154f), true);
        ui.resultReason.lineSpacing = 10f;

        ui.retryButton = CreateTextActionButton(
            resultPanel.transform, "Retry", "重新发射", "R", font,
            new Vector2(96f, 156f), new Vector2(320f, 54f));

        ui.backButton = CreateTextActionButton(
            resultPanel.transform, "Back", "返回菜单", "ESC", font,
            new Vector2(96f, 94f), new Vector2(320f, 54f));

        // 曲线区域
        CreatePanel(resultPanel.transform, "Chart Rule",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(760f, -150f), new Vector2(1000f, 1f), GuiHangXingUiTheme.Hair(0.16f), false);

        TMP_Text chartTitleText = CreateText(resultPanel.transform, "Chart Title", "飞行遥测",
            font, 18f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(760f, -168f), new Vector2(500f, 22f), false);
        chartTitleText.characterSpacing = 1f;
        GuiHangXingUiTypography.Apply(chartTitleText, GuiHangXingUiTextRole.Heading);

        TMP_Text chartLegend = CreateText(resultPanel.transform, "Chart Legend", "高度 · 冰青    速度 · 柔金",
            font, 16f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopRight,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(760f, -168f), new Vector2(1000f, 22f), false);
        chartLegend.characterSpacing = 0f;

        GameObject chartObject = new GameObject(
            "Telemetry Chart", typeof(RectTransform), typeof(Level2TelemetryChart), typeof(CanvasGroup));
        chartObject.transform.SetParent(resultPanel.transform, false);
        RectTransform chartRect = chartObject.GetComponent<RectTransform>();
        chartRect.anchorMin = new Vector2(0f, 1f);
        chartRect.anchorMax = new Vector2(0f, 1f);
        chartRect.pivot = new Vector2(0f, 1f);
        chartRect.anchoredPosition = new Vector2(760f, -200f);
        chartRect.sizeDelta = new Vector2(1000f, 300f);

        ui.chart = chartObject.GetComponent<Level2TelemetryChart>();
        if (ui.chart != null) ui.chart.raycastTarget = false;
        ui.chartGroup = chartObject.GetComponent<CanvasGroup>();

        TMP_Text axisText = CreateText(resultPanel.transform, "Chart Axis", "时间 →",
            font, 14f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopRight,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(760f, -506f), new Vector2(1000f, 22f), false);
        axisText.characterSpacing = 1f;

        // 四列数字
        GameObject statsRoot = new GameObject("Result Stats", typeof(RectTransform));
        statsRoot.transform.SetParent(resultPanel.transform, false);
        RectTransform statsRect = statsRoot.GetComponent<RectTransform>();
        statsRect.anchorMin = new Vector2(0f, 1f);
        statsRect.anchorMax = new Vector2(0f, 1f);
        statsRect.pivot = new Vector2(0f, 1f);
        statsRect.anchoredPosition = new Vector2(760f, -560f);
        statsRect.sizeDelta = new Vector2(1000f, 150f);

        string[] statLabels = { "用时", "最高高度", "最大速度", "峰值动压" };
        string[] statUnits = { "S", "KM", "M/S", "KPA" };
        TMP_Text[] statValues = new TMP_Text[4];

        for (int i = 0; i < 4; i++)
        {
            float x = i * 250f;

            GameObject statCard = CreatePanel(statsRoot.transform, "Stat Card " + i,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, -4f), new Vector2(232f, 132f),
                new Color(0.10f, 0.12f, 0.14f, 0.52f), false);
            CreateBorder(statCard.transform, new Color(1f, 1f, 1f, 0.10f), 1f);

            TMP_Text label = CreateText(statsRoot.transform, "Stat Label " + i, statLabels[i],
                font, 16f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x + 16f, -19f), new Vector2(205f, 25f), false);
            label.characterSpacing = 0f;

            statValues[i] = CreateText(statsRoot.transform, "Stat Value " + i, "0",
                font, 34f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x + 16f, -54f), new Vector2(174f, 48f), false);
            statValues[i].characterSpacing = 0f;
            GuiHangXingUiTypography.Apply(statValues[i], GuiHangXingUiTextRole.Numeric);

            TMP_Text unit = CreateText(statsRoot.transform, "Stat Unit " + i, statUnits[i],
                font, 14f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x + 170f, -74f), new Vector2(56f, 24f), false);
            unit.characterSpacing = 0f;
            GuiHangXingUiTypography.Apply(unit, GuiHangXingUiTextRole.Numeric);
        }

        ui.resultTimeValue = statValues[0];
        ui.resultAltitudeValue = statValues[1];
        ui.resultSpeedValue = statValues[2];
        ui.resultPressureValue = statValues[3];

        // 失败原因只在左侧正文显示一次，避免重复警告卡片分散注意力。
        ui.resultWarningTag = null;
        ui.resultSeal = null;
        // 倒计时数字要盖在任务简报之上，否则会被简报面板遮住。
        ui.countdownRoot.transform.SetSiblingIndex(ui.briefingPanel.transform.GetSiblingIndex() + 1);

        // ===== 底部操作栏 =====
        GameObject controlBar = new GameObject("Control Bar", typeof(RectTransform));
        controlBar.transform.SetParent(canvasObject.transform, false);
        RectTransform controlRect = controlBar.GetComponent<RectTransform>();
        controlRect.anchorMin = new Vector2(0.5f, 0f);
        controlRect.anchorMax = new Vector2(0.5f, 0f);
        controlRect.pivot = new Vector2(0.5f, 0f);
        controlRect.anchoredPosition = new Vector2(0f, 32f);
        controlRect.sizeDelta = new Vector2(1500f, 100f);
        ui.controlBar = controlBar;

        float buttonY = 10f;
        float buttonW = 196f;
        float buttonH = 58f;

        Button leftPitch = CreateGhostControlButton(
            controlBar.transform, "Left Pitch", "左压杆", "A / ←", font,
            new Vector2(-560f, buttonY), new Vector2(buttonW, buttonH));
        ConfigureHoldButton(leftPitch, inputController, Level2HoldButton.ActionKind.PitchLeft);

        Button rightPitch = CreateGhostControlButton(
            controlBar.transform, "Right Pitch", "右压杆", "D / →", font,
            new Vector2(-350f, buttonY), new Vector2(buttonW, buttonH));
        ConfigureHoldButton(rightPitch, inputController, Level2HoldButton.ActionKind.PitchRight);

        Button throttleDown = CreateGhostControlButton(
            controlBar.transform, "Throttle Down", "－ 油门", "S", font,
            new Vector2(-140f, buttonY), new Vector2(buttonW, buttonH));
        ConfigureHoldButton(throttleDown, inputController, Level2HoldButton.ActionKind.ThrottleDown);

        Button throttleUp = CreateGhostControlButton(
            controlBar.transform, "Throttle Up", "＋ 油门", "W", font,
            new Vector2(70f, buttonY), new Vector2(buttonW, buttonH));
        ConfigureHoldButton(throttleUp, inputController, Level2HoldButton.ActionKind.ThrottleUp);

        ui.separationButton = CreateGhostControlButton(
            controlBar.transform, "Separate", "分离", "SPACE", font,
            new Vector2(280f, buttonY), new Vector2(buttonW, buttonH));

        ui.sasButton = CreateGhostControlButton(
            controlBar.transform, "Sas", "SAS", "T", font,
            new Vector2(510f, buttonY), new Vector2(236f, buttonH));

        // 直接复用按钮自带的文字作为 SAS 模式标签，避免两段文字叠在一起。
        ui.sasButtonLabel = ui.sasButton.GetComponentInChildren<TMP_Text>(true);
        if (ui.sasButtonLabel != null)
        {
            ui.sasButtonLabel.fontSize = 18f;
            ui.sasButtonLabel.rectTransform.sizeDelta = new Vector2(174f, 32f);
            ui.sasButtonLabel.text = "SAS:锁定姿态";
        }

        // P2 科技 HUD：刻度带 / 俯仰梯 / 事件流。
        BuildTechUi(canvasObject.transform, font, ui);

        return ui;
    }

    private static Button CreateGhostControlButton(
        Transform parent, string objectName, string label, string keyHint,
        TMP_FontAsset font, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject buttonObject = CreatePanel(
            parent, objectName,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            anchoredPosition, size, GuiHangXingUiTheme.GhostButtonFill, true);

        Image image = buttonObject.GetComponent<Image>();
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock buttonColors = button.colors;
        buttonColors.normalColor = Color.white;
        buttonColors.highlightedColor = new Color(1f, 0.89f, 0.69f, 1f);
        buttonColors.selectedColor = buttonColors.highlightedColor;
        buttonColors.pressedColor = new Color(0.74f, 0.62f, 0.46f, 1f);
        buttonColors.disabledColor = new Color(0.35f, 0.35f, 0.35f, 0.65f);
        button.colors = buttonColors;

        CreateBorder(buttonObject.transform, GuiHangXingUiTheme.WithAlpha(GuiHangXingUiTheme.Gold, 0.35f), 1f);

        TMP_Text labelText = CreateText(
            buttonObject.transform, "Label", label, font, 22f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(20f, 0f), new Vector2(size.x - 110f, 30f), false);
        labelText.characterSpacing = 0f;
        GuiHangXingUiTypography.Apply(labelText, GuiHangXingUiTextRole.Heading);

        TMP_Text keyText = CreateText(
            buttonObject.transform, "Key Hint", keyHint, font, 12f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-16f, 0f), new Vector2(100f, 22f), false);
        keyText.characterSpacing = 0f;
        GuiHangXingUiTypography.Apply(keyText, GuiHangXingUiTextRole.Keycap);

        return button;
    }

    private static void CreateBorder(Transform parent, Color color, float thickness)
    {
        CreatePanel(parent, "Border Top",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, thickness), color, false);
        CreatePanel(parent, "Border Bottom",
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, thickness), color, false);
        CreatePanel(parent, "Border Left",
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(thickness, 0f), color, false);
        CreatePanel(parent, "Border Right",
            new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
            Vector2.zero, new Vector2(thickness, 0f), color, false);
    }

    private static void BuildFlightHud(Transform parent, TMP_FontAsset font, UiRefs ui)
    {
        Color ink = GuiHangXingUiTheme.Ink;
        Color dim = GuiHangXingUiTheme.InkDim;
        Color faint = GuiHangXingUiTheme.InkFaint;
        Color ice = GuiHangXingUiTheme.Gold;
        Color labelColor = GuiHangXingUiTheme.InkDim;

        TMP_Text mission = CreateText(parent, "Mission Tag", "任务 02 · 上升段", font, 16f, ice,
            TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(115f, -52f), new Vector2(520f, 26f), false);
        mission.characterSpacing = 2f;
        GuiHangXingUiTypography.Apply(mission, GuiHangXingUiTextRole.Heading);

        ui.topClock = CreateText(parent, "Top Clock", "T+ 00:00.0", font, 16f, labelColor,
            TextAlignmentOptions.TopRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-115f, -52f), new Vector2(320f, 26f), false);
        ui.topClock.characterSpacing = 0f;
        GuiHangXingUiTypography.Apply(ui.topClock, GuiHangXingUiTextRole.Numeric);

        GameObject warningGroup = CreatePanel(parent, "MAX Q Warning",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -42f), new Vector2(680f, 38f),
            new Color(0.22f, 0.10f, 0.06f, 0.96f), false);
        ui.missionWarningGroup = warningGroup;

        GameObject warningBar = CreatePanel(warningGroup.transform, "Warning Bar",
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(2f, 0f), GuiHangXingUiTheme.Red, false);
        ui.warningBar = warningBar.GetComponent<Image>();

        ui.missionWarning = CreateText(warningGroup.transform, "Warning Text", "", font, 19f,
            new Color(1f, 0.84f, 0.79f), TextAlignmentOptions.Left,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(24f, 0f), new Vector2(-40f, 26f), false);
        ui.missionWarning.characterSpacing = 0f;
        warningGroup.SetActive(false);

        GameObject spine = new GameObject("Flight Spine", typeof(RectTransform));
        spine.transform.SetParent(parent, false);
        RectTransform spineRect = spine.GetComponent<RectTransform>();
        spineRect.anchorMin = new Vector2(0f, 1f);
        spineRect.anchorMax = new Vector2(0f, 1f);
        spineRect.pivot = new Vector2(0f, 1f);
        spineRect.anchoredPosition = new Vector2(150f, -108f);
        spineRect.sizeDelta = new Vector2(560f, 560f);

        TMP_Text altLabel = CreateText(spine.transform, "Altitude Label", "高度 · 公里", font, 18f, labelColor,
            TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            Vector2.zero, new Vector2(400f, 24f), false);
        altLabel.characterSpacing = 2f;

        GameObject rollerObject = new GameObject("Altitude Roller",
            typeof(RectTransform), typeof(RectMask2D), typeof(UiNumberRoller));
        rollerObject.transform.SetParent(spine.transform, false);
        RectTransform rollerRect = rollerObject.GetComponent<RectTransform>();
        rollerRect.anchorMin = new Vector2(0f, 1f);
        rollerRect.anchorMax = new Vector2(0f, 1f);
        rollerRect.pivot = new Vector2(0f, 1f);
        rollerRect.anchoredPosition = new Vector2(-4f, -26f);
        rollerRect.sizeDelta = new Vector2(520f, 190f);

        ui.spineAltValue = CreateText(rollerObject.transform, "Altitude Current", "0.0", font, 112f, ink,
            TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(520f, 190f), false);
        ui.spineAltValue.characterSpacing = 0f;
        GuiHangXingUiTypography.Apply(ui.spineAltValue, GuiHangXingUiTextRole.Numeric);
        ui.spineAltValue.enableWordWrapping = false;
        ui.spineAltValue.rectTransform.anchoredPosition = Vector2.zero;

        TMP_Text altNext = CreateText(rollerObject.transform, "Altitude Next", "0.0", font, 112f, ink,
            TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, -190f), new Vector2(520f, 190f), false);
        altNext.characterSpacing = 0f;
        GuiHangXingUiTypography.Apply(altNext, GuiHangXingUiTextRole.Numeric);
        altNext.enableWordWrapping = false;

        ui.spineAltitudeRoller = rollerObject.GetComponent<UiNumberRoller>();
        ui.spineAltRect = rollerRect;

        SerializedObject rollerData = new SerializedObject(ui.spineAltitudeRoller);
        rollerData.FindProperty("currentText").objectReferenceValue = ui.spineAltValue;
        rollerData.FindProperty("nextText").objectReferenceValue = altNext;
        rollerData.FindProperty("lineHeight").floatValue = 190f;
        rollerData.FindProperty("rollDuration").floatValue = 0.18f;
        rollerData.ApplyModifiedPropertiesWithoutUndo();

        CreatePanel(spine.transform, "Spine Rule",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -196f), new Vector2(520f, 1f), GuiHangXingUiTheme.Hair(0.16f), false);

        string[] labels = { "速度", "飞行时间", "油门", "分级", "剩余 Δv", "电池" };
        float[] rowY = { -226f, -292f, -358f };
        TMP_Text[] values = new TMP_Text[6];

        for (int i = 0; i < 6; i++)
        {
            int col = i % 2;
            int row = i / 2;
            float x = col == 0 ? 0f : 280f;
            float y = rowY[row];

            TMP_Text label = CreateText(spine.transform, "Label " + i, labels[i], font, 17f, labelColor,
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, y), new Vector2(200f, 22f), false);
            label.characterSpacing = 1f;

            TMP_Text value = CreateText(spine.transform, "Value " + i, "—", font, 26f, ink,
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, y - 22f), new Vector2(256f, 34f), false);
            value.characterSpacing = 0f;
            GuiHangXingUiTypography.Apply(value, GuiHangXingUiTextRole.Numeric);
            values[i] = value;

            CreatePanel(spine.transform, "Row Rule " + i,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, y - 14f), new Vector2(248f, 1f), GuiHangXingUiTheme.Hair(0.10f), false);
        }

        ui.spineSpeed = values[0];
        ui.spineTime = values[1];
        ui.spineThrottle = values[2];
        ui.spineStage = values[3];
        ui.spineDeltaV = values[4];
        ui.spineBattery = values[5];

        GameObject state = new GameObject("Flight State", typeof(RectTransform));
        state.transform.SetParent(parent, false);
        RectTransform stateRect = state.GetComponent<RectTransform>();
        stateRect.anchorMin = new Vector2(1f, 1f);
        stateRect.anchorMax = new Vector2(1f, 1f);
        stateRect.pivot = new Vector2(1f, 1f);
        stateRect.anchoredPosition = new Vector2(-150f, -108f);
        stateRect.sizeDelta = new Vector2(300f, 380f);

        string[] stateLabels = { "最大动压", "油门", "分级", "SAS" };
        TMP_Text[] stateValues = new TMP_Text[stateLabels.Length];
        for (int i = 0; i < stateLabels.Length; i++)
        {
            float y = -i * 58f;

            CreatePanel(state.transform, "State Rule " + i,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, y - 12f), new Vector2(0f, 1f), GuiHangXingUiTheme.Hair(0.12f), false);

            TMP_Text label = CreateText(state.transform, "State Label " + i, stateLabels[i], font, 17f, labelColor,
                TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, y), new Vector2(200f, 22f), false);
            label.characterSpacing = 1f;

            stateValues[i] = CreateText(state.transform, "State Value " + i, "—", font, 24f, ink,
                TextAlignmentOptions.TopRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, y - 24f), new Vector2(300f, 30f), false);
            stateValues[i].characterSpacing = 0f;
            GuiHangXingUiTypography.Apply(stateValues[i], i < 3 ? GuiHangXingUiTextRole.Numeric : GuiHangXingUiTextRole.Body);
        }

        ui.stateMaxQ = stateValues[0];
        ui.stateThrottle = stateValues[1];
        ui.stateStage = stateValues[2];
        ui.stateSas = stateValues[3];

        Canvas owningCanvas = parent.GetComponentInParent<Canvas>();
        if (owningCanvas != null)
        {
            ui.dashboard = owningCanvas.gameObject.AddComponent<Level2DashboardHUD>();
        }
    }
    private static Button CreateTextActionButton(
        Transform parent, string objectName, string label, string keyHint,
        TMP_FontAsset font, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject root = CreatePanel(
            parent, objectName,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            anchoredPosition, size, new Color(0.09f, 0.10f, 0.105f, 0.86f), true);

        Image image = root.GetComponent<Image>();
        Button button = root.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock buttonColors = button.colors;
        buttonColors.normalColor = Color.white;
        buttonColors.highlightedColor = new Color(1f, 0.89f, 0.69f, 1f);
        buttonColors.selectedColor = buttonColors.highlightedColor;
        buttonColors.pressedColor = new Color(0.74f, 0.62f, 0.46f, 1f);
        buttonColors.disabledColor = new Color(0.35f, 0.35f, 0.35f, 0.65f);
        button.colors = buttonColors;
        root.AddComponent<UiButtonHover>();

        CreateBorder(root.transform, GuiHangXingUiTheme.Hair(0.22f), 1f);

        TMP_Text labelText = CreateText(
            root.transform, "Label", label, font, 22f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(18f, 0f), new Vector2(size.x - 110f, 30f), false);
        labelText.characterSpacing = 0f;
        GuiHangXingUiTypography.Apply(labelText, GuiHangXingUiTextRole.Heading);

        GameObject keyChip = CreatePanel(root.transform, "Key Chip",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-14f, 0f), new Vector2(48f, 26f), new Color(0.02f, 0.05f, 0.07f, 0.45f), false);
        CreateBorder(keyChip.transform, GuiHangXingUiTheme.Hair(0.25f), 1f);
        TMP_Text keyText = CreateText(
            keyChip.transform, "Key Hint", keyHint, font, 11f, new Color(0.85f, 0.91f, 0.94f),
            TextAlignmentOptions.Center,
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(48f, 24f), false);
        keyText.characterSpacing = 0f;
        GuiHangXingUiTypography.Apply(keyText, GuiHangXingUiTextRole.Keycap);

        return button;
    }

    private static void BuildTechUi(Transform canvas, TMP_FontAsset font, UiRefs ui)
    {
        // ----- 左右刻度带 -----
        ui.altitudeTapeLabels = CreateTape(canvas, "Altitude Tape", out ui.altitudeTapePanel, font,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f),
            "高度", HudCyan);
        ui.speedTapeLabels = CreateTape(canvas, "Speed Tape", out ui.speedTapePanel, font,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f),
            "速度", HudGold);

        // ----- 俯仰梯 -----
        GameObject ladder = CreatePanel(canvas, "Pitch Ladder",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 120f), new Vector2(860f, 92f),
            new Color(0.051f, 0.071f, 0.086f, 0.76f), false);
        ui.pitchLadderPanel = ladder;

        TMP_Text ladderTitle = CreateText(ladder.transform, "Title", "地平线", font, 14f, HudCyan,
            TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(16f, 12f), new Vector2(140f, 24f), false);
        ladderTitle.characterSpacing = 1f;

        TMP_Text rangeText = CreateText(ladder.transform, "Range", "-30° … +90°", font, 14f,
            GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(16f, -12f), new Vector2(140f, 22f), false);
        GuiHangXingUiTypography.Apply(rangeText, GuiHangXingUiTextRole.Numeric);

        float usable = 660f;
        int[] angles = { -30, -15, 0, 15, 30, 45, 60, 75, 90 };
        for (int i = 0; i < angles.Length; i++)
        {
            int angle = angles[i];
            float t = (angle + 30f) / 120f;
            float x = (t - 0.5f) * usable;
            bool major = angle % 30 == 0;

            CreatePanel(ladder.transform, "Tick " + angle,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 4f), new Vector2(2f, major ? 18f : 10f),
                GuiHangXingUiTheme.Hair(major ? 0.65f : 0.35f), false);

            TMP_Text angleText = CreateText(ladder.transform, "Angle " + angle, angle + "°", font, 16f,
                GuiHangXingUiTheme.InkDim, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, -19f), new Vector2(60f, 22f), false);
            GuiHangXingUiTypography.Apply(angleText, GuiHangXingUiTextRole.Numeric);
        }

        GameObject pointer = CreatePanel(ladder.transform, "Pointer",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 8f), new Vector2(4f, 34f), HudGold, false);
        ui.pitchPointer = pointer.GetComponent<RectTransform>();

        ui.pitchValueText = CreateText(ladder.transform, "Pitch Value", "俯仰 0°", font, 18f, HudGold,
            TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-16f, 0f), new Vector2(220f, 28f), false);
        ui.pitchValueText.characterSpacing = 2f;

        // ----- 事件时间轴 -----
        GameObject eventPanel = CreatePanel(canvas, "Event Log",
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(96f, 286f), new Vector2(470f, 210f), new Color(0.051f, 0.071f, 0.086f, 0.76f), false);
        ui.eventLogPanel = eventPanel;

        TMP_Text eventTitle = CreateText(eventPanel.transform, "Title", "任务时间线", font, 14f, HudCyan,
            TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(28f, -8f), new Vector2(360f, 22f), false);
        eventTitle.characterSpacing = 1f;

        CreatePanel(eventPanel.transform, "Timeline Rule",
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(14f, -14f), new Vector2(1f, -28f), GuiHangXingUiTheme.Hair(0.18f), false);

        ui.eventLines = new TMP_Text[5];
        for (int i = 0; i < ui.eventLines.Length; i++)
        {
            ui.eventLines[i] = CreateText(eventPanel.transform, "Event Line " + i, "", font, 18f,
                GuiHangXingUiTheme.InkDim, TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -44f - i * 36f), new Vector2(420f, 26f), false);
            ui.eventLines[i].characterSpacing = 0f;
        }
    }

    private static TMP_Text[] CreateTape(
        Transform parent, string name, out GameObject tapePanel, TMP_FontAsset font,
        Vector2 anchor, Vector2 pivot, Vector2 position, string title, Color titleColor)
    {
        GameObject tape = CreatePanel(parent, name, anchor, anchor, pivot, position,
            new Vector2(96f, 620f), new Color(0.051f, 0.071f, 0.086f, 0.74f), false);
        tapePanel = tape;

        TMP_Text tapeTitle = CreateText(tape.transform, "Tape Title", title, font, 14f, titleColor,
            TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -10f), new Vector2(94f, 20f), false);
        tapeTitle.characterSpacing = 3f;

        TMP_Text[] labels = new TMP_Text[7];
        for (int i = 0; i < labels.Length; i++)
        {
            bool center = i == labels.Length / 2;
            Color color = center ? HudGold : GuiHangXingUiTheme.InkDim;
            labels[i] = CreateText(tape.transform, "Tick " + i, "0", font, center ? 20f : 17f, color,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, (3 - i) * 72f), new Vector2(104f, 28f), false);
            GuiHangXingUiTypography.Apply(labels[i], GuiHangXingUiTextRole.Numeric);
        }

        CreatePanel(tape.transform, "Center Marker",
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-2f, 0f), new Vector2(4f, 30f), HudGold, false);

        return labels;
    }

    private static void ConfigureHoldButton(
        Button button, Level2InputController inputController, Level2HoldButton.ActionKind kind)
    {
        Level2HoldButton hold = button.gameObject.AddComponent<Level2HoldButton>();
        SerializedObject data = new SerializedObject(hold);
        data.FindProperty("input").objectReferenceValue = inputController;
        data.FindProperty("kind").intValue = (int)kind;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>把所有运行时脚本的引用写进场景序列化数据。</summary>
    private static void WireHud(
        UiRefs ui,
        LaunchLevelManager levelManager,
        LaunchRocketController rocketController,
        StagingSystem stagingSystem,
        StagingManager stagingManager,
        SASController sas,
        KspPhysics physics,
        Level2RocketVisuals rocketVisuals)
    {
        // ---- TelemetryHUD：左侧遥测 ----
        SerializedObject telemetryData = new SerializedObject(ui.telemetry);
        telemetryData.FindProperty("physics").objectReferenceValue = physics;
        telemetryData.FindProperty("staging").objectReferenceValue = stagingManager;
        telemetryData.FindProperty("sas").objectReferenceValue = sas;
        telemetryData.FindProperty("altitudeText").objectReferenceValue = ui.altitudeText;
        telemetryData.FindProperty("speedText").objectReferenceValue = ui.speedText;
        telemetryData.FindProperty("twrText").objectReferenceValue = ui.twrText;
        telemetryData.FindProperty("deltaVText").objectReferenceValue = ui.deltaVText;
        telemetryData.FindProperty("batteryText").objectReferenceValue = ui.batteryText;
        telemetryData.FindProperty("deltaVFill").objectReferenceValue = ui.deltaVFill;
        telemetryData.FindProperty("batteryFill").objectReferenceValue = ui.batteryFill;

        SerializedProperty stackLabels = telemetryData.FindProperty("stageStackLabels");
        stackLabels.arraySize = ui.stageStackLabels.Length;
        for (int i = 0; i < ui.stageStackLabels.Length; i++)
        {
            stackLabels.GetArrayElementAtIndex(i).objectReferenceValue = ui.stageStackLabels[i];
        }
        telemetryData.ApplyModifiedPropertiesWithoutUndo();

        // ---- Level2HUD：简报 / 倒计时 / 目标 / 结算 ----
        SerializedObject hudData = new SerializedObject(ui.hud);
        hudData.FindProperty("level").objectReferenceValue = levelManager;
        hudData.FindProperty("rocket").objectReferenceValue = rocketController;
        hudData.FindProperty("staging").objectReferenceValue = stagingSystem;
        hudData.FindProperty("sas").objectReferenceValue = sas;
        hudData.FindProperty("physics").objectReferenceValue = physics;

        hudData.FindProperty("briefingPanel").objectReferenceValue = ui.briefingPanel;
        hudData.FindProperty("briefingTitleText").objectReferenceValue = ui.briefingTitleText;
        hudData.FindProperty("briefingDvText").objectReferenceValue = ui.briefingDvText;
        hudData.FindProperty("briefingTwrText").objectReferenceValue = ui.briefingTwrText;
        hudData.FindProperty("countdownRoot").objectReferenceValue = ui.countdownRoot;
        hudData.FindProperty("countdownText").objectReferenceValue = ui.countdownText;

        hudData.FindProperty("flightPanel").objectReferenceValue = ui.flightPanel;
        hudData.FindProperty("objectiveText").objectReferenceValue = ui.objectiveText;
        hudData.FindProperty("pressureText").objectReferenceValue = ui.pressureText;
        hudData.FindProperty("throttleText").objectReferenceValue = ui.throttleText;
        hudData.FindProperty("stageText").objectReferenceValue = ui.stageText;
        hudData.FindProperty("sasText").objectReferenceValue = ui.sasText;
        hudData.FindProperty("hintText").objectReferenceValue = null;
        hudData.FindProperty("warningText").objectReferenceValue = null;
        hudData.FindProperty("flightTimeText").objectReferenceValue = ui.flightTimeText;
        hudData.FindProperty("pitchText").objectReferenceValue = ui.pitchText;
        hudData.FindProperty("telemetryPanel").objectReferenceValue = null;
        hudData.FindProperty("altitudeFill").objectReferenceValue = ui.altitudeFill;
        hudData.FindProperty("horizontalFill").objectReferenceValue = ui.horizontalFill;

        hudData.FindProperty("resultPanel").objectReferenceValue = ui.resultPanel;
        hudData.FindProperty("resultTitle").objectReferenceValue = ui.resultTitle;
        hudData.FindProperty("resultTitleCn").objectReferenceValue = ui.resultTitleCn;
        hudData.FindProperty("resultReason").objectReferenceValue = ui.resultReason;
        hudData.FindProperty("resultTimeValue").objectReferenceValue = ui.resultTimeValue;
        hudData.FindProperty("resultAltitudeValue").objectReferenceValue = ui.resultAltitudeValue;
        hudData.FindProperty("resultSpeedValue").objectReferenceValue = ui.resultSpeedValue;
        hudData.FindProperty("resultPressureValue").objectReferenceValue = ui.resultPressureValue;
        hudData.FindProperty("resultSeal").objectReferenceValue = ui.resultSeal;
        hudData.FindProperty("resultWarningTag").objectReferenceValue = ui.resultWarningTag;
        hudData.FindProperty("retryButton").objectReferenceValue = ui.retryButton;
        hudData.FindProperty("backButton").objectReferenceValue = ui.backButton;

        hudData.FindProperty("separationButton").objectReferenceValue = ui.separationButton;
        hudData.FindProperty("sasButton").objectReferenceValue = ui.sasButton;
        hudData.FindProperty("sasButtonLabel").objectReferenceValue = ui.sasButtonLabel;
        hudData.ApplyModifiedPropertiesWithoutUndo();

        // ---- U2 新版飞行 HUD ----
        if (ui.dashboard != null)
        {
            SerializedObject dashData = new SerializedObject(ui.dashboard);
            dashData.FindProperty("level").objectReferenceValue = levelManager;
            dashData.FindProperty("physics").objectReferenceValue = physics;
            dashData.FindProperty("sas").objectReferenceValue = sas;
            dashData.FindProperty("rocket").objectReferenceValue = rocketController;
            dashData.FindProperty("altitudeValue").objectReferenceValue = ui.spineAltValue;
            dashData.FindProperty("altitudeRect").objectReferenceValue = ui.spineAltRect;
            dashData.FindProperty("altitudeRoller").objectReferenceValue = ui.spineAltitudeRoller;
            dashData.FindProperty("speedValue").objectReferenceValue = ui.spineSpeed;
            dashData.FindProperty("timeValue").objectReferenceValue = ui.spineTime;
            dashData.FindProperty("throttleValue").objectReferenceValue = ui.spineThrottle;
            dashData.FindProperty("stageValue").objectReferenceValue = ui.spineStage;
            dashData.FindProperty("deltaVValue").objectReferenceValue = ui.spineDeltaV;
            dashData.FindProperty("batteryValue").objectReferenceValue = ui.spineBattery;
            dashData.FindProperty("maxQValue").objectReferenceValue = ui.stateMaxQ;
            dashData.FindProperty("stateThrottleValue").objectReferenceValue = ui.stateThrottle;
            dashData.FindProperty("stateStageValue").objectReferenceValue = ui.stateStage;
            dashData.FindProperty("stateSasValue").objectReferenceValue = ui.stateSas;
            dashData.FindProperty("topClock").objectReferenceValue = ui.topClock;
            dashData.FindProperty("warningGroup").objectReferenceValue = ui.missionWarningGroup;
            dashData.FindProperty("warningText").objectReferenceValue = ui.missionWarning;
            dashData.FindProperty("warningBar").objectReferenceValue = ui.warningBar;
            dashData.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- 火箭视觉脚本绑定关卡管理器 ----
        if (rocketVisuals != null)
        {
            SerializedObject visualsData = new SerializedObject(rocketVisuals);
            visualsData.FindProperty("level").objectReferenceValue = levelManager;
            visualsData.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void AddLegibilityShadows(Transform root)
    {
        UiTextShadowUtility.ApplySmallTextShadows(root);
    }

    private static void ApplyFontToAllTexts(Transform root, TMP_FontAsset font)
    {
        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null) continue;
            if (text.font == null && font != null) text.font = font;
            SerializedObject data = new SerializedObject(text);
            SerializedProperty fontAsset = data.FindProperty("m_fontAsset");
            if (fontAsset != null) fontAsset.objectReferenceValue = text.font;
            SerializedProperty material = data.FindProperty("m_sharedMaterial");
            if (material != null && text.font != null) material.objectReferenceValue = text.font.material;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(text);
        }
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

        // 运行时用 char[] 动态写入的数字、单位、提示词。
        builder.Append("0123456789.-:%/℃Δ ");
        builder.Append("动压油门分级整流罩在已抛警告超限立即收至以下重力转弯窗口建议按空格或按钮分离助推器抛芯一级进入载荷级");
        builder.Append("全箭起飞推重比用时最高大速度峰值剩余电池高度目标数据级成功失败发射正在点火准备返回原型重试");
        builder.Append("级堆栈遥测飞行通知质量满载标准增强秒千米每米");

        font.TryAddCharacters(builder.ToString(), out string missing);
        if (!string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning("GuiHangXing: 第二关字体缺少字符，运行时动态补字：" + missing);
        }

        EditorUtility.SetDirty(font);
    }

    // ---------------- 场景辅助 ----------------

    private static void RemoveComponentsInChildren<T>(GameObject root) where T : Component
    {
        T[] components = root.GetComponentsInChildren<T>(true);
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] != null)
            {
                Object.DestroyImmediate(components[i]);
            }
        }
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

    private static void SetActiveDeep(Transform root, string name, bool active)
    {
        Transform target = FindDeep(root, name);
        if (target != null) target.gameObject.SetActive(active);
    }

    private static void AddSceneToBuildSettingsFirst(string scenePath)
    {
        // 最终顺序：入口场景（若存在）→ 第二关 → 原型场景。
        const string entryScenePath = "Assets/Scenes/GuiHangXingEntry.unity";

        List<EditorBuildSettingsScene> result = new List<EditorBuildSettingsScene>();
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(entryScenePath) != null)
        {
            result.Add(new EditorBuildSettingsScene(entryScenePath, true));
        }
        result.Add(new EditorBuildSettingsScene(scenePath, true));
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PrototypeScenePath) != null)
        {
            result.Add(new EditorBuildSettingsScene(PrototypeScenePath, true));
        }

        // 保留列表里其他场景（如果有）。
        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            bool alreadyAdded = false;
            for (int j = 0; j < result.Count; j++)
            {
                if (existing[i].path == result[j].path) alreadyAdded = true;
            }
            if (!alreadyAdded) result.Add(existing[i]);
        }

        EditorBuildSettings.scenes = result.ToArray();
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
        GuiHangXingUiTypography.Apply(text, GuiHangXingUiTextRole.Body);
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

    private static Image CreateProgressBar(
        Transform parent,
        string name,
        Vector2 anchoredPosition,
        Vector2 size,
        Color backgroundColor,
        Color fillColor)
    {
        GameObject background = CreatePanel(
            parent, name,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            anchoredPosition, size, backgroundColor, false);

        GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObject.transform.SetParent(background.transform, false);
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        Image fill = fillObject.GetComponent<Image>();
        fill.sprite = uiSprite;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0f;
        fill.color = fillColor;
        fill.raycastTarget = false;

        return fill;
    }
}

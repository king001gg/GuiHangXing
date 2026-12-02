using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 构建任务 HUD、开始简报、目标进度、触控按钮和结算界面。
/// 所有界面元素在编辑器阶段生成并序列化，运行时不创建 UI 对象。
/// </summary>
public static class GuiHangXingUIBuilder
{
    public sealed class Result
    {
        public HUDController hud;
        public MissionUIController missionUI;
        public TextMeshProUGUI altitudeText;
        public TextMeshProUGUI velocityText;
        public TextMeshProUGUI verticalVelocityText;
        public TextMeshProUGUI countdownText;
        public TextMeshProUGUI twrText;
        public TextMeshProUGUI pitchText;
        public TextMeshProUGUI fuelText;
        public TextMeshProUGUI stateText;

        public Button launchButton;
        public Button separationButton;
        public Button restartButton;
        public Button assistButton;
        public TextMeshProUGUI assistButtonLabel;

        public GameObject startPanel;
        public GameObject flightUi;
        public GameObject separationPrompt;
        public GameObject pitchWarning;
        public GameObject resultPanel;
        public GameObject velocityObjectiveRoot;

        public Image altitudeFill;
        public Image velocityFill;
        public TextMeshProUGUI countdownBigText;
        public TextMeshProUGUI resultTitle;
        public TextMeshProUGUI resultReason;
        public TextMeshProUGUI resultStars;
        public TextMeshProUGUI resultStats;
        public TextMeshProUGUI resultObjective;
        public TelemetryGraphic telemetryGraph;

        public Button leftPitchButton;
        public Button rightPitchButton;

        public Button[] missionButtons = new Button[MissionCatalog.Count];
        public TextMeshProUGUI[] missionButtonLabels = new TextMeshProUGUI[MissionCatalog.Count];
        public TextMeshProUGUI missionObjectiveText;
        public Button boosterButton;
        public TextMeshProUGUI boosterButtonLabel;
        public Button fuelButton;
        public TextMeshProUGUI fuelButtonLabel;
        public Button upperStageButton;
        public TextMeshProUGUI upperStageButtonLabel;
        public TextMeshProUGUI assemblyStatsText;
        public TextMeshProUGUI assemblyWarningText;

        public TextMeshProUGUI altitudeObjectiveText;
        public TextMeshProUGUI velocityObjectiveText;
    }

    private static Sprite uiSprite;
    private static readonly Color HudCyan = GuiHangXingUiTheme.Ink;
    private static readonly Color HudGold = GuiHangXingUiTheme.Gold;
    private static readonly Color HudRed = GuiHangXingUiTheme.Red;
    private static readonly Color PanelDark = new Color(0.051f, 0.071f, 0.086f, 0.92f);
    private static readonly Color PanelDarker = new Color(0.051f, 0.071f, 0.086f, 0.97f);
    private static readonly Color ButtonTeal = new Color(0.12f, 0.14f, 0.15f, 0.72f);
    private static readonly Color ButtonGold = GuiHangXingUiTheme.Gold;

    public static Result Build(
        TMP_FontAsset font,
        RocketController rocket,
        GameManager gameManager,
        PrototypeInput prototypeInput)
    {
        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        GameObject canvasObject = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        CreateEventSystem();

        HUDController hud = canvasObject.AddComponent<HUDController>();
        MissionUIController missionUI = canvasObject.AddComponent<MissionUIController>();

        Result result = new Result();
        result.hud = hud;
        result.missionUI = missionUI;

        BuildTelemetry(canvasObject.transform, font, hud, result);
        BuildObjectivesAndFlightControls(canvasObject.transform, font, result);
        // 遥测仅在飞行阶段显示，避免从半透明的组装与复盘界面背后透出。
        canvasObject.transform.Find("Telemetry Panel").SetParent(result.flightUi.transform, false);
        canvasObject.transform.Find("Mission Title").SetParent(result.flightUi.transform, false);
        BuildStartScreen(canvasObject.transform, font, result);
        BuildCountdown(canvasObject.transform, font, result);
        BuildResultScreen(canvasObject.transform, font, result);

        // 只为缺失引用补上中文字体；显式设置的标题、数字和键位字体必须保留。
        TMP_FontAsset finalFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GuiHangXingFontBuilder.FontAssetPath);
        if (finalFont == null) finalFont = font;
        if (finalFont == null)
        {
            Debug.LogError("GuiHangXing: UI 构建时中文字体为空，中文将无法显示。");
        }
        else
        {
            ApplyFontToAllTexts(canvasObject.transform, finalFont);
            Debug.Log("GuiHangXing: UI 中文字体最终应用 = " + finalFont.name);
        }

        // 文字全部创建完成后，把字符预生成到字体图集里；运行时动态字体仍可补充。
        PrewarmFont(finalFont);
        GuiHangXingUiTypography.PrewarmAndSave(canvasObject.transform);

        SerializedObject hudData = new SerializedObject(hud);
        hudData.FindProperty("rocket").objectReferenceValue = rocket;
        hudData.FindProperty("gameManager").objectReferenceValue = gameManager;
        hudData.FindProperty("altitudeText").objectReferenceValue = result.altitudeText;
        hudData.FindProperty("velocityText").objectReferenceValue = result.velocityText;
        hudData.FindProperty("verticalVelocityText").objectReferenceValue = result.verticalVelocityText;
        hudData.FindProperty("countdownText").objectReferenceValue = result.countdownText;
        hudData.FindProperty("twrText").objectReferenceValue = result.twrText;
        hudData.FindProperty("pitchText").objectReferenceValue = result.pitchText;
        hudData.FindProperty("fuelText").objectReferenceValue = result.fuelText;
        hudData.FindProperty("stateText").objectReferenceValue = result.stateText;
        hudData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject missionData = new SerializedObject(missionUI);
        missionData.FindProperty("gameManager").objectReferenceValue = gameManager;
        missionData.FindProperty("rocket").objectReferenceValue = rocket;
        missionData.FindProperty("boosterVisuals").objectReferenceValue =
            UnityEngine.Object.FindObjectOfType<RocketBoosterVisuals>();
        missionData.FindProperty("startPanel").objectReferenceValue = result.startPanel;
        missionData.FindProperty("launchButton").objectReferenceValue = result.launchButton;

        SerializedProperty missionButtonsProp = missionData.FindProperty("missionButtons");
        SerializedProperty missionLabelsProp = missionData.FindProperty("missionButtonLabels");
        missionButtonsProp.arraySize = result.missionButtons.Length;
        missionLabelsProp.arraySize = result.missionButtonLabels.Length;
        for (int i = 0; i < result.missionButtons.Length; i++)
        {
            missionButtonsProp.GetArrayElementAtIndex(i).objectReferenceValue = result.missionButtons[i];
            missionLabelsProp.GetArrayElementAtIndex(i).objectReferenceValue = result.missionButtonLabels[i];
        }

        missionData.FindProperty("missionObjectiveText").objectReferenceValue = result.missionObjectiveText;
        missionData.FindProperty("boosterButton").objectReferenceValue = result.boosterButton;
        missionData.FindProperty("boosterButtonLabel").objectReferenceValue = result.boosterButtonLabel;
        missionData.FindProperty("fuelButton").objectReferenceValue = result.fuelButton;
        missionData.FindProperty("fuelButtonLabel").objectReferenceValue = result.fuelButtonLabel;
        missionData.FindProperty("upperStageButton").objectReferenceValue = result.upperStageButton;
        missionData.FindProperty("upperStageButtonLabel").objectReferenceValue = result.upperStageButtonLabel;
        missionData.FindProperty("assemblyStatsText").objectReferenceValue = result.assemblyStatsText;
        missionData.FindProperty("assemblyWarningText").objectReferenceValue = result.assemblyWarningText;

        missionData.FindProperty("flightUi").objectReferenceValue = result.flightUi;
        missionData.FindProperty("altitudeObjectiveText").objectReferenceValue = result.altitudeObjectiveText;
        missionData.FindProperty("velocityObjectiveRoot").objectReferenceValue = result.velocityObjectiveRoot;
        missionData.FindProperty("velocityObjectiveText").objectReferenceValue = result.velocityObjectiveText;
        missionData.FindProperty("altitudeFill").objectReferenceValue = result.altitudeFill;
        missionData.FindProperty("velocityFill").objectReferenceValue = result.velocityFill;
        missionData.FindProperty("separationPrompt").objectReferenceValue = result.separationPrompt;
        missionData.FindProperty("separationButton").objectReferenceValue = result.separationButton;
        missionData.FindProperty("pitchWarning").objectReferenceValue = result.pitchWarning;
        missionData.FindProperty("countdownBigText").objectReferenceValue = result.countdownBigText;
        missionData.FindProperty("assistButton").objectReferenceValue = result.assistButton;
        missionData.FindProperty("assistButtonLabel").objectReferenceValue = result.assistButtonLabel;

        missionData.FindProperty("resultPanel").objectReferenceValue = result.resultPanel;
        missionData.FindProperty("resultTitle").objectReferenceValue = result.resultTitle;
        missionData.FindProperty("resultReason").objectReferenceValue = result.resultReason;
        missionData.FindProperty("resultStars").objectReferenceValue = result.resultStars;
        missionData.FindProperty("resultStats").objectReferenceValue = result.resultStats;
        missionData.FindProperty("resultObjective").objectReferenceValue = result.resultObjective;
        missionData.FindProperty("telemetryGraph").objectReferenceValue = result.telemetryGraph;
        missionData.FindProperty("restartButton").objectReferenceValue = result.restartButton;
        missionData.ApplyModifiedPropertiesWithoutUndo();

        HoldPitchButton leftHold = result.leftPitchButton.GetComponent<HoldPitchButton>();
        HoldPitchButton rightHold = result.rightPitchButton.GetComponent<HoldPitchButton>();

        SerializedObject leftHoldData = new SerializedObject(leftHold);
        leftHoldData.FindProperty("input").objectReferenceValue = prototypeInput;
        leftHoldData.FindProperty("isRightDirection").boolValue = false;
        leftHoldData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject rightHoldData = new SerializedObject(rightHold);
        rightHoldData.FindProperty("input").objectReferenceValue = prototypeInput;
        rightHoldData.FindProperty("isRightDirection").boolValue = true;
        rightHoldData.ApplyModifiedPropertiesWithoutUndo();

        return result;
    }

    private static void CreateEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() != null) return;

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        eventSystem.transform.SetAsFirstSibling();
    }

    private static void BuildTelemetry(Transform canvas, TMP_FontAsset font, HUDController hud, Result result)
    {
        GameObject panel = CreatePanel(
            canvas, "Telemetry Panel",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(32f, -30f), new Vector2(650f, 380f), PanelDark, false);

        CreateAccent(panel.transform, GuiHangXingUiTheme.WithAlpha(HudGold, 0.7f), 0.5f);

        result.stateText = CreateText(
            panel.transform, "State Text", "状态: 组装待发", font, 24f, HudGold,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -14f), new Vector2(590f, 32f), false);

        result.altitudeText = CreateText(
            panel.transform, "Altitude Text", "高度: 0.0 km", font, 38f, HudCyan,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -48f), new Vector2(590f, 46f), false);

        result.velocityText = CreateText(
            panel.transform, "Velocity Text", "水平速度: 0 m/s", font, 36f, HudCyan,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -92f), new Vector2(590f, 44f), false);

        result.verticalVelocityText = CreateText(
            panel.transform, "Vertical Velocity Text", "垂直速度: 0 m/s", font, 30f,
            GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -132f), new Vector2(590f, 38f), false);

        result.twrText = CreateText(
            panel.transform, "TWR Text", "推重比: 0.00", font, 30f, HudCyan,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -170f), new Vector2(590f, 40f), false);

        result.pitchText = CreateText(
            panel.transform, "Pitch Text", "俯仰: +0.0°  安全 ±30°", font, 25f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -206f), new Vector2(590f, 40f), false);

        result.fuelText = CreateText(
            panel.transform, "Fuel Text", "燃料: 100%", font, 30f, GuiHangXingUiTheme.InkDim,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -242f), new Vector2(590f, 40f), false);

        result.countdownText = CreateText(
            panel.transform, "Countdown Text", "倒计时: 10 s", font, 34f, Color.white,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(26f, -286f), new Vector2(590f, 48f), false);

        GameObject title = CreateText(
            canvas, "Mission Title", "桂航星 · 发射任务", font, 32f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.Top,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -28f), new Vector2(900f, 56f), false).gameObject;
        GuiHangXingUiTypography.Apply(title.GetComponent<TMP_Text>(), GuiHangXingUiTextRole.Heading);
        GuiHangXingUiTypography.Apply(result.stateText, GuiHangXingUiTextRole.Heading);
        GuiHangXingUiTypography.Apply(result.altitudeText, GuiHangXingUiTextRole.Numeric);
        GuiHangXingUiTypography.Apply(result.velocityText, GuiHangXingUiTextRole.Numeric);
        GuiHangXingUiTypography.Apply(result.verticalVelocityText, GuiHangXingUiTextRole.Numeric);
        GuiHangXingUiTypography.Apply(result.twrText, GuiHangXingUiTextRole.Numeric);
        GuiHangXingUiTypography.Apply(result.pitchText, GuiHangXingUiTextRole.Numeric);
        GuiHangXingUiTypography.Apply(result.fuelText, GuiHangXingUiTextRole.Numeric);
        GuiHangXingUiTypography.Apply(result.countdownText, GuiHangXingUiTextRole.Numeric);
        title.transform.SetAsFirstSibling();
    }

    private static void BuildObjectivesAndFlightControls(Transform canvas, TMP_FontAsset font, Result result)
    {
        GameObject flightUi = new GameObject("Flight UI", typeof(RectTransform));
        flightUi.transform.SetParent(canvas, false);
        RectTransform flightRect = flightUi.GetComponent<RectTransform>();
        flightRect.anchorMin = Vector2.zero;
        flightRect.anchorMax = Vector2.one;
        flightRect.offsetMin = Vector2.zero;
        flightRect.offsetMax = Vector2.zero;
        result.flightUi = flightUi;
        flightUi.SetActive(false);

        GameObject objectivePanel = CreatePanel(
            flightUi.transform, "Objective Panel",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-32f, -30f), new Vector2(560f, 240f), PanelDark, false);
        CreateAccent(objectivePanel.transform, HudGold, 0.15f);

        CreateText(
            objectivePanel.transform, "Objective Header", "任务目标", font, 26f, HudGold,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -14f), new Vector2(510f, 34f), false, GuiHangXingUiTextRole.Heading);

        result.altitudeObjectiveText = CreateText(
            objectivePanel.transform, "Altitude Objective", "高度目标  100 km", font, 22f,
            GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -54f), new Vector2(510f, 28f), false);

        result.altitudeFill = CreateProgressBar(
            objectivePanel.transform, "Altitude Progress",
            new Vector2(24f, -84f), new Vector2(512f, 16f),
            new Color(0.18f, 0.20f, 0.21f, 0.9f), HudCyan);

        // 速度目标单独成组，探空 / 卡门线关卡只有高度目标时可以整组隐藏。
        GameObject velocityGroup = new GameObject("Velocity Objective", typeof(RectTransform));
        velocityGroup.transform.SetParent(objectivePanel.transform, false);
        RectTransform velocityGroupRect = velocityGroup.GetComponent<RectTransform>();
        velocityGroupRect.anchorMin = new Vector2(0f, 1f);
        velocityGroupRect.anchorMax = new Vector2(0f, 1f);
        velocityGroupRect.pivot = new Vector2(0f, 1f);
        velocityGroupRect.anchoredPosition = Vector2.zero;
        velocityGroupRect.sizeDelta = new Vector2(560f, 110f);
        result.velocityObjectiveRoot = velocityGroup;

        result.velocityObjectiveText = CreateText(
            velocityGroup.transform, "Velocity Objective Label", "水平速度目标  7000 m/s", font, 22f,
            GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -112f), new Vector2(510f, 28f), false);

        result.velocityFill = CreateProgressBar(
            velocityGroup.transform, "Velocity Progress",
            new Vector2(24f, -142f), new Vector2(512f, 16f),
            new Color(0.18f, 0.20f, 0.21f, 0.9f), HudGold);

        CreateText(
            objectivePanel.transform, "Corridor Note", "安全走廊随高度放宽 · 重力转弯辅助默认开启", font, 17f,
            GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -184f), new Vector2(510f, 26f), false);

        // 俯仰警告条。
        GameObject warning = CreatePanel(
            flightUi.transform, "Pitch Warning",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 170f), new Vector2(740f, 58f),
            new Color(0.34f, 0.03f, 0.02f, 0.92f), false);
        result.pitchWarning = warning;
        warning.SetActive(false);
        CreateText(
            warning.transform, "Pitch Warning Text", "姿态警告：接近安全走廊边缘", font, 28f, HudRed,
            TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-20f, -8f), false);

        // 屏幕压杆按钮。
        result.leftPitchButton = CreateButton(
            flightUi.transform, "Turn Left Button", "左转", font, 30f,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(48f, 44f), new Vector2(176f, 112f), ButtonTeal);
        result.leftPitchButton.gameObject.AddComponent<HoldPitchButton>();

        result.rightPitchButton = CreateButton(
            flightUi.transform, "Turn Right Button", "右转", font, 30f,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-48f, 44f), new Vector2(176f, 112f), ButtonTeal);
        result.rightPitchButton.gameObject.AddComponent<HoldPitchButton>();

        // 分离提示和按钮，只有满足高度条件时才显示。
        GameObject separation = CreateButton(
            flightUi.transform, "Separation Prompt", "一级分离  [空格]", font, 29f,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 48f), new Vector2(420f, 86f), ButtonGold, true).gameObject;
        result.separationPrompt = separation;
        result.separationButton = separation.GetComponent<Button>();
        separation.SetActive(false);

        // 重力转弯辅助开关：默认自动；关闭后玩家可以手动压杆。
        result.assistButton = CreateButton(
            flightUi.transform, "Assist Button", "重力转弯: 自动", font, 21f,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-340f, 55f), new Vector2(260f, 62f),
            ButtonTeal);
        result.assistButtonLabel = result.assistButton.GetComponentInChildren<TextMeshProUGUI>();
    }

    private static void BuildStartScreen(Transform canvas, TMP_FontAsset font, Result result)
    {
        GameObject startPanel = CreatePanel(
            canvas, "Start Panel",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.035f, 0.045f, 0.055f, 0.32f), true);
        RectTransform full = startPanel.GetComponent<RectTransform>();
        full.offsetMin = Vector2.zero;
        full.offsetMax = Vector2.zero;
        result.startPanel = startPanel;

        Sprite scrim = GuiHangXingProceduralTextures.GetOrCreateScrimSprite(
            "UiProtoCinematicScrim",
            new Color(0.035f, 0.045f, 0.055f, 0.985f), 0.43f, 1.45f);
        CreateFullscreenImage(startPanel.transform, "Left Scrim", scrim);
        CreatePanel(startPanel.transform, "Letterbox Top",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 36f), GuiHangXingUiTheme.Bg, false);
        CreatePanel(startPanel.transform, "Letterbox Bottom",
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, 36f), GuiHangXingUiTheme.Bg, false);

        TMP_Text eyebrow = CreateText(
            startPanel.transform, "Production Eyebrow", "桂航星  /  飞行计划",
            font, 17f, HudGold, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(104f, -102f), new Vector2(650f, 30f), false, GuiHangXingUiTextRole.Heading);
        eyebrow.characterSpacing = 2f;

        TMP_Text bigTitle = CreateText(
            startPanel.transform, "Game Title", "桂航星", font, 112f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(96f, -156f), new Vector2(670f, 160f), false, GuiHangXingUiTextRole.Heading);
        bigTitle.characterSpacing = 4f;

        CreatePanel(startPanel.transform, "Title Rule",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(104f, -330f), new Vector2(330f, 1f), GuiHangXingUiTheme.WithAlpha(HudGold, 0.65f), false);
        CreateText(
            startPanel.transform, "Game Subtitle", "运载火箭发射模拟 · 任务组装",
            font, 27f, GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(104f, -355f), new Vector2(670f, 46f), false);
        CreateText(
            startPanel.transform, "Assembly Tagline", "从探空到入轨，规划你的下一次发射。",
            font, 18f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(104f, -410f), new Vector2(670f, 35f), false);

        CreateText(
            startPanel.transform, "Mission Section", "01  选择任务",
            font, 17f, HudGold, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(104f, -486f), new Vector2(650f, 30f), false, GuiHangXingUiTextRole.Heading);
        for (int i = 0; i < MissionCatalog.Count; i++)
        {
            Button missionButton = CreateButton(
                startPanel.transform, "Mission Button " + (i + 1), "任务 " + (i + 1), font, 23f,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(104f, -528f - i * 80f), new Vector2(650f, 68f), ButtonTeal);
            result.missionButtons[i] = missionButton;
            result.missionButtonLabels[i] = missionButton.GetComponentInChildren<TextMeshProUGUI>();
            AlignButtonLabel(result.missionButtonLabels[i]);
        }
        result.missionObjectiveText = CreateText(
            startPanel.transform, "Mission Objective", "任务目标", font, 19f,
            GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(104f, -864f), new Vector2(670f, 96f), true);
        result.missionObjectiveText.lineSpacing = 12f;

        // 右侧使用稳定的深色信息区，保留中间火箭视野。
        GameObject assemblyPanel = CreatePanel(
            startPanel.transform, "Assembly Panel",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-104f, -292f), new Vector2(620f, 674f), PanelDarker, false);
        CreatePanel(assemblyPanel.transform, "Assembly Top Rule",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 1f), GuiHangXingUiTheme.WithAlpha(HudGold, 0.55f), false);
        CreateText(
            assemblyPanel.transform, "Assembly Section", "02  配置火箭",
            font, 21f, GuiHangXingUiTheme.Ink, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -26f), new Vector2(550f, 36f), false, GuiHangXingUiTextRole.Heading);
        result.boosterButton = CreateButton(
            assemblyPanel.transform, "Booster Button", "助推器: 2 个", font, 22f,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -88f), new Vector2(560f, 64f), ButtonTeal);
        result.boosterButtonLabel = result.boosterButton.GetComponentInChildren<TextMeshProUGUI>();
        AlignButtonLabel(result.boosterButtonLabel);
        result.fuelButton = CreateButton(
            assemblyPanel.transform, "Fuel Button", "燃料装载: 100%", font, 22f,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -168f), new Vector2(560f, 64f), ButtonTeal);
        result.fuelButtonLabel = result.fuelButton.GetComponentInChildren<TextMeshProUGUI>();
        AlignButtonLabel(result.fuelButtonLabel);
        result.upperStageButton = CreateButton(
            assemblyPanel.transform, "Upper Stage Button", "上面级: 标准上面级", font, 22f,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -248f), new Vector2(560f, 64f), ButtonTeal);
        result.upperStageButtonLabel = result.upperStageButton.GetComponentInChildren<TextMeshProUGUI>();
        AlignButtonLabel(result.upperStageButtonLabel);
        result.assemblyStatsText = CreateText(
            assemblyPanel.transform, "Assembly Stats", "", font, 19f,
            GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -340f), new Vector2(560f, 98f), true);
        result.assemblyStatsText.lineSpacing = 14f;
        result.assemblyWarningText = CreateText(
            assemblyPanel.transform, "Assembly Warning", "", font, 18f,
            GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -454f), new Vector2(560f, 56f), true);
        result.launchButton = CreateButton(
            assemblyPanel.transform, "Launch Button", "开始倒计时", font, 28f,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(30f, 30f), new Vector2(560f, 82f), ButtonGold, true);
        TextMeshProUGUI launchLabel = result.launchButton.GetComponentInChildren<TextMeshProUGUI>();
        AlignButtonLabel(launchLabel);
        launchLabel.rectTransform.offsetMax = new Vector2(-155f, 0f);
        CreateText(
            result.launchButton.transform, "Launch Key Hint", "ENTER  →",
            font, 16f, GuiHangXingUiTheme.Bg, TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-22f, 0f), new Vector2(125f, 28f), false, GuiHangXingUiTextRole.Keycap);
        CreateText(
            startPanel.transform, "Control Hint", "A/D 压杆 · SPACE 分离 · ESC 返回菜单",
            font, 16f, GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.BottomLeft,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(104f, 60f), new Vector2(870f, 28f), false);
    }

    private static void AlignButtonLabel(TMP_Text label)
    {
        if (label == null) return;
        label.alignment = TextAlignmentOptions.Left;
        label.rectTransform.offsetMin = new Vector2(26f, 0f);
        label.rectTransform.offsetMax = new Vector2(-26f, 0f);
        label.characterSpacing = 0f;
    }

    private static void CreateFullscreenImage(Transform parent, string name, Sprite sprite)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.color = Color.white;
        image.raycastTarget = false;
        image.preserveAspect = false;
    }
    private static void BuildCountdown(Transform canvas, TMP_FontAsset font, Result result)
    {
        result.countdownBigText = CreateText(
            canvas, "Big Countdown", "T - 10", font, 108f, HudGold,
            TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 120f), new Vector2(900f, 190f), false);
        GuiHangXingUiTypography.Apply(result.countdownBigText, GuiHangXingUiTextRole.Numeric);
        result.countdownBigText.gameObject.SetActive(false);
    }

    private static void BuildResultScreen(Transform canvas, TMP_FontAsset font, Result result)
    {
        GameObject resultPanel = CreatePanel(
            canvas, "Result Panel",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.035f, 0.045f, 0.055f, 0.92f), true);
        RectTransform full = resultPanel.GetComponent<RectTransform>();
        full.offsetMin = Vector2.zero;
        full.offsetMax = Vector2.zero;
        result.resultPanel = resultPanel;
        resultPanel.SetActive(false);

        GameObject card = CreatePanel(
            resultPanel.transform, "Result Card",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1712f, 860f), Color.clear, false);
        CreateText(
            card.transform, "Debrief Eyebrow", "飞行档案  /  任务复盘", font, 18f, HudGold,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -12f), new Vector2(620f, 32f), false, GuiHangXingUiTextRole.Heading);
        result.resultTitle = CreateText(
            card.transform, "Result Title", "任务结束", font, 59f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(-4f, -82f), new Vector2(650f, 170f), true, GuiHangXingUiTextRole.Heading);
        result.resultStars = CreateText(
            card.transform, "Result Stars", "☆☆☆", font, 39f, HudGold,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -268f), new Vector2(520f, 60f), false);
        result.resultReason = CreateText(
            card.transform, "Result Reason", "任务未完成。", font, 24f,
            GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -352f), new Vector2(575f, 130f), true);
        result.resultReason.lineSpacing = 10f;
        result.resultStats = CreateText(
            card.transform, "Result Stats", "", font, 23f,
            GuiHangXingUiTheme.InkDim, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -506f), new Vector2(610f, 145f), true);
        result.resultStats.lineSpacing = 12f;

        CreateText(
            card.transform, "Telemetry Title", "飞行遥测", font, 21f, GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(710f, -116f), new Vector2(320f, 36f), false, GuiHangXingUiTextRole.Heading);
        CreateText(
            card.transform, "Telemetry Legend", "— 高度", font, 17f, GuiHangXingUiTheme.Ice,
            TextAlignmentOptions.TopRight,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(1390f, -121f), new Vector2(120f, 28f), false);
        CreateText(
            card.transform, "Telemetry Legend Speed", "— 水平速度", font, 17f, HudGold,
            TextAlignmentOptions.TopRight,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(1530f, -121f), new Vector2(180f, 28f), false);
        GameObject graphBackground = CreatePanel(
            card.transform, "Telemetry Graph Background",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(710f, -168f), new Vector2(1000f, 370f),
            new Color(0.055f, 0.07f, 0.08f, 0.98f), false);
        GameObject graphObject = new GameObject("Telemetry Graph", typeof(RectTransform), typeof(TelemetryGraphic));
        graphObject.transform.SetParent(graphBackground.transform, false);
        RectTransform graphRect = graphObject.GetComponent<RectTransform>();
        graphRect.anchorMin = Vector2.zero;
        graphRect.anchorMax = Vector2.one;
        graphRect.offsetMin = new Vector2(10f, 10f);
        graphRect.offsetMax = new Vector2(-10f, -10f);
        result.telemetryGraph = graphObject.GetComponent<TelemetryGraphic>();
        result.resultObjective = CreateText(
            card.transform, "Result Objective", "任务目标", font, 22f,
            GuiHangXingUiTheme.InkFaint, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(710f, -576f), new Vector2(1000f, 90f), true);
        result.restartButton = CreateButton(
            card.transform, "Restart Button", "返回组装", font, 26f,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(0f, 24f), new Vector2(350f, 82f), ButtonGold, true);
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

    private static TextMeshProUGUI CreateText(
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
        bool allowWrapping,
        GuiHangXingUiTextRole role = GuiHangXingUiTextRole.Body)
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
        GuiHangXingUiTypography.Apply(text, role);
        text.fontSize = fontSize;
        text.text = content;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableWordWrapping = allowWrapping;
        // 使用 Overflow 而不是 Ellipsis：紧凑的 HUD 行高略小于 Noto 字体的行高时，
        // Ellipsis 会把整行吞掉；Overflow 更稳定，文本仍被 RectTransform 限制布局。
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
        Color baseColor,
        bool primary = false)
    {
        GameObject buttonObject = CreatePanel(
            parent, objectName, anchorMin, anchorMax, pivot, anchoredPosition, size,
            primary ? GuiHangXingUiTheme.Gold : baseColor, true);
        Button button = buttonObject.AddComponent<Button>();
        Image image = buttonObject.GetComponent<Image>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.96f, 0.86f, 1f);
        colors.pressedColor = new Color(0.76f, 0.74f, 0.68f, 1f);
        colors.selectedColor = new Color(1f, 0.96f, 0.86f, 1f);
        colors.disabledColor = new Color(0.48f, 0.48f, 0.45f, 0.55f);
        colors.fadeDuration = 0.12f;
        button.colors = colors;

        Color borderColor = GuiHangXingUiTheme.WithAlpha(
            primary ? GuiHangXingUiTheme.Gold : GuiHangXingUiTheme.Ink, primary ? 0.9f : 0.22f);
        CreatePanel(buttonObject.transform, "Border Top",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 1f), borderColor, false);
        CreatePanel(buttonObject.transform, "Border Bottom",
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(0f, 1f), borderColor, false);
        CreatePanel(buttonObject.transform, "Border Left",
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(1f, 0f), borderColor, false);
        CreatePanel(buttonObject.transform, "Border Right",
            new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
            Vector2.zero, new Vector2(1f, 0f), borderColor, false);
        CreateText(
            buttonObject.transform, "Label", label, font, fontSize,
            primary ? GuiHangXingUiTheme.Bg : GuiHangXingUiTheme.Ink,
            TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-24f, 0f), false, GuiHangXingUiTextRole.Heading);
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

    private static void ApplyFontToAllTexts(Transform root, TMP_FontAsset font)
    {
        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i].font == null)
            {
                texts[i].font = font;
            }
            EditorUtility.SetDirty(texts[i]);
        }

        Debug.Log("GuiHangXing: 原型 UI 字体角色已保留，已检查文本数 = " + texts.Length);
    }

    private static void PrewarmFont(TMP_FontAsset font)
    {
        if (font == null) return;

        const string characters =
            "桂航星运载火箭发射模拟任务目标高度速度秒推重比燃料俯仰安全走廊内开始倒计时飞行提示" +
            "使用或屏幕左右按钮控制尽量保持竖直角超过会飞出一级分离越过后按空格点击" +
            "状态组装待发上升段级间入轨成功失败距离重新任务结束及原因到达进入预定轨道" +
            "推重比不足燃料耗尽时仍未达到条件未能起飞超出终止请尝试姿态警告接近边缘键盘回车" +
            "速度目标高度目标任务未完成请重新尝试轨道窗口水平垂直" +
            "选择配置助推器燃料装载上面级标准增强起飞质量燃烧时间载荷当前无效开始发射自动手动" +
            "探空卡门线首次载荷入轨穿越近太空遥测复盘用时剩余最高点最大返回评估星级" +
            "探空火箭跨卡门线入轨成功载荷入轨成功推荐点击选项切换建议自行取舍配置有效" +
            "任务组装重力转弯辅助关闭后玩家压杆飞行遥测曲线☆☆★";

        font.TryAddCharacters(characters, out string missing);
        if (!string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning("GuiHangXing: 中文字体缺少以下字符，将依赖运行时动态生成：" + missing);
        }

        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
    }
}

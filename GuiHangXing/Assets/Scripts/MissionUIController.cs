using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 任务界面与交互：
/// - 开始界面：选择关卡、助推器数量、燃料装载、上面级，查看实时 TWR/质量/燃料；
/// - 飞行界面：高度/速度目标、分离提示、重力转弯辅助、屏幕压杆；
/// - 结算界面：星级、任务统计和飞行遥测曲线。
///
/// 所有动态文字只在按钮点击或状态切换时更新；飞行中只有进度条和遥测采样，
/// 不产生每帧字符串分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class MissionUIController : MonoBehaviour
{
    [Header("逻辑引用")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private RocketController rocket;
    [SerializeField] private RocketBoosterVisuals boosterVisuals;

    [Header("开始 / 组装界面")]
    [SerializeField] private GameObject startPanel;
    [SerializeField] private Button launchButton;
    [SerializeField] private Button[] missionButtons = new Button[MissionCatalog.Count];
    [SerializeField] private TMP_Text[] missionButtonLabels = new TMP_Text[MissionCatalog.Count];
    [SerializeField] private TMP_Text missionObjectiveText;
    [SerializeField] private Button boosterButton;
    [SerializeField] private TMP_Text boosterButtonLabel;
    [SerializeField] private Button fuelButton;
    [SerializeField] private TMP_Text fuelButtonLabel;
    [SerializeField] private Button upperStageButton;
    [SerializeField] private TMP_Text upperStageButtonLabel;
    [SerializeField] private TMP_Text assemblyStatsText;
    [SerializeField] private TMP_Text assemblyWarningText;

    [Header("飞行界面")]
    [SerializeField] private GameObject flightUi;
    [SerializeField] private TMP_Text altitudeObjectiveText;
    [SerializeField] private GameObject velocityObjectiveRoot;
    [SerializeField] private TMP_Text velocityObjectiveText;
    [SerializeField] private Image altitudeFill;
    [SerializeField] private Image velocityFill;
    [SerializeField] private GameObject separationPrompt;
    [SerializeField] private Button separationButton;
    [SerializeField] private GameObject pitchWarning;
    [SerializeField] private TMP_Text countdownBigText;
    [SerializeField] private Button assistButton;
    [SerializeField] private TMP_Text assistButtonLabel;

    [Header("结算界面")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text resultReason;
    [SerializeField] private TMP_Text resultStars;
    [SerializeField] private TMP_Text resultStats;
    [SerializeField] private TMP_Text resultObjective;
    [SerializeField] private TelemetryGraphic telemetryGraph;
    [SerializeField] private Button restartButton;

    [Header("刷新")]
    [SerializeField] private float progressRefreshInterval = 0.1f;
    [SerializeField] private float telemetrySampleInterval = 0.25f;
    [SerializeField] private float pitchWarningAngle = 24f;

    private int selectedMissionIndex = 0;
    private int boosterCount = 2;
    private int fuelPercent = 100;
    private int upperStageIndex;
    private bool assistEnabled = true;

    private float refreshTimer;
    private float telemetryTimer;
    private bool separationPromptVisible;
    private bool pitchWarningVisible;
    private bool subscribed;
    private bool telemetryFinalized;

    private void Awake()
    {
        if (launchButton != null) launchButton.onClick.AddListener(HandleLaunchClicked);
        if (separationButton != null) separationButton.onClick.AddListener(HandleSeparationClicked);
        if (restartButton != null) restartButton.onClick.AddListener(HandleRestartClicked);
        if (assistButton != null) assistButton.onClick.AddListener(HandleAssistClicked);
        if (boosterButton != null) boosterButton.onClick.AddListener(HandleBoosterClicked);
        if (fuelButton != null) fuelButton.onClick.AddListener(HandleFuelClicked);
        if (upperStageButton != null) upperStageButton.onClick.AddListener(HandleUpperStageClicked);

        int missionButtonCount = missionButtons != null ? missionButtons.Length : 0;
        for (int i = 0; i < missionButtonCount; i++)
        {
            int captured = i;
            if (missionButtons[i] != null)
            {
                missionButtons[i].onClick.AddListener(delegate { HandleMissionClicked(captured); });
            }
        }
    }

    private void OnEnable()
    {
        if (gameManager == null) return;

        gameManager.OnStateChanged += HandleStateChanged;
        gameManager.OnCountdownChanged += HandleCountdownChanged;
        subscribed = true;
    }

    private void OnDisable()
    {
        if (!subscribed || gameManager == null) return;

        gameManager.OnStateChanged -= HandleStateChanged;
        gameManager.OnCountdownChanged -= HandleCountdownChanged;
        subscribed = false;
    }

    private void Start()
    {
        Time.timeScale = 1f;

        if (gameManager == null || rocket == null)
        {
            Debug.LogError("MissionUIController: 缺少 GameManager 或 RocketController 引用。");
            enabled = false;
            return;
        }

        selectedMissionIndex = Mathf.Clamp(selectedMissionIndex, 0, MissionCatalog.Count - 1);
        SelectMission(selectedMissionIndex, true);
        rocket.SetGravityTurnAssist(assistEnabled);
        UpdateAssistButtonLabel();
        ApplyState(gameManager.CurrentState);
        UpdateProgressBars();
    }

    private void Update()
    {
        if (gameManager == null || rocket == null) return;

        // 键盘回车走和发射按钮同一条装配/任务配置路径，避免绕过关卡参数。
        if (gameManager.CurrentState == GameManager.GameState.Assembly && Input.GetKeyDown(KeyCode.Return))
        {
            HandleLaunchClicked();
            return;
        }

        GameManager.GameState state = gameManager.CurrentState;
        bool inFlight = state == GameManager.GameState.Ascent || state == GameManager.GameState.Separation;

        bool showSeparation = inFlight && rocket.CanSeparate && !rocket.HasSeparated;
        if (showSeparation != separationPromptVisible)
        {
            separationPromptVisible = showSeparation;
            if (separationPrompt != null) separationPrompt.SetActive(showSeparation);
        }

        // 动态安全走廊会随高度放宽；警告在接近走廊边缘时出现。
        float warningAngle = Mathf.Min(pitchWarningAngle, gameManager.CurrentSafePitchAngle - 4f);
        bool showPitchWarning = inFlight && Mathf.Abs(rocket.PitchAngle) >= warningAngle;
        if (showPitchWarning != pitchWarningVisible)
        {
            pitchWarningVisible = showPitchWarning;
            if (pitchWarning != null) pitchWarning.SetActive(showPitchWarning);
        }

        if (inFlight)
        {
            SampleTelemetry(Time.deltaTime);
        }

        if (!inFlight) return;

        refreshTimer += Time.deltaTime;
        if (refreshTimer < progressRefreshInterval) return;
        refreshTimer = 0f;
        UpdateProgressBars();
    }

    // ------------------------------------------------------------
    // 关卡 / 组装
    // ------------------------------------------------------------

    private void HandleMissionClicked(int missionIndex)
    {
        if (gameManager == null || gameManager.CurrentState != GameManager.GameState.Assembly) return;
        SelectMission(missionIndex, true);
    }

    private void SelectMission(int missionIndex, bool applyRecommendedConfig)
    {
        selectedMissionIndex = Mathf.Clamp(missionIndex, 0, MissionCatalog.Count - 1);
        MissionDefinition mission = MissionCatalog.Get(selectedMissionIndex);

        if (applyRecommendedConfig)
        {
            boosterCount = mission.RecommendedBoosters;
            fuelPercent = mission.RecommendedFuelPercent;
            upperStageIndex = mission.RecommendedUpperStage;
            ApplyAssembly();
        }
        else
        {
            ApplyAssembly();
        }

        UpdateMissionLabels();
        UpdateMissionBrief();
        UpdateProgressTargets();
    }

    private void ApplyAssembly()
    {
        MissionDefinition mission = MissionCatalog.Get(selectedMissionIndex);
        RocketSpecs specs = RocketAssembly.Calculate(boosterCount, fuelPercent, upperStageIndex, mission.PayloadMass);

        if (rocket != null)
        {
            rocket.ApplyLaunchConfiguration(
                specs.TotalMass,
                specs.FuelMass,
                specs.Thrust,
                specs.BurnRate,
                specs.BoosterMass,
                specs.PostSeparationThrustScale);
        }

        if (boosterVisuals != null)
        {
            boosterVisuals.SetBoosterCount(boosterCount);
        }

        UpdateAssemblyLabels(specs);
    }

    private void UpdateAssemblyLabels(RocketSpecs specs)
    {
        if (boosterButtonLabel != null)
        {
            boosterButtonLabel.text = "助推器: " + RocketAssembly.BoosterLabel(boosterCount);
        }
        if (fuelButtonLabel != null)
        {
            fuelButtonLabel.text = "燃料装载: " + fuelPercent + "%";
        }
        if (upperStageButtonLabel != null)
        {
            upperStageButtonLabel.text = "上面级: " + RocketAssembly.UpperStageLabel(upperStageIndex);
        }

        if (assemblyStatsText != null)
        {
            assemblyStatsText.text = string.Format(
                "推重比 {0:F2}   起飞质量 {1:F1} t   燃料 {2:F1} t\n" +
                "燃烧时间 {3:F0} s   助推器 {4} 台   载荷 {5:F0} kg",
                specs.ThrustToWeightRatio,
                specs.TotalMass / 1000f,
                specs.FuelMass / 1000f,
                specs.BurnDuration,
                specs.BoosterCount,
                MissionCatalog.Get(selectedMissionIndex).PayloadMass);
        }

        if (assemblyWarningText != null)
        {
            if (!specs.IsValid)
            {
                assemblyWarningText.text = "配置无效：推重比不足 1.2，火箭无法起飞。";
                assemblyWarningText.color = new Color(1f, 0.32f, 0.24f);
            }
            else
            {
                assemblyWarningText.text = "当前配置有效。点击“开始倒计时”发射。";
                assemblyWarningText.color = new Color(0.5f, 0.85f, 0.75f);
            }
        }
    }

    private void UpdateMissionLabels()
    {
        if (missionButtons == null || missionButtonLabels == null) return;

        for (int i = 0; i < missionButtons.Length && i < missionButtonLabels.Length; i++)
        {
            MissionDefinition mission = MissionCatalog.Get(i);
            int best = MissionCatalog.GetBestStars(i);
            if (missionButtonLabels[i] != null)
            {
                missionButtonLabels[i].text = (i + 1) + " " + mission.Title + "  " + MissionCatalog.StarString(best);
            }

            if (missionButtons[i] != null)
            {
                Image image = missionButtons[i].targetGraphic as Image;
                if (image != null)
                {
                    image.color = i == selectedMissionIndex
                        ? new Color(0.941f, 0.722f, 0.376f, 0.16f)
                        : new Color(0.02f, 0.05f, 0.07f, 0.18f);
                }
            }
        }
    }

    private void UpdateMissionBrief()
    {
        if (missionObjectiveText == null) return;

        MissionDefinition mission = MissionCatalog.Get(selectedMissionIndex);
        string recommended =
            RocketAssembly.BoosterLabel(mission.RecommendedBoosters) + " / " +
            mission.RecommendedFuelPercent + "% 燃料 / " +
            RocketAssembly.UpperStageLabel(mission.RecommendedUpperStage);

        missionObjectiveText.text =
            mission.Objective + "\n推荐配置：" + recommended + "。";
    }

    private void UpdateProgressTargets()
    {
        MissionDefinition mission = MissionCatalog.Get(selectedMissionIndex);

        if (altitudeObjectiveText != null)
        {
            altitudeObjectiveText.text = "高度目标  " + FormatAltitude(mission.TargetAltitude);
        }

        if (velocityObjectiveRoot != null)
        {
            velocityObjectiveRoot.SetActive(mission.RequiresHorizontalVelocity);
        }

        if (velocityObjectiveText != null && mission.RequiresHorizontalVelocity)
        {
            velocityObjectiveText.text = "水平速度目标  " + mission.TargetHorizontalVelocity.ToString("F0") + " m/s";
        }
    }

    private void HandleBoosterClicked()
    {
        if (gameManager == null || gameManager.CurrentState != GameManager.GameState.Assembly) return;

        int index = 0;
        for (int i = 0; i < RocketAssembly.BoosterOptions.Length; i++)
        {
            if (RocketAssembly.BoosterOptions[i] == boosterCount) index = i;
        }
        index = (index + 1) % RocketAssembly.BoosterOptions.Length;
        boosterCount = RocketAssembly.BoosterOptions[index];
        ApplyAssembly();
    }

    private void HandleFuelClicked()
    {
        if (gameManager == null || gameManager.CurrentState != GameManager.GameState.Assembly) return;

        int index = 0;
        for (int i = 0; i < RocketAssembly.FuelOptions.Length; i++)
        {
            if (RocketAssembly.FuelOptions[i] == fuelPercent) index = i;
        }
        index = (index + 1) % RocketAssembly.FuelOptions.Length;
        fuelPercent = RocketAssembly.FuelOptions[index];
        ApplyAssembly();
    }

    private void HandleUpperStageClicked()
    {
        if (gameManager == null || gameManager.CurrentState != GameManager.GameState.Assembly) return;

        upperStageIndex = (upperStageIndex + 1) % RocketAssembly.UpperStageOptionCount;
        ApplyAssembly();
    }

    private void HandleLaunchClicked()
    {
        if (gameManager == null || rocket == null) return;
        if (gameManager.CurrentState != GameManager.GameState.Assembly) return;

        MissionDefinition mission = MissionCatalog.Get(selectedMissionIndex);
        RocketSpecs specs = RocketAssembly.Calculate(boosterCount, fuelPercent, upperStageIndex, mission.PayloadMass);
        if (!specs.IsValid)
        {
            if (assemblyWarningText != null)
            {
                assemblyWarningText.text = "配置无效：推重比不足 1.2，火箭无法起飞。";
                assemblyWarningText.color = new Color(1f, 0.32f, 0.24f);
            }
            return;
        }

        ApplyAssembly();
        gameManager.ConfigureMission(selectedMissionIndex);
        rocket.SetGravityTurnAssist(assistEnabled);
        UpdateAssistButtonLabel();

        if (telemetryGraph != null) telemetryGraph.Clear();
        telemetryTimer = 0f;
        telemetryFinalized = false;

        gameManager.StartCountdown();
    }

    // ------------------------------------------------------------
    // 飞行 / 结果
    // ------------------------------------------------------------

    private void HandleAssistClicked()
    {
        if (rocket == null) return;

        assistEnabled = !assistEnabled;
        rocket.SetGravityTurnAssist(assistEnabled);
        UpdateAssistButtonLabel();
    }

    private void UpdateAssistButtonLabel()
    {
        if (assistButtonLabel != null)
        {
            assistButtonLabel.text = assistEnabled ? "重力转弯: 自动" : "重力转弯: 手动";
        }
    }

    private void HandleSeparationClicked()
    {
        if (rocket != null) rocket.SeparateStage();
    }

    private void HandleRestartClicked()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void HandleStateChanged(GameManager.GameState state)
    {
        ApplyState(state);
    }

    private void ApplyState(GameManager.GameState state)
    {
        bool showStart = state == GameManager.GameState.Assembly;
        bool showFlight = state == GameManager.GameState.Countdown ||
                          state == GameManager.GameState.Ascent ||
                          state == GameManager.GameState.Separation;
        bool showResult = state == GameManager.GameState.Orbit || state == GameManager.GameState.Failed;

        if (startPanel != null) startPanel.SetActive(showStart);
        if (flightUi != null) flightUi.SetActive(showFlight);
        if (resultPanel != null) resultPanel.SetActive(showResult);

        if (showStart)
        {
            UpdateMissionLabels();
            UpdateMissionBrief();
            UpdateProgressTargets();
        }

        if (separationPrompt != null) separationPrompt.SetActive(false);
        separationPromptVisible = false;

        if (pitchWarning != null) pitchWarning.SetActive(false);
        pitchWarningVisible = false;

        if (countdownBigText != null)
        {
            countdownBigText.gameObject.SetActive(state == GameManager.GameState.Countdown);
        }

        if (state == GameManager.GameState.Orbit || state == GameManager.GameState.Failed)
        {
            ShowResult(state == GameManager.GameState.Orbit);
            Time.timeScale = 0f;
        }
        else
        {
            Time.timeScale = 1f;
        }
    }

    private void ShowResult(bool success)
    {
        if (gameManager == null) return;

        int missionIndex = Mathf.Clamp(gameManager.CurrentMissionIndex, 0, MissionCatalog.Count - 1);
        MissionDefinition mission = MissionCatalog.Get(missionIndex);

        if (resultTitle != null)
        {
            resultTitle.text = success ? mission.SuccessTitle : "任务失败";
        }

        int stars = 0;
        if (success)
        {
            stars = 1;
            if (rocket != null && rocket.FuelRatio >= 0.10f) stars++;
            if (gameManager.MissionElapsed <= mission.ReferenceTime) stars++;
            stars = Mathf.Clamp(stars, 1, 3);
            MissionCatalog.SaveBestStars(missionIndex, stars);
        }

        if (resultStars != null)
        {
            resultStars.text = MissionCatalog.StarString(stars);
        }

        if (resultReason != null)
        {
            if (success)
            {
                resultReason.text = mission.SuccessReason;
            }
            else
            {
                switch (gameManager.CurrentFailureReason)
                {
                    case GameManager.FailureReason.IgnitionFailed:
                        resultReason.text = "推重比不足或燃料不足，火箭未能起飞。";
                        break;
                    case GameManager.FailureReason.OutOfCorridor:
                        resultReason.text = "俯仰角超出安全走廊，任务终止。";
                        break;
                    case GameManager.FailureReason.FuelExhausted:
                        resultReason.text = "燃料耗尽时仍未达到任务目标。";
                        break;
                    default:
                        resultReason.text = "任务未完成，请重新尝试。";
                        break;
                }
            }
        }

        if (resultStats != null && rocket != null)
        {
            resultStats.text = string.Format(
                "用时 {0:F1} s    剩余燃料 {1:F0}%\n" +
                "最高点 {2:F1} km    最大水平速度 {3:F0} m/s",
                gameManager.MissionElapsed,
                rocket.FuelRatio * 100f,
                gameManager.MaxAltitude / 1000f,
                gameManager.MaxHorizontalVelocity);
        }

        if (resultObjective != null)
        {
            resultObjective.text = "任务目标：" + FormatMissionTarget(mission);
        }

        FinalizeTelemetry();
    }

    private static string FormatMissionTarget(MissionDefinition mission)
    {
        string altitude = FormatAltitude(mission.TargetAltitude);
        if (!mission.RequiresHorizontalVelocity) return altitude + " 高度";
        return altitude + " / 水平速度 " + mission.TargetHorizontalVelocity.ToString("F0") + " m/s";
    }

    private static string FormatAltitude(float altitudeMeters)
    {
        if (altitudeMeters >= 1000f) return (altitudeMeters / 1000f).ToString("F0") + " km";
        return altitudeMeters.ToString("F0") + " m";
    }

    private void HandleCountdownChanged(int seconds)
    {
        if (countdownBigText == null || gameManager == null) return;
        if (gameManager.CurrentState != GameManager.GameState.Countdown) return;

        countdownBigText.text = "T - " + seconds.ToString();
    }

    private void UpdateProgressBars()
    {
        if (gameManager == null || rocket == null) return;

        if (altitudeFill != null)
        {
            altitudeFill.fillAmount = Mathf.Clamp01(rocket.Altitude / gameManager.TargetAltitude);
        }

        if (velocityFill != null && gameManager.RequiresHorizontalVelocity)
        {
            velocityFill.fillAmount = Mathf.Clamp01(rocket.HorizontalVelocity / gameManager.TargetVelocity);
        }
    }

    private void SampleTelemetry(float dt)
    {
        if (telemetryGraph == null || telemetryFinalized) return;

        telemetryTimer += dt;
        if (telemetryTimer < telemetrySampleInterval) return;

        telemetryTimer = 0f;
        telemetryGraph.AddSample(rocket.Altitude, rocket.HorizontalVelocity);
    }

    private void FinalizeTelemetry()
    {
        if (telemetryGraph == null) return;
        if (!telemetryFinalized && rocket != null)
        {
            telemetryGraph.AddSample(rocket.Altitude, rocket.HorizontalVelocity);
            telemetryFinalized = true;
        }
        telemetryGraph.gameObject.SetActive(true);
        telemetryGraph.Commit();
    }
}

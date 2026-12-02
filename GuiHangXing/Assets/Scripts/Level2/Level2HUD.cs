using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 第二关 HUD：任务简报、倒计时、目标进度、动压/油门/分级提示与结算界面。
///
/// 数据来源：LaunchLevelManager 每 0.1 秒广播的 HudData（struct，不产生临时对象）。
/// 左侧高度/速度/推重比/Δv/电池由 TelemetryHUD 负责，这里只负责第二关玩法信息，
/// 因此两套 HUD 不会重复抢同一块文本。
///
/// WebGL 优化：
///   - 所有数字使用 char[] + TMP_Text.SetCharArray 写入，不在刷新路径拼接字符串；
///   - 只在 0.1 秒的 Telemetry 回调里刷新，不挂 Update；
///   - 提示文本只在内容变化时更新。
/// </summary>
[DisallowMultipleComponent]
public sealed class Level2HUD : MonoBehaviour
{
    private const string EntrySceneName = "GuiHangXingEntry";
    private const float TargetAltitude = 70000f;
    private const float TargetHorizontalSpeed = 2000f;
    private const int BufferSize = 96;

    [Header("核心引用")]
    [SerializeField] private LaunchLevelManager level;
    [SerializeField] private LaunchRocketController rocket;
    [SerializeField] private StagingSystem staging;
    [SerializeField] private SASController sas;
    [SerializeField] private KspPhysics physics;

    [Header("简报 / 倒计时")]
    [SerializeField] private GameObject briefingPanel;
    [SerializeField] private TMP_Text briefingTitleText;
    [SerializeField] private TMP_Text briefingDvText;
    [SerializeField] private TMP_Text briefingTwrText;
    [SerializeField] private GameObject countdownRoot;
    [SerializeField] private TMP_Text countdownText;

    [Header("飞行 HUD")]
    [SerializeField] private GameObject flightPanel;
    [SerializeField] private TMP_Text objectiveText;
    [SerializeField] private TMP_Text pressureText;
    [SerializeField] private TMP_Text throttleText;
    [SerializeField] private TMP_Text stageText;
    [SerializeField] private TMP_Text sasText;
    [SerializeField] private TMP_Text hintText;
    [SerializeField] private TMP_Text warningText;
    [SerializeField] private TMP_Text flightTimeText;
    [SerializeField] private TMP_Text pitchText;
    [SerializeField] private Image altitudeFill;
    [SerializeField] private Image horizontalFill;

    [Header("结算")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text resultTitleCn;
    [SerializeField] private TMP_Text resultReason;
    [SerializeField] private TMP_Text resultStats;
    [SerializeField] private TMP_Text resultTimeValue;
    [SerializeField] private TMP_Text resultAltitudeValue;
    [SerializeField] private TMP_Text resultSpeedValue;
    [SerializeField] private TMP_Text resultPressureValue;
    [SerializeField] private TMP_Text resultSeal;
    [SerializeField] private GameObject resultWarningTag;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button backButton;
    [SerializeField] private Level2TelemetryChart chart;
    [SerializeField] private CanvasGroup chartGroup;
    [SerializeField] private GameObject telemetryPanel;
    [SerializeField] private GameObject controlBar;

    [Header("操作按钮")]
    [SerializeField] private Button separationButton;
    [SerializeField] private Button sasButton;
    [SerializeField] private TMP_Text sasButtonLabel;

    // ---------------- 零 GC 文本缓冲 ----------------

    private readonly char[] briefingDvBuffer = new char[BufferSize];
    private readonly char[] briefingTwrBuffer = new char[BufferSize];
    private readonly char[] countdownBuffer = new char[BufferSize];
    private readonly char[] pressureBuffer = new char[BufferSize];
    private readonly char[] throttleBuffer = new char[BufferSize];
    private readonly char[] stageBuffer = new char[BufferSize];
    private readonly char[] sasBuffer = new char[BufferSize];
    private readonly char[] hintBuffer = new char[BufferSize];
    private readonly char[] warningBuffer = new char[BufferSize];
    private readonly char[] timeBuffer = new char[BufferSize];
    private readonly char[] pitchBuffer = new char[BufferSize];
    private readonly char[] resultStatsBuffer = new char[BufferSize * 2];

    // ---------------- 运行时缓存 ----------------

    private LaunchLevelManager.HudData lastData;
    private float maxAltitude;
    private float maxSpeed;
    private float maxPressure;
    private int lastSasMode = -1;
    private bool hasHint;
    private bool hasWarning;
    private float displayedAltitudeFill;
    private float displayedHorizontalFill;

    // 结算曲线采样（0.4 秒一个点，最多约 5 分钟飞行）。
    private readonly List<float> sampleAltitude = new List<float>(768);
    private readonly List<float> sampleSpeed = new List<float>(768);
    private float lastSampleTime = -1f;
    private Coroutine resultRoutine;

    private void Awake()
    {
        if (retryButton != null) retryButton.onClick.AddListener(HandleRetryClicked);
        if (backButton != null) backButton.onClick.AddListener(HandleBackClicked);
        if (separationButton != null) separationButton.onClick.AddListener(HandleSeparationClicked);
        if (sasButton != null) sasButton.onClick.AddListener(HandleSasClicked);
    }

    private void OnEnable()
    {
        if (level != null)
        {
            level.OnTelemetryUpdated += HandleTelemetry;
            level.OnStateChanged += HandleStateChanged;
            level.OnLevelSucceeded += HandleLevelSucceeded;
            level.OnLevelFailed += HandleLevelFailed;
        }

        if (staging != null)
        {
            staging.OnFairingJettisoned += HandleFairingJettisoned;
        }
    }

    private void OnDisable()
    {
        if (level != null)
        {
            level.OnTelemetryUpdated -= HandleTelemetry;
            level.OnStateChanged -= HandleStateChanged;
            level.OnLevelSucceeded -= HandleLevelSucceeded;
            level.OnLevelFailed -= HandleLevelFailed;
        }

        if (staging != null)
        {
            staging.OnFairingJettisoned -= HandleFairingJettisoned;
        }
    }

    private void Start()
    {
        RefreshBriefing();

        if (resultPanel != null) resultPanel.SetActive(false);
        if (flightPanel != null) flightPanel.SetActive(false);
        if (controlBar != null) controlBar.SetActive(false);
        if (warningText != null) warningText.gameObject.SetActive(false);
        if (hintText != null) hintText.gameObject.SetActive(false);

        RefreshSasLabel(true);
        RefreshStageLabel();
    }

    // ---------------- 简报 ----------------

    private void RefreshBriefing()
    {
        if (physics == null) return;

        float totalDv = physics.TotalDeltaV;
        int dvInt = Mathf.RoundToInt(totalDv);

        int p = 0;
        p = Append(p, briefingDvBuffer, "");
        p = AppendInt(p, briefingDvBuffer, dvInt);

        Commit(briefingDvText, briefingDvBuffer, p);

        float twr = 0f;
        KspPhysics.StageSpec firstStage = physics.GetStage(0);
        if (firstStage != null && physics.Mass > 0.001f)
        {
            twr = firstStage.thrust / (physics.Mass * physics.Gravity);
        }

        p = 0;
        p = Append(p, briefingTwrBuffer, "");
        p = AppendFloat(p, briefingTwrBuffer, twr, 2);
        Commit(briefingTwrText, briefingTwrBuffer, p);
    }

    // ---------------- 遥测 ----------------

    private void HandleTelemetry(LaunchLevelManager.HudData data)
    {
        lastData = data;
        RecordSample(data);

        if (data.Altitude > maxAltitude) maxAltitude = data.Altitude;
        if (data.FlightTime > 0f)
        {
            float speed = Mathf.Sqrt(
                data.HorizontalSpeed * data.HorizontalSpeed +
                data.VerticalSpeed * data.VerticalSpeed);
            if (speed > maxSpeed) maxSpeed = speed;
        }
        if (data.DynamicPressure > maxPressure) maxPressure = data.DynamicPressure;

        if (countdownText != null && data.State == LaunchLevelManager.LaunchState.Countdown)
        {
            int seconds = Mathf.CeilToInt(data.CountdownRemaining);
            if (seconds < 0) seconds = 0;

            int p = 0;
            p = Append(p, countdownBuffer, "T-");
            p = AppendInt(p, countdownBuffer, seconds);
            Commit(countdownText, countdownBuffer, p);
        }

        if (altitudeFill != null)
        {
            displayedAltitudeFill = Mathf.Lerp(
                displayedAltitudeFill,
                Mathf.Clamp01(data.Altitude / TargetAltitude),
                0.32f);
            altitudeFill.fillAmount = displayedAltitudeFill;
        }
        if (horizontalFill != null)
        {
            displayedHorizontalFill = Mathf.Lerp(
                displayedHorizontalFill,
                Mathf.Clamp01(data.HorizontalSpeed / TargetHorizontalSpeed),
                0.32f);
            horizontalFill.fillAmount = displayedHorizontalFill;
        }

        // 动压 kPa（保留一位小数）。
        if (pressureText != null)
        {
            int p = 0;
            p = Append(p, pressureBuffer, "动压 ");
            p = AppendFloat(p, pressureBuffer, data.DynamicPressure / 1000f, 1);
            p = Append(p, pressureBuffer, " kPa");
            Commit(pressureText, pressureBuffer, p);
        }

        if (throttleText != null && physics != null)
        {
            int p = 0;
            p = Append(p, throttleBuffer, "油门 ");
            p = AppendInt(p, throttleBuffer, Mathf.RoundToInt(physics.Throttle * 100f));
            p = Append(p, throttleBuffer, "%");
            Commit(throttleText, throttleBuffer, p);
        }

        if (flightTimeText != null)
        {
            int p = 0;
            p = Append(p, timeBuffer, "T+ ");
            p = AppendTime(p, timeBuffer, data.FlightTime);
            Commit(flightTimeText, timeBuffer, p);
        }

        if (pitchText != null && rocket != null)
        {
            int p = 0;
            p = Append(p, pitchBuffer, "俯仰 ");
            p = AppendFloat(p, pitchBuffer, rocket.PitchAngle, 1);
            p = Append(p, pitchBuffer, "°");
            Commit(pitchText, pitchBuffer, p);
        }

        RefreshStageLabel();
        RefreshSasLabel(false);
        RefreshHint(data);
        RefreshWarning(data);
    }

    private void RefreshHint(LaunchLevelManager.HudData data)
    {
        if (hintText == null) return;

        string hint = null;

        if (data.MaxQExceeded)
        {
            hint = "动压超限：把油门降到 70% 以下";
        }
        else if (data.State == LaunchLevelManager.LaunchState.Ascending)
        {
            if (data.RecommendedPitchMax > 0)
            {
                hint = "重力转弯窗口：A/D 压杆，建议 10°~30°";
            }
            else if (data.CurrentStage == StagingSystem.StageCore && data.FairingAttached &&
                     data.Altitude > 50000f)
            {
                hint = "已过 50 km：按空格（或“分离”按钮）抛整流罩";
            }
            else if (data.CurrentStage == StagingSystem.StageCore && data.Altitude > 50000f)
            {
                hint = "再按一次空格：抛芯一级，进入载荷级";
            }
            else if (data.CurrentStage == StagingSystem.StageBoosters && data.Altitude > 50000f)
            {
                hint = "按空格（或“分离”按钮）分离助推器";
            }
            else if (data.Altitude > 2000f && data.Altitude < 9000f)
            {
                hint = "火箭已离塔：提前收油门，准备通过 Max Q";
            }
        }

        if (hint == null)
        {
            if (hasHint)
            {
                hasHint = false;
                hintText.gameObject.SetActive(false);
            }
            return;
        }

        int p = 0;
        for (int i = 0; i < hint.Length && p < hintBuffer.Length; i++)
        {
            hintBuffer[p++] = hint[i];
        }
        Commit(hintText, hintBuffer, p);

        if (!hasHint)
        {
            hasHint = true;
            hintText.gameObject.SetActive(true);
        }
    }

    private void RefreshWarning(LaunchLevelManager.HudData data)
    {
        if (warningText == null) return;

        bool show = data.MaxQExceeded &&
                    (data.State == LaunchLevelManager.LaunchState.Ascending ||
                     data.State == LaunchLevelManager.LaunchState.Countdown);

        if (!show)
        {
            if (hasWarning)
            {
                hasWarning = false;
                warningText.gameObject.SetActive(false);
            }
            return;
        }

        int p = 0;
        p = Append(p, warningBuffer, "警告：动压 ");
        p = AppendFloat(p, warningBuffer, data.DynamicPressure / 1000f, 1);
        p = Append(p, warningBuffer, " kPa 超限，立即收油门！");
        Commit(warningText, warningBuffer, p);

        if (!hasWarning)
        {
            hasWarning = true;
            warningText.gameObject.SetActive(true);
        }
    }

    private void RefreshStageLabel()
    {
        if (stageText == null || physics == null) return;

        int total = physics.StageCount;
        int active = physics.ActiveStageIndex;

        int p = 0;
        p = Append(p, stageBuffer, "分级 ");
        p = AppendInt(p, stageBuffer, active + 1);
        p = Append(p, stageBuffer, "/");
        p = AppendInt(p, stageBuffer, total);

        if (staging != null && physics.ActiveStageIndex >= StagingSystem.StageCore)
        {
            p = Append(p, stageBuffer, staging.FairingAttached ? " · 整流罩在" : " · 整流罩已抛");
        }

        Commit(stageText, stageBuffer, p);
    }

    private void RefreshSasLabel(bool force)
    {
        if (sasButtonLabel == null || sas == null) return;

        int mode = (int)sas.CurrentMode;
        if (!force && mode == lastSasMode) return;
        lastSasMode = mode;

        int p = 0;
        p = Append(p, sasBuffer, "SAS:");
        p = Append(p, sasBuffer, sas.GetModeLabel());
        Commit(sasButtonLabel, sasBuffer, p);
    }

    // ---------------- 状态 / 结算 ----------------

    private void HandleStateChanged(LaunchLevelManager.LaunchState state)
    {
        MenuBackButton menuBack = GetComponent<MenuBackButton>();
        bool showingResult = state == LaunchLevelManager.LaunchState.Success ||
                             state == LaunchLevelManager.LaunchState.Failed;
        if (menuBack != null) menuBack.SetVisible(!showingResult);
        switch (state)
        {
            case LaunchLevelManager.LaunchState.Countdown:
                if (briefingPanel != null) briefingPanel.SetActive(true);
                if (countdownRoot != null) countdownRoot.SetActive(true);
                if (flightPanel != null) flightPanel.SetActive(false);
                if (telemetryPanel != null) telemetryPanel.SetActive(true);
                if (controlBar != null) controlBar.SetActive(false);
                if (resultPanel != null) resultPanel.SetActive(false);
                ClearSamples();
                break;

            case LaunchLevelManager.LaunchState.Ascending:
                if (briefingPanel != null) briefingPanel.SetActive(false);
                if (countdownRoot != null) countdownRoot.SetActive(false);
                if (flightPanel != null) flightPanel.SetActive(true);
                if (telemetryPanel != null) telemetryPanel.SetActive(true);
                if (controlBar != null) controlBar.SetActive(true);
                if (resultPanel != null) resultPanel.SetActive(false);
                break;

            case LaunchLevelManager.LaunchState.Success:
            case LaunchLevelManager.LaunchState.Failed:
                if (countdownRoot != null) countdownRoot.SetActive(false);
                // 结算时收起飞行 HUD，让环绕镜头和结算面板成为画面主体。
                if (flightPanel != null) flightPanel.SetActive(false);
                if (telemetryPanel != null) telemetryPanel.SetActive(false);
                if (controlBar != null) controlBar.SetActive(false);
                break;
        }
    }

    private void HandleLevelSucceeded()
    {
        ShowResult(true, "已到达 70 km 且水平速度超过 2000 m/s");
    }

    private void HandleLevelFailed(string reason)
    {
        ShowResult(false, reason);
    }

    private void HandleFairingJettisoned()
    {
        RefreshStageLabel();
    }

    private void ShowResult(bool success, string reason)
    {
        MenuBackButton menuBack = GetComponent<MenuBackButton>();
        if (menuBack != null) menuBack.SetVisible(false);
        if (resultPanel != null) resultPanel.SetActive(true);
        if (briefingPanel != null) briefingPanel.SetActive(false);
        if (countdownRoot != null) countdownRoot.SetActive(false);

        if (resultTitle != null)
        {
            resultTitle.text = success ? "发射成功" : "发射失败";
            resultTitle.color = new Color(0.953f, 0.937f, 0.898f);
        }

        if (resultTitleCn != null)
        {
            resultTitleCn.text = success ? "SUCCESS" : "FAILURE";
            resultTitleCn.color = success
                ? new Color(0.843f, 0.718f, 0.478f)
                : new Color(1f, 0.36f, 0.28f);
        }

        if (resultWarningTag != null) resultWarningTag.SetActive(false);


        if (resultReason != null)
        {
            resultReason.text = reason;
        }

        if (chart != null) chart.SetData(sampleAltitude, sampleSpeed);
        if (chartGroup != null) chartGroup.alpha = 0f;
        if (resultRoutine != null) StopCoroutine(resultRoutine);
        resultRoutine = StartCoroutine(AnimateResult());
    }

    private void RecordSample(LaunchLevelManager.HudData data)
    {
        if (data.State != LaunchLevelManager.LaunchState.Ascending &&
            data.State != LaunchLevelManager.LaunchState.Success &&
            data.State != LaunchLevelManager.LaunchState.Failed)
        {
            return;
        }

        if (sampleAltitude.Count > 0 && data.FlightTime - lastSampleTime < 0.4f) return;

        lastSampleTime = data.FlightTime;
        sampleAltitude.Add(data.Altitude);
        float speed = Mathf.Sqrt(
            data.HorizontalSpeed * data.HorizontalSpeed +
            data.VerticalSpeed * data.VerticalSpeed);
        sampleSpeed.Add(speed);

        if (sampleAltitude.Count > 768)
        {
            sampleAltitude.RemoveAt(0);
            sampleSpeed.RemoveAt(0);
        }
    }

    private void ClearSamples()
    {
        sampleAltitude.Clear();
        sampleSpeed.Clear();
        lastSampleTime = -1f;
        maxAltitude = 0f;
        maxSpeed = 0f;
        maxPressure = 0f;
    }

    private IEnumerator AnimateResult()
    {
        const float duration = 1.0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - (1f - t) * (1f - t);
            BuildResultStats(
                lastData.FlightTime * eased,
                maxAltitude * eased,
                maxSpeed * eased,
                maxPressure * eased);
            if (chartGroup != null) chartGroup.alpha = eased;
            yield return null;
        }

        BuildResultStats(lastData.FlightTime, maxAltitude, maxSpeed, maxPressure);
        if (chartGroup != null) chartGroup.alpha = 1f;
        resultRoutine = null;
    }

    private void BuildResultStats(float time, float altitude, float speed, float pressure)
    {
        if (resultTimeValue == null && resultAltitudeValue == null &&
            resultSpeedValue == null && resultPressureValue == null)
        {
            return;
        }

        if (resultTimeValue != null)
        {
            int p = AppendFloat(0, resultStatsBuffer, time, 1);
            Commit(resultTimeValue, resultStatsBuffer, p);
        }

        if (resultAltitudeValue != null)
        {
            int p = AppendFloat(0, resultStatsBuffer, altitude / 1000f, 2);
            Commit(resultAltitudeValue, resultStatsBuffer, p);
        }

        if (resultSpeedValue != null)
        {
            int p = AppendInt(0, resultStatsBuffer, Mathf.RoundToInt(speed));
            Commit(resultSpeedValue, resultStatsBuffer, p);
        }

        if (resultPressureValue != null)
        {
            int p = AppendFloat(0, resultStatsBuffer, pressure / 1000f, 1);
            Commit(resultPressureValue, resultStatsBuffer, p);
        }
    }

    // ---------------- 按钮 ----------------

    private void HandleRetryClicked()
    {
        PlayClick();
        SceneTransition.ReloadCurrent();
    }

    private void HandleBackClicked()
    {
        PlayClick();
        SceneTransition.Load(EntrySceneName);
    }

    private void HandleSeparationClicked()
    {
        PlayClick();
        if (staging != null) staging.ActivateNextStage();
    }

    private void HandleSasClicked()
    {
        PlayClick();
        if (sas != null) sas.CycleMode();
    }

    private static void PlayClick()
    {
        GameAudio audio = GameAudio.Instance;
        if (audio != null) audio.PlayClick();
    }

    // ---------------- 零 GC 格式化 ----------------

    private static int Append(int pos, char[] buffer, string text)
    {
        if (text == null) return pos;
        for (int i = 0; i < text.Length && pos < buffer.Length; i++)
        {
            buffer[pos++] = text[i];
        }
        return pos;
    }

    private static int AppendInt(int pos, char[] buffer, int value)
    {
        if (value < 0)
        {
            if (pos < buffer.Length) buffer[pos++] = '-';
            value = -value;
        }

        if (value == 0)
        {
            if (pos < buffer.Length) buffer[pos++] = '0';
            return pos;
        }

        int start = pos;
        while (value > 0 && pos < buffer.Length)
        {
            buffer[pos++] = (char)('0' + (value % 10));
            value /= 10;
        }

        int end = pos - 1;
        while (start < end)
        {
            char temp = buffer[start];
            buffer[start] = buffer[end];
            buffer[end] = temp;
            start++;
            end--;
        }

        return pos;
    }

    /// <summary>写入定点小数（保留 decimals 位），例如 3.25。</summary>
    private static int AppendFloat(int pos, char[] buffer, float value, int decimals)
    {
        if (value < 0f)
        {
            if (pos < buffer.Length) buffer[pos++] = '-';
            value = -value;
        }

        int scale = 1;
        for (int i = 0; i < decimals; i++) scale *= 10;

        int scaled = Mathf.RoundToInt(value * scale);
        int integerPart = scaled / scale;
        int fractionPart = scaled % scale;

        pos = AppendInt(pos, buffer, integerPart);

        if (decimals > 0)
        {
            if (pos < buffer.Length) buffer[pos++] = '.';
            int divisor = scale / 10;
            for (int i = 0; i < decimals; i++)
            {
                int digit = (fractionPart / divisor) % 10;
                if (pos < buffer.Length) buffer[pos++] = (char)('0' + digit);
                divisor /= 10;
            }
        }

        return pos;
    }

    /// <summary>写入 mm:ss.d 形式的飞行时间。</summary>
    private static int AppendTime(int pos, char[] buffer, float seconds)
    {
        if (seconds < 0f) seconds = 0f;

        int totalSec = Mathf.FloorToInt(seconds);
        int minutes = totalSec / 60;
        int secs = totalSec % 60;
        int tenths = Mathf.Clamp(Mathf.FloorToInt((seconds - totalSec) * 10f), 0, 9);

        if (minutes < 10) pos = AppendInt(pos, buffer, 0);
        pos = AppendInt(pos, buffer, minutes);
        if (pos < buffer.Length) buffer[pos++] = ':';
        if (secs < 10) pos = AppendInt(pos, buffer, 0);
        pos = AppendInt(pos, buffer, secs);
        if (pos < buffer.Length) buffer[pos++] = '.';
        pos = AppendInt(pos, buffer, tenths);

        return pos;
    }

    private static void Commit(TMP_Text label, char[] buffer, int length)
    {
        if (label == null) return;
        label.SetCharArray(buffer, 0, Mathf.Min(length, buffer.Length));
    }
}

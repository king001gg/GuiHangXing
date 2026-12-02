using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// U2 新版飞行 HUD 数据层：左侧主脊（超大高度 + 微表格）与右侧状态列。
/// 只做显示，不参与物理；10Hz 刷新，char[] 写入避免持续分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class Level2DashboardHUD : MonoBehaviour
{
    private const int BufferSize = 64;

    [Header("引用")]
    [SerializeField] private LaunchLevelManager level;
    [SerializeField] private KspPhysics physics;
    [SerializeField] private SASController sas;
    [SerializeField] private LaunchRocketController rocket;

    [Header("左侧主脊")]
    [SerializeField] private TMP_Text altitudeValue;
    [SerializeField] private UiNumberRoller altitudeRoller;
    [SerializeField] private RectTransform altitudeRect;
    [SerializeField] private TMP_Text speedValue;
    [SerializeField] private TMP_Text timeValue;
    [SerializeField] private TMP_Text throttleValue;
    [SerializeField] private TMP_Text stageValue;
    [SerializeField] private TMP_Text deltaVValue;
    [SerializeField] private TMP_Text batteryValue;

    [Header("右侧状态")]
    [SerializeField] private TMP_Text maxQValue;
    [SerializeField] private TMP_Text stateThrottleValue;
    [SerializeField] private TMP_Text stateStageValue;
    [SerializeField] private TMP_Text stateSasValue;

    [Header("顶部")]
    [SerializeField] private TMP_Text topClock;
    [SerializeField] private GameObject warningGroup;
    [SerializeField] private TMP_Text warningText;
    [SerializeField] private Graphic warningBar;

    private readonly char[] buffer = new char[BufferSize];
    private readonly char[] altBuffer = new char[BufferSize];
    private float timer;
    private int lastAltitudeTenths = -1;
    private float punch;
    private bool warningVisible;

    private void Update()
    {
        if (physics == null) return;

        timer += Time.deltaTime;
        if (timer >= 0.1f)
        {
            timer = 0f;
            Refresh();
        }

        if (punch > 0.001f)
        {
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 6f);
            if (altitudeRect != null) altitudeRect.localScale = Vector3.one * (1f + punch * 0.045f);
        }
    }

    private void Refresh()
    {
        float altitudeKm = physics.Altitude / 1000f;
        int tenths = Mathf.Max(0, Mathf.FloorToInt(altitudeKm * 10f));
        if (tenths != lastAltitudeTenths)
        {
            lastAltitudeTenths = tenths;
            punch = 1f;
        }

        if (altitudeRoller != null)
        {
            int integer = tenths / 10;
            int decimalDigit = tenths % 10;
            int p = 0;
            p = WriteInt(p, altBuffer, integer);
            p = Write(p, altBuffer, ".");
            p = WriteDigit(p, altBuffer, decimalDigit);
            altitudeRoller.SetText(new string(altBuffer, 0, p));
        }
        else if (altitudeValue != null)
        {
            int integer = tenths / 10;
            int decimalDigit = tenths % 10;
            int p = 0;
            p = WriteInt(p, altBuffer, integer);
            p = Write(p, altBuffer, ".");
            p = WriteDigit(p, altBuffer, decimalDigit);
            Commit(altitudeValue, altBuffer, p);
        }

        if (speedValue != null)
        {
            int p = WriteInt(0, buffer, Mathf.RoundToInt(physics.Speed));
            p = Write(p, buffer, " M/S");
            Commit(speedValue, buffer, p);
        }

        float flightTime = level != null ? level.FlightTime : 0f;
        int minutes = Mathf.FloorToInt(flightTime / 60f);
        float seconds = flightTime - minutes * 60f;
        if (timeValue != null)
        {
            int p = WriteTime(0, buffer, minutes, seconds);
            Commit(timeValue, buffer, p);
        }
        if (topClock != null)
        {
            int p = Write(0, buffer, "T+ ");
            p = WriteTime(p, buffer, minutes, seconds);
            Commit(topClock, buffer, p);
        }

        int throttlePercent = Mathf.RoundToInt(physics.Throttle * 100f);
        if (throttleValue != null)
        {
            int p = WriteInt(0, buffer, throttlePercent);
            p = Write(p, buffer, "%");
            Commit(throttleValue, buffer, p);
        }
        if (stateThrottleValue != null)
        {
            int p = WriteInt(0, buffer, throttlePercent);
            p = Write(p, buffer, "%");
            Commit(stateThrottleValue, buffer, p);
        }

        int stageCount = physics.StageCount;
        int stageIndex = physics.ActiveStageIndex + 1;
        if (stageValue != null)
        {
            int p = WriteTwoDigits(0, buffer, stageIndex);
            p = Write(p, buffer, " / ");
            p = WriteTwoDigits(p, buffer, stageCount);
            Commit(stageValue, buffer, p);
        }
        if (stateStageValue != null)
        {
            int p = WriteTwoDigits(0, buffer, stageIndex);
            p = Write(p, buffer, " / ");
            p = WriteTwoDigits(p, buffer, stageCount);
            Commit(stateStageValue, buffer, p);
        }

        if (deltaVValue != null)
        {
            int p = WriteInt(0, buffer, Mathf.Max(0, Mathf.RoundToInt(physics.CurrentStageDeltaVRemaining)));
            p = Write(p, buffer, " M/S");
            Commit(deltaVValue, buffer, p);
        }

        if (batteryValue != null && sas != null)
        {
            int p = WriteInt(0, buffer, Mathf.Clamp(Mathf.RoundToInt(sas.Battery01 * 100f), 0, 100));
            p = Write(p, buffer, "%");
            Commit(batteryValue, buffer, p);
        }

        // Max Q 与警告
        int qInt = Mathf.RoundToInt(physics.DynamicPressure / 100f);
        int qWhole = qInt / 10;
        int qFrac = qInt % 10;
        if (maxQValue != null)
        {
            int p = WriteInt(0, buffer, qWhole);
            p = Write(p, buffer, ".");
            p = WriteDigit(p, buffer, qFrac);
            p = Write(p, buffer, " KPA");
            Commit(maxQValue, buffer, p);
        }

        bool showWarning = rocket != null && rocket.IsMaxQExceeded;
        if (warningGroup != null && showWarning != warningVisible)
        {
            warningVisible = showWarning;
            warningGroup.SetActive(showWarning);
        }
        if (showWarning && warningText != null)
        {
            int p = Write(0, buffer, "最大动压  ");
            p = WriteInt(p, buffer, qWhole);
            p = Write(p, buffer, ".");
            p = WriteDigit(p, buffer, qFrac);
            p = Write(p, buffer, " kPa · 请收油门");
            Commit(warningText, buffer, p);
        }
        if (warningBar != null)
        {
            float blink = 0.65f + 0.35f * Mathf.Sin(Time.time * 7f);
            warningBar.color = new Color(0.94f, 0.39f, 0.30f, 0.55f + 0.45f * blink);
        }

        if (stateSasValue != null && sas != null)
        {
            string mode = sas.GetModeLabel();
            int p = Write(0, buffer, mode);
            Commit(stateSasValue, buffer, p);
        }
    }

    private static int Write(int pos, char[] target, string text)
    {
        for (int i = 0; i < text.Length && pos < target.Length; i++) target[pos++] = text[i];
        return pos;
    }

    private static int WriteInt(int pos, char[] target, int value)
    {
        if (value < 0) { if (pos < target.Length) target[pos++] = '-'; value = -value; }
        int start = pos;
        do
        {
            if (pos < target.Length) target[pos++] = (char)('0' + value % 10);
            value /= 10;
        } while (value > 0);

        int end = pos - 1;
        while (start < end)
        {
            char tmp = target[start]; target[start] = target[end]; target[end] = tmp;
            start++; end--;
        }
        return pos;
    }

    private static int WriteDigit(int pos, char[] target, int digit)
    {
        if (pos < target.Length) target[pos++] = (char)('0' + Mathf.Clamp(digit, 0, 9));
        return pos;
    }

    private static int WriteTwoDigits(int pos, char[] target, int value)
    {
        if (pos < target.Length) target[pos++] = (char)('0' + Mathf.Clamp(value / 10, 0, 9));
        if (pos < target.Length) target[pos++] = (char)('0' + Mathf.Clamp(value % 10, 0, 9));
        return pos;
    }

    private static int WriteTime(int pos, char[] target, int minutes, float seconds)
    {
        if (pos < target.Length) target[pos++] = (char)('0' + Mathf.Clamp(minutes / 10, 0, 9));
        if (pos < target.Length) target[pos++] = (char)('0' + Mathf.Clamp(minutes % 10, 0, 9));
        if (pos < target.Length) target[pos++] = ':';
        int secInt = Mathf.Clamp(Mathf.FloorToInt(seconds), 0, 59);
        if (pos < target.Length) target[pos++] = (char)('0' + secInt / 10);
        if (pos < target.Length) target[pos++] = (char)('0' + secInt % 10);
        if (pos < target.Length) target[pos++] = '.';
        int tenth = Mathf.Clamp(Mathf.FloorToInt((seconds - secInt) * 10f), 0, 9);
        if (pos < target.Length) target[pos++] = (char)('0' + tenth);
        return pos;
    }

    private static void Commit(TMP_Text label, char[] target, int length)
    {
        if (label == null) return;
        label.SetCharArray(target, 0, Mathf.Min(length, target.Length));
    }
}

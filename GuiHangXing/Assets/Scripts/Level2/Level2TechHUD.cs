using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// P2 科技感 HUD 元素（A 电影感为主 + 少量 B）：
///   - 左右两侧高度 / 速度刻度带（7 行窗口，中间行高亮）；
///   - 底部俯仰梯（-30° ~ +90°）与指针；
///   - 事件流日志（点火、Max Q、分离、抛罩、成绩）。
/// 所有数字用 char[] + TMP_SetCharArray 写入，10Hz 刷新，不产生持续托管分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class Level2TechHUD : MonoBehaviour
{
    private const int BufferSize = 32;

    [Header("引用")]
    [SerializeField] private LaunchLevelManager level;
    [SerializeField] private KspPhysics physics;
    [SerializeField] private LaunchRocketController rocket;
    [SerializeField] private StagingSystem staging;

    [Header("高度刻度带（中间行 = 当前高度）")]
    [SerializeField] private TMP_Text[] altitudeLabels = new TMP_Text[7];
    [SerializeField] private float altitudeStepKm = 10f;

    [Header("速度刻度带")]
    [SerializeField] private TMP_Text[] speedLabels = new TMP_Text[7];
    [SerializeField] private float speedStep = 500f;

    [Header("俯仰梯")]
    [SerializeField] private RectTransform pitchPointer;
    [SerializeField] private TMP_Text pitchValueText;
    [SerializeField] private float ladderUsableWidth = 660f;
    [SerializeField] private float pitchMin = -30f;
    [SerializeField] private float pitchMax = 90f;

    [Header("事件流")]
    [SerializeField] private TMP_Text[] eventLines = new TMP_Text[5];
    [SerializeField] private float eventLifetime = 14f;

    [Header("结算时隐藏的 HUD 根节点")]
    [SerializeField] private GameObject[] resultHiddenRoots;

    private readonly List<string> eventTexts = new List<string>(8);
    private readonly List<float> eventAges = new List<float>(8);

    private char[][] altitudeBuffers;
    private char[][] speedBuffers;
    private readonly char[] pitchBuffer = new char[BufferSize];
    private readonly char[] timeBuffer = new char[BufferSize];
    private Vector2 pitchPointerBase;

    private float hudTimer;
    private bool maxQExceeded;
    private bool inGravityWindow;
    private bool subscribed;

    private void Awake()
    {
        altitudeBuffers = CreateBuffers(altitudeLabels);
        speedBuffers = CreateBuffers(speedLabels);
        if (pitchPointer != null) pitchPointerBase = pitchPointer.anchoredPosition;
    }

    private static char[][] CreateBuffers(TMP_Text[] labels)
    {
        int count = labels != null ? labels.Length : 0;
        char[][] buffers = new char[count][];
        for (int i = 0; i < count; i++) buffers[i] = new char[BufferSize];
        return buffers;
    }

    private void OnEnable()
    {
        if (level != null) level.OnStateChanged += HandleStateChanged;
        if (staging != null)
        {
            staging.OnStageChanged += HandleStageChanged;
            staging.OnFairingJettisoned += HandleFairingJettisoned;
        }
        subscribed = true;
    }

    private void OnDisable()
    {
        if (!subscribed) return;
        if (level != null) level.OnStateChanged -= HandleStateChanged;
        if (staging != null)
        {
            staging.OnStageChanged -= HandleStageChanged;
            staging.OnFairingJettisoned -= HandleFairingJettisoned;
        }
        subscribed = false;
    }

    private void Start()
    {
        RefreshTapes();
        RefreshPitch();
        PushEvent("倒计时开始");

        // 倒计时阶段不显示刻度带/俯仰条/时间轴，进入上升段后再出现。
        if (level != null && level.CurrentState == LaunchLevelManager.LaunchState.Countdown)
        {
            SetResultHidden(true);
        }
    }

    private void Update()
    {
        if (physics == null) return;

        hudTimer += Time.deltaTime;
        if (hudTimer < 0.1f) return;
        hudTimer = 0f;

        RefreshTapes();
        RefreshPitch();
        RefreshWarnings();
        RefreshEventAges();
    }

    // ---------------- 刻度带 ----------------

    private void RefreshTapes()
    {
        float centerKm = physics.Altitude / 1000f;
        int center = (altitudeLabels != null ? altitudeLabels.Length : 0) / 2;

        for (int i = 0; altitudeLabels != null && i < altitudeLabels.Length; i++)
        {
            float value = centerKm + (center - i) * altitudeStepKm;
            int rounded = Mathf.Max(0, Mathf.RoundToInt(value));

            int p = 0;
            p = WriteInt(p, altitudeBuffers[i], rounded);

            Commit(altitudeLabels[i], altitudeBuffers[i], p);
        }

        center = (speedLabels != null ? speedLabels.Length : 0) / 2;
        for (int i = 0; speedLabels != null && i < speedLabels.Length; i++)
        {
            float value = physics.Speed + (center - i) * speedStep;
            int rounded = Mathf.Max(0, Mathf.RoundToInt(value));

            int p = 0;
            p = WriteInt(p, speedBuffers[i], rounded);

            Commit(speedLabels[i], speedBuffers[i], p);
        }
    }

    // ---------------- 俯仰梯 ----------------

    private void RefreshPitch()
    {
        if (pitchPointer == null) return;

        float pitch = rocket != null ? rocket.PitchAngle : physics.PitchAngle;
        float t = Mathf.InverseLerp(pitchMin, pitchMax, pitch);
        Vector2 position = pitchPointerBase;
        position.x = (t - 0.5f) * ladderUsableWidth;
        pitchPointer.anchoredPosition = position;

        if (pitchValueText != null)
        {
            int p = 0;
            p = Write(p, pitchBuffer, "俯仰 ");
            p = WriteInt(p, pitchBuffer, Mathf.RoundToInt(pitch));
            p = Write(p, pitchBuffer, "°");
            Commit(pitchValueText, pitchBuffer, p);
        }
    }

    // ---------------- 事件流 ----------------

    private void RefreshWarnings()
    {
        if (rocket == null) return;

        bool exceed = rocket.IsMaxQExceeded;
        if (exceed && !maxQExceeded) PushEvent("警告 · Max Q 超限");
        if (!exceed && maxQExceeded) PushEvent("已通过 Max Q");
        maxQExceeded = exceed;

        bool inWindow = rocket.IsInGravityTurnWindow;
        if (inWindow && !inGravityWindow) PushEvent("进入重力转弯窗口");
        inGravityWindow = inWindow;
    }

    private void HandleStateChanged(LaunchLevelManager.LaunchState state)
    {
        switch (state)
        {
            case LaunchLevelManager.LaunchState.Countdown:
                SetResultHidden(true);
                break;
            case LaunchLevelManager.LaunchState.Ascending:
                PushEvent("点火升空");
                SetResultHidden(false);
                break;
            case LaunchLevelManager.LaunchState.Success:
                PushEvent("任务成功 · 入轨");
                SetResultHidden(true);
                break;
            case LaunchLevelManager.LaunchState.Failed:
                PushEvent("任务失败");
                SetResultHidden(true);
                break;
        }
    }

    private void SetResultHidden(bool hidden)
    {
        if (resultHiddenRoots == null) return;
        for (int i = 0; i < resultHiddenRoots.Length; i++)
        {
            if (resultHiddenRoots[i] != null) resultHiddenRoots[i].SetActive(!hidden);
        }
    }

    private void HandleStageChanged(int newStage)
    {
        if (newStage == 1) PushEvent("助推器分离");
        else if (newStage == 2) PushEvent("芯一级分离");
    }

    private void HandleFairingJettisoned()
    {
        PushEvent("抛整流罩");
    }

    private void PushEvent(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        string timestamp = FormatTimestamp();
        eventTexts.Insert(0, timestamp + "  " + text);
        eventAges.Insert(0, 0f);

        while (eventTexts.Count > (eventLines != null ? eventLines.Length : 5))
        {
            eventTexts.RemoveAt(eventTexts.Count - 1);
            eventAges.RemoveAt(eventAges.Count - 1);
        }

        RefreshEventAges();
    }

    private string FormatTimestamp()
    {
        if (level == null) return "T+0s";

        int p = 0;
        if (level.CurrentState == LaunchLevelManager.LaunchState.Countdown)
        {
            p = Write(p, timeBuffer, "T-");
            p = WriteInt(p, timeBuffer, Mathf.CeilToInt(level.CountdownRemaining));
        }
        else
        {
            p = Write(p, timeBuffer, "T+");
            p = WriteInt(p, timeBuffer, Mathf.FloorToInt(level.FlightTime));
        }
        p = Write(p, timeBuffer, "s");
        return new string(timeBuffer, 0, p);
    }

    private void RefreshEventAges()
    {
        if (eventLines == null) return;

        for (int i = 0; i < eventLines.Length; i++)
        {
            if (eventLines[i] == null) continue;

            if (i >= eventTexts.Count)
            {
                if (eventLines[i].text.Length > 0) eventLines[i].text = string.Empty;
                continue;
            }

            eventAges[i] += 0.1f;
            eventLines[i].text = eventTexts[i];

            float alpha = Mathf.Clamp(1f - eventAges[i] / Mathf.Max(1f, eventLifetime), 0.72f, 1f);
            Color color = i == 0 ? new Color(0.843f, 0.718f, 0.478f, alpha) : new Color(0.82f, 0.816f, 0.784f, alpha);

            // 新事件出现时轻微放大 + 淡入（U2 文字动效）。
            if (i == 0)
            {
                float reveal = Mathf.Clamp01(eventAges[i] / 0.24f);
                color.a *= reveal;
                float scale = 0.985f + 0.015f * reveal;
                eventLines[i].rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
            else
            {
                eventLines[i].rectTransform.localScale = Vector3.one;
            }

            eventLines[i].color = color;
        }
    }

    // ---------------- 格式化 ----------------

    private static int Write(int pos, char[] buffer, string text)
    {
        for (int i = 0; i < text.Length && pos < buffer.Length; i++) buffer[pos++] = text[i];
        return pos;
    }

    private static int WriteInt(int pos, char[] buffer, int value)
    {
        if (value < 0)
        {
            if (pos < buffer.Length) buffer[pos++] = '-';
            value = -value;
        }
        if (value < 10)
        {
            if (pos < buffer.Length) buffer[pos++] = (char)('0' + value);
            return pos;
        }

        int start = pos;
        while (value > 0 && pos < buffer.Length)
        {
            buffer[pos++] = (char)('0' + value % 10);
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

    private static void Commit(TMP_Text label, char[] buffer, int length)
    {
        if (label == null) return;
        label.SetCharArray(buffer, 0, Mathf.Min(length, buffer.Length));
    }
}

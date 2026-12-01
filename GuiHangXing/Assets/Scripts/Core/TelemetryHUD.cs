using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 遥测 HUD 与轨迹可视化。
///
/// 性能约束：
/// 1. HUD 每 0.1 秒刷新一次，所有数字用 char[] + TMP_SetCharArray 写入；
/// 2. 不在 Update 内拼接字符串，不创建 List、数组或闭包；
/// 3. 轨迹预测使用固定长度的 LineRenderer 点集，预测阻尼/重力使用标量积分；
/// 4. 虚线效果由外部材质提供，脚本只负责顶点位置与颜色告警。
/// </summary>
[DisallowMultipleComponent]
public sealed class TelemetryHUD : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private KspPhysics physics;
    [SerializeField] private StagingManager staging;
    [SerializeField] private SASController sas;

    [Header("HUD 文本（TextMeshPro）")]
    [SerializeField] private TMP_Text altitudeText;
    [SerializeField] private TMP_Text speedText;
    [SerializeField] private TMP_Text twrText;
    [SerializeField] private TMP_Text deltaVText;
    [SerializeField] private TMP_Text batteryText;

    [Header("进度条")]
    [SerializeField] private Image deltaVFill;
    [SerializeField] private Image batteryFill;

    [Header("分级堆栈")]
    [Tooltip("预先创建好的级标签，索引 0 对应最下面一级")]
    [SerializeField] private TMP_Text[] stageStackLabels;
    [SerializeField] private Color activeStageColor = new Color(1f, 0.77f, 0.3f);
    [SerializeField] private Color separatedStageColor = new Color(0.35f, 0.42f, 0.45f);
    [SerializeField] private Color upcomingStageColor = new Color(0.75f, 0.86f, 0.9f);

    [Header("地图轨迹")]
    [SerializeField] private GameObject mapViewRoot;
    [SerializeField] private LineRenderer trajectoryLine;
    [SerializeField] private Material dashedTrajectoryMaterial;
    [SerializeField] private KeyCode mapViewKey = KeyCode.M;
    [SerializeField] private float predictionStep = 0.25f;
    [SerializeField] private int predictionPoints = 128;
    [SerializeField] private float predictionHorizon = 45f;
    [SerializeField] private Color safeTrajectoryColor = new Color(0.25f, 0.6f, 1f);
    [SerializeField] private Color warningTrajectoryColor = new Color(1f, 0.25f, 0.2f);
    [SerializeField] private float dragWarningQ = 12000f;

    [Header("刷新")]
    [SerializeField, Min(0.02f)] private float hudInterval = 0.1f;

    private const int BufferSize = 64;

    private readonly char[] formatBuffer = new char[BufferSize];
    private readonly char[] altitudeBuffer = new char[BufferSize];
    private readonly char[] speedBuffer = new char[BufferSize];
    private readonly char[] twrBuffer = new char[BufferSize];
    private readonly char[] deltaVBuffer = new char[BufferSize];
    private readonly char[] batteryBuffer = new char[BufferSize];

    private int formatLength;
    private float hudTimer;
    private bool mapViewActive;
    private int lastStageIndex = -1;
    private float smoothedAltitude;
    private float smoothedSpeed;
    private bool smoothingInitialized;

    private void Awake()
    {
        if (predictionPoints < 2) predictionPoints = 2;
        if (predictionStep < 0.02f) predictionStep = 0.02f;
        if (predictionHorizon < predictionStep) predictionHorizon = predictionStep;

        if (trajectoryLine != null)
        {
            trajectoryLine.positionCount = 0;
            trajectoryLine.useWorldSpace = true;
            trajectoryLine.textureMode = LineTextureMode.Tile;
            if (dashedTrajectoryMaterial != null)
            {
                trajectoryLine.sharedMaterial = dashedTrajectoryMaterial;
            }
            trajectoryLine.gameObject.SetActive(false);
        }

        mapViewActive = false;
        if (mapViewRoot != null) mapViewRoot.SetActive(false);
    }

    private void Start()
    {
        RefreshStageStackNames();
        RefreshStageStackColors();
        RefreshHud();
    }

    private void Update()
    {
        if (physics == null) return;

        if (Input.GetKeyDown(mapViewKey))
        {
            SetMapView(!mapViewActive);
        }

        hudTimer += Time.deltaTime;
        if (hudTimer >= hudInterval)
        {
            hudTimer = 0f;
            RefreshHud();
            RefreshStageStackColors();
        }

        if (mapViewActive)
        {
            UpdateTrajectoryPrediction();
        }
    }

    // ---------------- 对外接口 ----------------

    public void SetMapView(bool enabled)
    {
        mapViewActive = enabled;

        if (mapViewRoot != null) mapViewRoot.SetActive(enabled);

        if (trajectoryLine != null)
        {
            trajectoryLine.gameObject.SetActive(enabled);
        }
    }

    // ---------------- HUD 文本 ----------------

    private void RefreshHud()
    {
        if (physics == null) return;

        // 显示值做轻微平滑，读数滚动更像真实仪表（不改变物理数据）。
        if (!smoothingInitialized)
        {
            smoothedAltitude = physics.Altitude;
            smoothedSpeed = physics.Speed;
            smoothingInitialized = true;
        }
        else
        {
            float t = 1f - Mathf.Exp(-8f * Mathf.Max(0.02f, hudInterval));
            smoothedAltitude = Mathf.Lerp(smoothedAltitude, physics.Altitude, t);
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, physics.Speed, t);
        }

        FormatAltitude();
        FormatSpeed();
        FormatTwr();
        FormatDeltaV();
        FormatBattery();
    }

    private void FormatAltitude()
    {
        if (altitudeText == null) return;

        int tenthsKm = Mathf.FloorToInt(smoothedAltitude / 100f);

        BeginFormat();
        Append("高度 ");
        AppendInt(tenthsKm / 10);
        Append('.');
        AppendDigit(tenthsKm % 10);
        Append(" km");
        Commit(altitudeText, altitudeBuffer);
    }

    private void FormatSpeed()
    {
        if (speedText == null) return;

        BeginFormat();
        Append("速度 ");
        AppendInt(Mathf.RoundToInt(smoothedSpeed));
        Append(" m/s");
        Commit(speedText, speedBuffer);
    }

    private void FormatTwr()
    {
        if (twrText == null) return;

        int hundredths = Mathf.RoundToInt(physics.ThrustToWeightRatio * 100f);
        if (hundredths < 0) hundredths = 0;

        BeginFormat();
        Append("推重比 ");
        AppendInt(hundredths / 100);
        Append('.');
        AppendDigit((hundredths / 10) % 10);
        AppendDigit(hundredths % 10);
        Commit(twrText, twrBuffer);
    }

    private void FormatDeltaV()
    {
        float remaining = physics.CurrentStageDeltaVRemaining;
        float full = physics.CurrentStageFullDeltaV;
        int remainingInt = Mathf.Max(0, Mathf.RoundToInt(remaining));

        if (deltaVText != null)
        {
            BeginFormat();
            Append("剩余DV ");
            AppendInt(remainingInt);
            Append(" m/s");
            Commit(deltaVText, deltaVBuffer);
        }

        if (deltaVFill != null)
        {
            float targetFill = full > 0.001f
                ? Mathf.Clamp01(remaining / full)
                : 0f;
            deltaVFill.fillAmount = Mathf.Lerp(deltaVFill.fillAmount, targetFill, 0.35f);
        }
    }

    private void FormatBattery()
    {
        float battery = sas != null ? sas.Battery01 : 0f;
        int percent = Mathf.Clamp(Mathf.RoundToInt(battery * 100f), 0, 100);

        if (batteryText != null)
        {
            BeginFormat();
            Append("电池 ");
            AppendInt(percent);
            Append('%');
            Commit(batteryText, batteryBuffer);
        }

        if (batteryFill != null)
        {
            batteryFill.fillAmount = Mathf.Lerp(batteryFill.fillAmount, battery, 0.35f);
        }
    }

    // ---------------- 分级堆栈 ----------------

    private void RefreshStageStackNames()
    {
        if (stageStackLabels == null) return;

        int count = staging != null ? staging.StageCount : (physics != null ? physics.StageCount : 0);
        for (int i = 0; i < stageStackLabels.Length; i++)
        {
            if (stageStackLabels[i] == null) continue;
            if (i < count)
            {
                stageStackLabels[i].text = staging != null
                    ? staging.GetStageLabel(i)
                    : physics.GetStageDisplayName(i);
            }
            else
            {
                stageStackLabels[i].text = "";
            }
        }
    }

    private void RefreshStageStackColors()
    {
        if (stageStackLabels == null) return;

        int active = staging != null ? staging.ActiveStageIndex : (physics != null ? physics.ActiveStageIndex : 0);
        if (active == lastStageIndex) return;
        lastStageIndex = active;

        for (int i = 0; i < stageStackLabels.Length; i++)
        {
            if (stageStackLabels[i] == null) continue;

            if (i == active)
            {
                stageStackLabels[i].color = activeStageColor;
            }
            else if (i < active)
            {
                stageStackLabels[i].color = separatedStageColor;
            }
            else
            {
                stageStackLabels[i].color = upcomingStageColor;
            }
        }
    }

    // ---------------- 轨迹预测 ----------------

    /// <summary>
    /// 地图视图下的预测轨迹。这里采用“无动力滑行 + 重力 + 简化大气阻力”模型：
    /// 它不预测未来的分级/节流动作，但足以显示当前状态下火箭会飞向哪里。
    /// 真正的轨道根数预测适合后续增加“入轨阶段”时再接入。
    /// </summary>
    private void UpdateTrajectoryPrediction()
    {
        if (physics == null || trajectoryLine == null) return;

        float x = physics.Downrange;
        float y = physics.Altitude;
        float vx = physics.HorizontalVelocity;
        float vy = physics.VerticalVelocity;

        float mass = Mathf.Max(physics.Mass, 1f);
        float g = physics.Gravity;
        float scale = physics.WorldUnitsPerMeter;

        int count = 0;
        float time = 0f;

        for (int i = 0; i < predictionPoints && time < predictionHorizon; i++)
        {
            float speed = Mathf.Sqrt(vx * vx + vy * vy);
            float density = physics.GetDensityAtAltitude(y);
            float dragAcceleration = 0f;

            if (speed > 0.01f)
            {
                float dragForce = 0.5f * density * speed * speed * physics.DragCoefficient;
                dragAcceleration = dragForce / mass;
            }

            float ax = 0f;
            float ay = -g;

            if (speed > 0.01f)
            {
                ax -= dragAcceleration * (vx / speed);
                ay -= dragAcceleration * (vy / speed);
            }

            vx += ax * predictionStep;
            vy += ay * predictionStep;
            x += vx * predictionStep;
            y += vy * predictionStep;
            time += predictionStep;

            if (y < 0f) break;

            // 世界坐标：水平航程向右，高度向上。
            trajectoryLine.SetPosition(
                count,
                new Vector3(x * scale, y * scale, 0f));
            count++;
        }

        trajectoryLine.positionCount = count;

        bool atmosphereWarning =
            physics.Altitude < physics.AtmosphereHeight &&
            physics.DynamicPressure > dragWarningQ;

        Color color = atmosphereWarning ? warningTrajectoryColor : safeTrajectoryColor;
        trajectoryLine.startColor = color;
        trajectoryLine.endColor = color;
    }

    // ---------------- 零 GC 数字格式化 ----------------

    private void BeginFormat()
    {
        formatLength = 0;
    }

    private void Append(char c)
    {
        if (formatLength >= formatBuffer.Length) return;
        formatBuffer[formatLength++] = c;
    }

    private void Append(string text)
    {
        if (text == null) return;
        for (int i = 0; i < text.Length && formatLength < formatBuffer.Length; i++)
        {
            formatBuffer[formatLength++] = text[i];
        }
    }

    private void AppendInt(int value)
    {
        if (value < 0)
        {
            Append('-');
            value = -value;
        }
        AppendUnsigned(value);
    }

    private void AppendUnsigned(int value)
    {
        if (value == 0)
        {
            Append('0');
            return;
        }

        int start = formatLength;
        while (value > 0 && formatLength < formatBuffer.Length)
        {
            formatBuffer[formatLength++] = (char)('0' + (value % 10));
            value /= 10;
        }

        // 反转刚写入的 digits。
        int end = formatLength - 1;
        while (start < end)
        {
            char temp = formatBuffer[start];
            formatBuffer[start] = formatBuffer[end];
            formatBuffer[end] = temp;
            start++;
            end--;
        }
    }

    private void AppendDigit(int digit)
    {
        if (digit < 0) digit = 0;
        if (digit > 9) digit = 9;
        Append((char)('0' + digit));
    }

    /// <summary>TMP_SetCharArray 不接收 string，只接收 char[]，因此零字符串分配。</summary>
    private void Commit(TMP_Text label, char[] targetBuffer)
    {
        if (label == null) return;

        int count = Mathf.Min(formatLength, targetBuffer.Length);
        for (int i = 0; i < count; i++)
        {
            targetBuffer[i] = formatBuffer[i];
        }

        label.SetCharArray(targetBuffer, 0, count);
    }

    private void OnValidate()
    {
        if (hudInterval < 0.02f) hudInterval = 0.02f;
        if (predictionStep < 0.02f) predictionStep = 0.02f;
        if (predictionPoints < 2) predictionPoints = 2;
        if (predictionHorizon < predictionStep) predictionHorizon = predictionStep;
        if (dragWarningQ < 0f) dragWarningQ = 0f;
    }
}

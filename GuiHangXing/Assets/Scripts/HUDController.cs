using TMPro;
using UnityEngine;

/// <summary>
/// “桂航星”HUD 显示层。
/// 只读取数据并写入 TextMeshPro，不参与任何游戏逻辑。
///
/// WebGL 性能策略：
/// 1. 高度 / 速度 / 推重比不逐帧刷新，而是每 refreshInterval 秒（默认 0.1 s）读取一次；
/// 2. 使用预分配 char[] + TMP.SetCharArray 更新文本，不产生 string、不装箱、不触发 GC；
/// 3. 数值转成整数后与上一次比较，只有显示内容真的变化才调用 TMP，减少网格重建；
/// 4. 倒计时和任务状态通过 GameManager 的 Action 事件驱动，不需要每帧轮询。
/// </summary>
[DisallowMultipleComponent]
public sealed class HUDController : MonoBehaviour
{
    /// <summary>预分配字符缓冲长度，所有 HUD 文本都远短于此。</summary>
    private const int TEXT_BUFFER_SIZE = 64;

    // HUD 文案使用中文；请使用 Assets/Fonts/NotoSansSC SDF.asset 中文字体。
    private const string STATE_ASSEMBLY = "组装待发";
    private const string STATE_COUNTDOWN = "倒计时";
    private const string STATE_ASCENT = "上升段";
    private const string STATE_SEPARATION = "级间分离";
    private const string STATE_ORBIT = "入轨成功";
    private const string STATE_FAILED = "任务失败";

    [Header("数据源")]
    [Tooltip("拖入场景中的 RocketController。")]
    [SerializeField] private RocketController rocket;
    [Tooltip("拖入场景中的 GameManager。")]
    [SerializeField] private GameManager gameManager;

    [Header("TextMeshPro 文本")]
    [Tooltip("高度显示，例如：高度: 100.0 km。")]
    [SerializeField] private TMP_Text altitudeText;
    [Tooltip("水平速度显示，例如：水平速度: 7000 m/s。")]
    [SerializeField] private TMP_Text velocityText;
    [Tooltip("垂直速度显示，例如：垂直速度: 1200 m/s。")]
    [SerializeField] private TMP_Text verticalVelocityText;
    [Tooltip("倒计时显示，例如：倒计时: 10 s。")]
    [SerializeField] private TMP_Text countdownText;
    [Tooltip("推重比显示，例如：推重比: 10.20。")]
    [SerializeField] private TMP_Text twrText;
    [Tooltip("俯仰角显示，例如：俯仰: +12.0°。")]
    [SerializeField] private TMP_Text pitchText;
    [Tooltip("燃料百分比显示，例如：燃料: 82%。")]
    [SerializeField] private TMP_Text fuelText;
    [Tooltip("可选：显示当前任务状态。")]
    [SerializeField] private TMP_Text stateText;

    [Header("刷新频率")]
    [Tooltip("高度 / 速度 / 推重比的刷新间隔（秒）。WebGL 建议不低于 0.1 s。")]
    [SerializeField, Min(0.02f)] private float refreshInterval = 0.1f;

    // 格式化时使用临时缓冲；每个 TMP 文本另有独立缓冲，避免 TMP 延迟解析时互相覆盖。
    // 所有这些 char[] 只在 HUD 初始化时分配一次，Update 内不会产生任何托管分配。
    private readonly char[] textBuffer = new char[TEXT_BUFFER_SIZE];
    private readonly char[] altitudeBuffer = new char[TEXT_BUFFER_SIZE];
    private readonly char[] velocityBuffer = new char[TEXT_BUFFER_SIZE];
    private readonly char[] verticalVelocityBuffer = new char[TEXT_BUFFER_SIZE];
    private readonly char[] countdownBuffer = new char[TEXT_BUFFER_SIZE];
    private readonly char[] twrBuffer = new char[TEXT_BUFFER_SIZE];
    private readonly char[] pitchBuffer = new char[TEXT_BUFFER_SIZE];
    private readonly char[] fuelBuffer = new char[TEXT_BUFFER_SIZE];
    private readonly char[] stateBuffer = new char[TEXT_BUFFER_SIZE];
    private int textLength;

    // 缓存上一次显示的离散值，用“变化才更新”进一步减少 TMP 网格重建。
    private int lastAltitudeTenths = int.MinValue;
    private int lastVelocity = int.MinValue;
    private int lastVerticalVelocity = int.MinValue;
    private int lastTwrHundredths = int.MinValue;
    private int lastPitchTenths = int.MinValue;
    private int lastSafePitch = int.MinValue;
    private int lastFuelPercent = int.MinValue;
    private int lastCountdown = int.MinValue;
    private GameManager.GameState lastState;
    private bool hasState;

    private float refreshTimer;

    private void OnEnable()
    {
        if (gameManager == null) return;

        // C# Action 订阅只在启用时发生一次，不进入 Update。
        gameManager.OnCountdownChanged += HandleCountdownChanged;
        gameManager.OnStateChanged += HandleStateChanged;

        SyncHudToCurrentState();
    }

    private void OnDisable()
    {
        if (gameManager == null) return;

        gameManager.OnCountdownChanged -= HandleCountdownChanged;
        gameManager.OnStateChanged -= HandleStateChanged;
    }

    private void Start()
    {
        // 防止 HUD 比 GameManager 晚初始化时丢失初始状态，这里主动同步一次。
        SyncHudToCurrentState();
        RefreshFlightData();
    }

    private void Update()
    {
        // 每帧只累加一个 float 并做一次比较，开销极低。
        refreshTimer += Time.deltaTime;
        if (refreshTimer < refreshInterval) return;

        // WebGL 下不做 while 补帧，直接归零；宁可少刷新，也不在一帧内追赶多次 UI。
        refreshTimer = 0f;
        RefreshFlightData();
    }

    /// <summary>
    /// 根据 GameManager 当前状态同步倒计时和状态文本。
    /// 在启用 / 初始化时调用，不属于每帧热路径。
    /// </summary>
    private void SyncHudToCurrentState()
    {
        if (gameManager == null) return;

        if (gameManager.CurrentState == GameManager.GameState.Assembly)
        {
            HandleCountdownChanged(gameManager.CountdownStart);
        }
        else
        {
            HandleCountdownChanged(gameManager.CountdownDisplay);
        }

        HandleStateChanged(gameManager.CurrentState);
    }

    /// <summary>
    /// 定时刷新飞行数据。所有格式化都写入同一个 char[]，不产生 string。
    /// </summary>
    private void RefreshFlightData()
    {
        if (rocket == null) return;

        // 高度换算成“0.1 km”的整数，例如 12345 m → 123 → 显示 12.3 km。
        // 使用整数显示既符合座舱 HUD 风格，也完全避免 float.ToString / String.Format。
        int altitudeTenthsOfKm = Mathf.FloorToInt(rocket.Altitude / 100f);
        if (altitudeTenthsOfKm != lastAltitudeTenths)
        {
            lastAltitudeTenths = altitudeTenthsOfKm;
            WriteAltitude(altitudeTenthsOfKm);
        }

        // 水平速度是入轨关键指标，取整到 1 m/s 显示。
        int currentVelocity = Mathf.FloorToInt(rocket.HorizontalVelocity);
        if (currentVelocity != lastVelocity)
        {
            lastVelocity = currentVelocity;
            WriteVelocity(currentVelocity);
        }

        // 垂直速度用于判断爬升/下坠趋势。
        int currentVerticalVelocity = Mathf.FloorToInt(rocket.VerticalVelocity);
        if (currentVerticalVelocity != lastVerticalVelocity)
        {
            lastVerticalVelocity = currentVerticalVelocity;
            WriteVerticalVelocity(currentVerticalVelocity);
        }

        // 推重比保留两位小数。
        int twrHundredths = Mathf.FloorToInt(rocket.ThrustToWeightRatio * 100f);
        if (twrHundredths != lastTwrHundredths)
        {
            lastTwrHundredths = twrHundredths;
            WriteTwr(twrHundredths);
        }

        // 俯仰角保留一位小数，带正负号；同时显示当前动态安全走廊上限。
        int pitchTenths = Mathf.RoundToInt(rocket.PitchAngle * 10f);
        int safePitch = gameManager != null ? Mathf.RoundToInt(gameManager.CurrentSafePitchAngle) : 0;
        if (pitchTenths != lastPitchTenths || safePitch != lastSafePitch)
        {
            lastPitchTenths = pitchTenths;
            lastSafePitch = safePitch;
            WritePitch(pitchTenths, safePitch);
        }

        // 燃料百分比取整显示。
        int fuelPercent = Mathf.Clamp(Mathf.RoundToInt(rocket.FuelRatio * 100f), 0, 100);
        if (fuelPercent != lastFuelPercent)
        {
            lastFuelPercent = fuelPercent;
            WriteFuel(fuelPercent);
        }
    }

    /// <summary>写入高度文本：高度: 12.3 km。</summary>
    private void WriteAltitude(int tenthsOfKm)
    {
        if (altitudeText == null) return;

        BeginText();
        Append("高度: ");
        AppendInt(tenthsOfKm / 10);
        Append('.');
        AppendDigit(tenthsOfKm % 10);
        Append(" km");
        ApplyText(altitudeText, altitudeBuffer);
    }

    /// <summary>写入水平速度：水平速度: 7000 m/s。</summary>
    private void WriteVelocity(int velocity)
    {
        if (velocityText == null) return;

        BeginText();
        Append("水平速度: ");
        AppendInt(velocity);
        Append(" m/s");
        ApplyText(velocityText, velocityBuffer);
    }

    /// <summary>写入垂直速度：垂直速度: 1200 m/s。</summary>
    private void WriteVerticalVelocity(int velocity)
    {
        if (verticalVelocityText == null) return;

        BeginText();
        Append("垂直速度: ");
        AppendInt(velocity);
        Append(" m/s");
        ApplyText(verticalVelocityText, verticalVelocityBuffer);
    }

    /// <summary>写入推重比文本：推重比: 10.20。</summary>
    private void WriteTwr(int hundredths)
    {
        if (twrText == null) return;

        int whole = hundredths / 100;
        int fraction = hundredths % 100;

        BeginText();
        Append("推重比: ");
        AppendInt(whole);
        Append('.');
        AppendDigit(fraction / 10);
        AppendDigit(fraction % 10);
        ApplyText(twrText, twrBuffer);
    }

    /// <summary>写入俯仰角文本：俯仰: +28.6°  安全 ±30°。</summary>
    private void WritePitch(int tenths, int safeAngle)
    {
        if (pitchText == null) return;

        BeginText();
        Append("俯仰: ");
        if (tenths < 0)
        {
            Append('-');
            tenths = -tenths;
        }
        else
        {
            Append('+');
        }

        AppendInt(tenths / 10);
        Append('.');
        AppendDigit(tenths % 10);
        Append('°');
        if (safeAngle > 0)
        {
            Append("  安全 ±");
            AppendInt(safeAngle);
            Append('°');
        }
        ApplyText(pitchText, pitchBuffer);
    }

    /// <summary>写入燃料百分比：燃料: 82%。</summary>
    private void WriteFuel(int percent)
    {
        if (fuelText == null) return;

        BeginText();
        Append("燃料: ");
        AppendInt(percent);
        Append('%');
        ApplyText(fuelText, fuelBuffer);
    }

    /// <summary>倒计时事件处理器：每秒被 GameManager 调用一次。</summary>
    private void HandleCountdownChanged(int seconds)
    {
        if (seconds == lastCountdown) return;

        lastCountdown = seconds;
        if (countdownText == null) return;

        BeginText();
        Append("倒计时: ");
        AppendInt(seconds);
        Append(" s");
        ApplyText(countdownText, countdownBuffer);
    }

    /// <summary>任务状态事件处理器：只在状态切换时调用。</summary>
    private void HandleStateChanged(GameManager.GameState state)
    {
        if (hasState && state == lastState) return;

        lastState = state;
        hasState = true;

        if (stateText == null) return;

        BeginText();
        Append("状态: ");
        Append(GetStateLabel(state));
        ApplyText(stateText, stateBuffer);

        // 结算瞬间 UI 会暂停时间；这里立即刷新一次数值，
        // 避免出现“入轨成功”但 HUD 仍显示 6996 m/s 的视觉不一致。
        RefreshFlightData();
    }

    /// <summary>返回常量状态文本，避免每次切换状态都分配新字符串。</summary>
    private string GetStateLabel(GameManager.GameState state)
    {
        switch (state)
        {
            case GameManager.GameState.Countdown: return STATE_COUNTDOWN;
            case GameManager.GameState.Ascent: return STATE_ASCENT;
            case GameManager.GameState.Separation: return STATE_SEPARATION;
            case GameManager.GameState.Orbit: return STATE_ORBIT;
            case GameManager.GameState.Failed: return STATE_FAILED;
            default: return STATE_ASSEMBLY;
        }
    }

    private void BeginText()
    {
        textLength = 0;
    }

    private void Append(string value)
    {
        int length = value.Length;
        for (int i = 0; i < length; i++)
        {
            Append(value[i]);
        }
    }

    private void Append(char value)
    {
        if (textLength >= TEXT_BUFFER_SIZE) return;

        textBuffer[textLength] = value;
        textLength++;
    }

    private void AppendDigit(int digit)
    {
        if (digit < 0) digit = 0;
        else if (digit > 9) digit = 9;

        Append((char)('0' + digit));
    }

    /// <summary>
    /// 将非负整数写入 char[]，不使用 int.ToString()，不产生 GC。
    /// 先求最高位，再逐位写入。
    /// </summary>
    private void AppendInt(int value)
    {
        if (value < 0)
        {
            Append('-');
            value = -value;
        }

        if (value < 10)
        {
            AppendDigit(value);
            return;
        }

        int divisor = 1;
        int temp = value;
        while (temp >= 10)
        {
            temp /= 10;
            divisor *= 10;
        }

        while (divisor > 0)
        {
            int digit = value / divisor;
            AppendDigit(digit);
            value -= digit * divisor;
            divisor /= 10;
        }
    }

    /// <summary>
    /// 把文本写入目标 TMP 组件。
    /// 每个目标拥有独立 char[]，因此即使 TextMeshPro 延迟到帧末解析，也不会被其它文本覆盖。
    /// SetCharArray 不经过 string，因此 0.1 s 刷新也不会产生 UI GC。
    /// </summary>
    private void ApplyText(TMP_Text target, char[] targetBuffer)
    {
        if (target == null) return;

        for (int i = 0; i < textLength; i++)
        {
            targetBuffer[i] = textBuffer[i];
        }

        target.SetCharArray(targetBuffer, 0, textLength);
    }

    /// <summary>Inspector 参数保护，只在编辑器中执行。</summary>
    private void OnValidate()
    {
        if (refreshInterval < 0.02f) refreshInterval = 0.02f;
    }
}

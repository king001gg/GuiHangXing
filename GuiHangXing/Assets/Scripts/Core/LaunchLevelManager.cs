using System;
using UnityEngine;

/// <summary>
/// 第二关关卡状态与胜负判定。
///
/// 状态：
///   Countdown  -> 倒计时
///   Ascending  -> 上升期
///   Failed     -> 失败
///   Success    -> 成功
///
/// 成功条件：
///   高度 > 70000 m（70 km）且水平速度 > 2000 m/s。
///
/// 失败条件：
///   1. 动压超限 -> LaunchRocketController 触发 OnRocketDestroyed；
///   2. 燃料耗尽且高度不足 70 km，开始下坠后判定失败；
///   3. 高度归零，地面撞击。
///
/// WebGL 优化：
/// - HUD 每 0.1 秒用 struct 事件推送一次数据，不拼接字符串；
/// - 状态和失败原因只在切换时广播；
/// - Update 中没有协程、LINQ、数组或 new 对象。
/// </summary>
[DisallowMultipleComponent]
public sealed class LaunchLevelManager : MonoBehaviour
{
    public enum LaunchState
    {
        Countdown = 0,
        Ascending = 1,
        Failed = 2,
        Success = 3
    }

    /// <summary>HUD 需要的全部遥测数据，使用 struct 传递，不产生托管分配。</summary>
    public struct HudData
    {
        public LaunchState State;
        public float CountdownRemaining;
        public float FlightTime;
        public float Altitude;
        public float VerticalSpeed;
        public float HorizontalSpeed;
        public float Fuel01;
        public float ThrustToWeightRatio;
        public float DynamicPressure;
        public int CurrentStage;
        public bool FairingAttached;
        public bool MaxQExceeded;
        public int RecommendedPitchMin;
        public int RecommendedPitchMax;
    }

    // ---- 关卡常量 ----

    private const float SuccessAltitude = 70000f;
    private const float SuccessHorizontalSpeed = 2000f;
    private const float MaxDeltaTime = 0.05f;

    private const string ReasonGroundCrash = "高度归零，火箭坠毁";
    private const string ReasonFuelDepleted = "燃料耗尽且高度不足 70 km，任务失败";
    private const string ReasonUnknown = "任务失败";

    [Header("引用")]
    [SerializeField] private LaunchRocketController rocket;
    [SerializeField] private StagingSystem staging;

    [Header("关卡参数")]
    [Tooltip("倒计时总秒数")]
    [SerializeField] private float countdownSeconds = 10f;

    [Tooltip("HUD 数据推送间隔（秒）")]
    [SerializeField, Min(0.02f)] private float telemetryInterval = 0.1f;

    private LaunchState state;
    private float countdownRemaining;
    private float flightTime;
    private float telemetryTimer;
    private HudData hudData;
    private bool subscribed;

    public LaunchState CurrentState => state;
    public float CountdownRemaining => countdownRemaining;
    public float FlightTime => flightTime;

    /// <summary>HUD 遥测推送事件，每 0.1 秒触发一次。</summary>
    public event Action<HudData> OnTelemetryUpdated;

    /// <summary>状态变化事件，只在状态切换时触发。</summary>
    public event Action<LaunchState> OnStateChanged;

    /// <summary>关卡成功事件。</summary>
    public event Action OnLevelSucceeded;

    /// <summary>关卡失败事件，参数为失败原因。只在失败时触发。</summary>
    public event Action<string> OnLevelFailed;

    private void Awake()
    {
        if (rocket == null)
        {
            rocket = FindObjectOfType<LaunchRocketController>();
        }
        if (staging == null)
        {
            staging = FindObjectOfType<StagingSystem>();
        }
    }

    private void OnEnable()
    {
        if (rocket == null || subscribed) return;

        rocket.OnRocketDestroyed += HandleRocketDestroyed;
        subscribed = true;
    }

    private void OnDisable()
    {
        if (rocket == null || !subscribed) return;

        rocket.OnRocketDestroyed -= HandleRocketDestroyed;
        subscribed = false;
    }

    private void Start()
    {
        if (rocket == null)
        {
            Debug.LogError("LaunchLevelManager: 缺少 LaunchRocketController，无法开始关卡。");
            enabled = false;
            return;
        }

        state = LaunchState.Countdown;
        countdownRemaining = Mathf.Max(0f, countdownSeconds);
        flightTime = 0f;
        telemetryTimer = 0f;

        rocket.SetThrottle(1f);

        PublishHud();
    }

    private void Update()
    {
        if (rocket == null) return;

        float dt = Mathf.Min(Time.deltaTime, MaxDeltaTime);
        if (dt <= 0f) return;

        switch (state)
        {
            case LaunchState.Countdown:
                TickCountdown(dt);
                break;

            case LaunchState.Ascending:
                TickAscending(dt);
                break;

            case LaunchState.Failed:
            case LaunchState.Success:
                break;
        }

        // 遥测固定 0.1 秒推送，避免 TMP 每帧重建网格。
        telemetryTimer += dt;
        if (telemetryTimer >= telemetryInterval)
        {
            telemetryTimer = 0f;
            PublishHud();
        }
    }

    // ---------------- 状态推进 ----------------

    private void TickCountdown(float dt)
    {
        countdownRemaining -= dt;

        if (countdownRemaining > 0f) return;

        countdownRemaining = 0f;

        if (!rocket.BeginFlight())
        {
            LevelFail(ReasonUnknown);
            return;
        }

        state = LaunchState.Ascending;
        RaiseStateChanged();
    }

    private void TickAscending(float dt)
    {
        flightTime += dt;

        // 1. 地面撞击。
        if (rocket.HasImpactedGround)
        {
            LevelFail(ReasonGroundCrash);
            return;
        }

        // 2. 成功：高度 > 70000 m 且水平速度 > 2000 m/s。
        if (rocket.Altitude > SuccessAltitude &&
            rocket.HorizontalSpeed > SuccessHorizontalSpeed)
        {
            LevelSuccess();
            return;
        }

        // 3. 燃料耗尽且已开始下坠，未达到 70 km。
        //    如果仍有向上速度，允许惯性继续冲高；开始下坠后再判定失败。
        if (rocket.IsFuelExhausted &&
            rocket.Altitude < SuccessAltitude &&
            rocket.VerticalSpeed <= 0f)
        {
            LevelFail(ReasonFuelDepleted);
        }
    }

    // ---------------- 胜负入口 ----------------

    private void HandleRocketDestroyed(string reason)
    {
        if (state != LaunchState.Ascending) return;

        LevelFail(string.IsNullOrEmpty(reason) ? ReasonUnknown : reason);
    }

    /// <summary>触发关卡成功，停止物理更新并广播事件。</summary>
    public void LevelSuccess()
    {
        if (state != LaunchState.Ascending) return;

        state = LaunchState.Success;
        rocket.StopFlight();
        rocket.SetThrottle(0f);

        RaiseStateChanged();
        PublishHud();

        if (OnLevelSucceeded != null)
        {
            OnLevelSucceeded();
        }
    }

    /// <summary>触发关卡失败，停止物理更新并广播原因。</summary>
    public void LevelFail(string reason)
    {
        if (state == LaunchState.Failed || state == LaunchState.Success) return;

        state = LaunchState.Failed;
        rocket.StopFlight();
        rocket.SetThrottle(0f);

        string safeReason = string.IsNullOrEmpty(reason) ? ReasonUnknown : reason;

        RaiseStateChanged();
        PublishHud();

        if (OnLevelFailed != null)
        {
            OnLevelFailed(safeReason);
        }
    }

    private void RaiseStateChanged()
    {
        if (OnStateChanged != null)
        {
            OnStateChanged(state);
        }
    }

    // ---------------- 遥测 HUD ----------------

    /// <summary>
    /// 填充缓存结构体并广播。没有字符串、没有临时对象。
    /// </summary>
    private void PublishHud()
    {
        if (rocket == null) return;

        hudData.State = state;
        hudData.CountdownRemaining = countdownRemaining;
        hudData.FlightTime = flightTime;
        hudData.Altitude = rocket.Altitude;
        hudData.VerticalSpeed = rocket.VerticalSpeed;
        hudData.HorizontalSpeed = rocket.HorizontalSpeed;
        hudData.Fuel01 = rocket.Fuel01;
        hudData.ThrustToWeightRatio = rocket.ThrustToWeightRatio;
        hudData.DynamicPressure = rocket.DynamicPressure;
        hudData.CurrentStage = staging != null ? staging.CurrentStage : 0;
        hudData.FairingAttached = staging != null && staging.FairingAttached;
        hudData.MaxQExceeded = rocket.IsMaxQExceeded;
        hudData.RecommendedPitchMin = rocket.RecommendedPitchMin;
        hudData.RecommendedPitchMax = rocket.RecommendedPitchMax;

        if (OnTelemetryUpdated != null)
        {
            OnTelemetryUpdated(hudData);
        }
    }
}

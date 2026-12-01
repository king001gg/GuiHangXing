using System;
using UnityEngine;

/// <summary>
/// “桂航星”任务流程状态机。
/// 只负责流程、倒计时、成败判定和事件广播；
/// 火箭运动交给 RocketController，UI 显示交给 HUDController，避免逻辑互相耦合。
///
/// WebGL 性能说明：
/// 1. Update 内只做标量比较，没有协程、没有 LINQ、没有 new；
/// 2. 倒计时 UI 事件每秒只触发一次，状态事件只在状态切换时触发；
/// 3. 用 C# Action 广播，避免 UnityEvent 在 Inspector 中的额外监听与序列化开销。
/// </summary>
[DisallowMultipleComponent]
public sealed class GameManager : MonoBehaviour
{
    /// <summary>任务状态：组装 → 倒计时 → 上升 →（分离）→ 入轨 / 失败。</summary>
    public enum GameState
    {
        Assembly,    // 组装：等待玩家点击“发射”
        Countdown,   // 倒计时：每秒广播一次剩余秒数
        Ascent,      // 上升：持续读取高度、速度、俯仰角、燃料
        Separation,  // 级间分离：短暂展示，结束后回到 Ascent 继续判定
        Orbit,       // 入轨成功：最终状态
        Failed       // 任务失败：最终状态
    }

    /// <summary>任务失败原因，供结算界面显示。</summary>
    public enum FailureReason
    {
        None,
        IgnitionFailed,
        OutOfCorridor,
        FuelExhausted,
        Unknown
    }

    [Header("场景引用")]
    [Tooltip("拖入场景中的 RocketController。")]
    [SerializeField] private RocketController rocket;

    [Header("倒计时")]
    [Tooltip("倒计时总秒数。")]
    [SerializeField, Min(1)] private int countdownStart = 10;

    [Header("入轨判定")]
    [Tooltip("入轨高度阈值，单位 m。默认 100 km；任务开始时由 MissionCatalog 覆盖。")]
    [SerializeField] private float targetAltitude = 100000f;
    [Tooltip("入轨速度阈值，单位 m/s。这里指水平速度。任务开始时由 MissionCatalog 覆盖。")]
    [SerializeField] private float targetVelocity = 7000f;
    [Tooltip("当前任务是否需要达到水平速度；探空/卡门线关卡只看高度。")]
    [SerializeField] private bool requiresHorizontalVelocity = true;

    [Header("安全走廊判定")]
    [Tooltip("低空最小安全俯仰角（度）。高空会随高度动态放宽，配合重力转弯辅助。")]
    [SerializeField] private float maxSafePitchAngle = 30f;

    [Header("分离状态表现")]
    [Tooltip("进入 Separation 状态后停留的秒数；结束自动回到 Ascent 继续判定。")]
    [SerializeField] private float separationStateDuration = 1.5f;

    private GameState currentState = GameState.Assembly;
    private float countdownRemaining;
    private int lastAnnouncedCountdown = -1;
    private float separationTimer;
    private bool missionEnded;
    private FailureReason failureReason;

    private int currentMissionIndex;
    private float missionStartTime;
    private float missionElapsed;
    private float maxAltitude;
    private float maxHorizontalVelocity;

    /// <summary>当前任务状态。</summary>
    public GameState CurrentState { get { return currentState; } }

    /// <summary>任务是否已经结束（入轨或失败）。</summary>
    public bool IsMissionEnded { get { return missionEnded; } }

    /// <summary>失败原因；入轨或尚未结束时为 None。</summary>
    public FailureReason CurrentFailureReason { get { return failureReason; } }

    /// <summary>倒计时总秒数，供 HUD 初始化显示。</summary>
    public int CountdownStart { get { return countdownStart; } }

    /// <summary>入轨高度目标（m），供任务 UI 显示进度。</summary>
    public float TargetAltitude { get { return targetAltitude; } }

    /// <summary>入轨速度目标（m/s），供任务 UI 显示进度。</summary>
    public float TargetVelocity { get { return targetVelocity; } }

    /// <summary>当前任务是否要求水平速度。</summary>
    public bool RequiresHorizontalVelocity { get { return requiresHorizontalVelocity; } }

    /// <summary>当前关卡索引（对应 MissionCatalog.Missions）。</summary>
    public int CurrentMissionIndex { get { return currentMissionIndex; } }

    /// <summary>任务点火后的模拟用时（秒）。</summary>
    public float MissionElapsed { get { return missionElapsed; } }

    /// <summary>任务过程中达到的最大高度（m）。</summary>
    public float MaxAltitude { get { return maxAltitude; } }

    /// <summary>任务过程中达到的最大水平速度（m/s）。</summary>
    public float MaxHorizontalVelocity { get { return maxHorizontalVelocity; } }

    /// <summary>低空基础安全走廊半角（度）。</summary>
    public float MaxSafePitchAngle { get { return maxSafePitchAngle; } }

    /// <summary>
    /// 当前高度的动态安全走廊。低空保持 30°，越过 50 km 后放宽到 82°，
    /// 让自动重力转弯可以把火箭压到接近水平，而不是一直以 30° 爬升。
    /// </summary>
    public float CurrentSafePitchAngle
    {
        get
        {
            if (rocket == null) return maxSafePitchAngle;

            float alt = rocket.Altitude;
            if (alt <= 5000f) return maxSafePitchAngle;
            if (alt <= 20000f) return Mathf.Lerp(maxSafePitchAngle, 55f, (alt - 5000f) / 15000f);
            if (alt <= 50000f) return Mathf.Lerp(55f, 75f, (alt - 20000f) / 30000f);
            return 82f;
        }
    }

    /// <summary>当前倒计时显示值，向上取整；点火后为 0。</summary>
    public int CountdownDisplay
    {
        get
        {
            if (countdownRemaining <= 0f) return 0;
            int value = Mathf.CeilToInt(countdownRemaining);
            return value;
        }
    }

    /// <summary>
    /// 状态切换事件。参数为新状态。
    /// UI 层订阅后可以切换面板、按钮、任务结果提示。
    /// </summary>
    public event Action<GameState> OnStateChanged;

    /// <summary>
    /// 倒计时数字变化事件，每秒一次；点火时补发一次 0。
    /// </summary>
    public event Action<int> OnCountdownChanged;

    private void Awake()
    {
        currentState = GameState.Assembly;
        countdownRemaining = 0f;
        separationTimer = 0f;
        missionEnded = false;
        failureReason = FailureReason.None;

        if (rocket == null)
        {
            Debug.LogError("GameManager: 未绑定 RocketController，无法执行任务流程。");
        }
    }

    private void OnEnable()
    {
        if (rocket != null)
        {
            rocket.OnStageSeparated += HandleStageSeparated;
        }
    }

    private void OnDisable()
    {
        if (rocket != null)
        {
            rocket.OnStageSeparated -= HandleStageSeparated;
        }
    }

    private void Start()
    {
        if (rocket == null)
        {
            // 引用缺失时直接停止本组件，避免每帧产生空引用异常。
            enabled = false;
            return;
        }

        // 进入场景时广播一次初始状态。
        // HUD 即使比本脚本晚初始化，也会在 Start 中主动读取 CurrentState 做一次同步。
        if (OnStateChanged != null)
        {
            OnStateChanged(currentState);
        }
    }

    private void Update()
    {
        if (missionEnded) return;

        // Update 中只取一次 deltaTime，避免重复访问引擎属性。
        float dt = Time.deltaTime;

        switch (currentState)
        {
            case GameState.Countdown:
                TickCountdown(dt);
                break;

            case GameState.Ascent:
                TrackFlight();
                EvaluateFlight();
                break;

            case GameState.Separation:
                TrackFlight();
                TickSeparation(dt);
                if (!missionEnded)
                {
                    EvaluateFlight();
                }
                break;
        }
    }

    /// <summary>
    /// 在组装状态选择关卡。任务目标和推荐配置由 UI 读取，这里只写入判定参数。
    /// </summary>
    public void ConfigureMission(int missionIndex)
    {
        currentMissionIndex = Mathf.Clamp(missionIndex, 0, MissionCatalog.Count - 1);
        MissionDefinition mission = MissionCatalog.Get(currentMissionIndex);

        targetAltitude = mission.TargetAltitude;
        targetVelocity = mission.TargetHorizontalVelocity;
        requiresHorizontalVelocity = mission.RequiresHorizontalVelocity;

        missionElapsed = 0f;
        maxAltitude = 0f;
        maxHorizontalVelocity = 0f;
        failureReason = FailureReason.None;
    }

    /// <summary>
    /// 开始倒计时。只能从“组装状态”调用，通常绑定到发射按钮 OnClick。
    /// 倒计时期间不会每帧更新 UI，只在整秒变化时广播。
    /// </summary>
    public void StartCountdown()
    {
        if (missionEnded) return;
        if (currentState != GameState.Assembly) return;
        if (rocket == null)
        {
            Debug.LogError("GameManager: 缺少 RocketController，无法开始倒计时。");
            return;
        }

        countdownRemaining = countdownStart;
        failureReason = FailureReason.None;
        SetState(GameState.Countdown);
        AnnounceCountdown(countdownStart);
    }

    /// <summary>
    /// 倒计时推进。剩余时间每跨过 1 秒才广播一次，避免每帧刷新 TMP。
    /// 归零时调用 RocketController.Ignite()。
    /// </summary>
    private void TickCountdown(float dt)
    {
        countdownRemaining -= dt;

        if (countdownRemaining <= 0f)
        {
            countdownRemaining = 0f;
            AnnounceCountdown(0);
            BeginAscent();
            return;
        }

        int displaySecond = Mathf.CeilToInt(countdownRemaining);
        if (displaySecond != lastAnnouncedCountdown)
        {
            AnnounceCountdown(displaySecond);
        }
    }

    /// <summary>
    /// 倒计时结束：点火，成功后进入 Ascent；点火失败直接判定任务失败。
    /// </summary>
    private void BeginAscent()
    {
        if (rocket == null)
        {
            MissionFail(FailureReason.Unknown);
            return;
        }

        if (!rocket.Ignite())
        {
            // Ignite 内部已经检查了推重比和燃料，这里只负责流程失败。
            MissionFail(FailureReason.IgnitionFailed);
            return;
        }

        missionStartTime = Time.time;
        missionElapsed = 0f;
        maxAltitude = rocket.Altitude;
        maxHorizontalVelocity = rocket.HorizontalVelocity;
        SetState(GameState.Ascent);
    }

    /// <summary>每帧记录时间和峰值遥测，用于结算和星级评价。</summary>
    private void TrackFlight()
    {
        if (rocket == null) return;

        missionElapsed = Mathf.Max(0f, Time.time - missionStartTime);

        if (rocket.Altitude > maxAltitude) maxAltitude = rocket.Altitude;
        if (rocket.HorizontalVelocity > maxHorizontalVelocity) maxHorizontalVelocity = rocket.HorizontalVelocity;
    }

    /// <summary>
    /// 飞行阶段判定，优先级：入轨成功 → 飞出安全走廊 → 燃料耗尽失败。
    /// 每帧只做几个 float 比较，开销可以忽略。
    /// </summary>
    private void EvaluateFlight()
    {
        if (rocket == null) return;

        // 1) 任务成功：高度达标；需要入轨的关卡还要求水平速度超过目标值。
        bool altitudeReached = rocket.Altitude >= targetAltitude;
        bool horizontalReached = !requiresHorizontalVelocity || rocket.HorizontalVelocity > targetVelocity;
        if (altitudeReached && horizontalReached)
        {
            MissionSuccess();
            return;
        }

        // 2) 俯仰角超过动态安全走廊：任务失败。
        if (Mathf.Abs(rocket.PitchAngle) > CurrentSafePitchAngle)
        {
            MissionFail(FailureReason.OutOfCorridor);
            return;
        }

        // 3) 燃料耗尽但仍未入轨：任务失败。
        if (rocket.Fuel <= 0f)
        {
            MissionFail(FailureReason.FuelExhausted);
        }
    }

    /// <summary>分离状态计时，到时间后回到上升状态继续判定。</summary>
    private void TickSeparation(float dt)
    {
        separationTimer -= dt;
        if (separationTimer <= 0f)
        {
            SetState(GameState.Ascent);
        }
    }

    /// <summary>RocketController 分离成功后的回调。</summary>
    private void HandleStageSeparated()
    {
        if (missionEnded) return;
        if (currentState != GameState.Ascent) return;

        separationTimer = separationStateDuration;
        SetState(GameState.Separation);
    }

    /// <summary>成功入轨：最终状态，只允许进入一次。</summary>
    public void MissionSuccess()
    {
        if (missionEnded) return;

        missionEnded = true;
        failureReason = FailureReason.None;
        if (missionStartTime > 0f) missionElapsed = Mathf.Max(0f, Time.time - missionStartTime);
        SetState(GameState.Orbit);
    }

    /// <summary>任务失败：最终状态，只允许进入一次。</summary>
    public void MissionFail()
    {
        MissionFail(FailureReason.Unknown);
    }

    private void MissionFail(FailureReason reason)
    {
        if (missionEnded) return;

        missionEnded = true;
        failureReason = reason;
        if (missionStartTime > 0f) missionElapsed = Mathf.Max(0f, Time.time - missionStartTime);
        SetState(GameState.Failed);
    }

    /// <summary>状态切换统一入口，避免重复广播同一个状态。</summary>
    private void SetState(GameState nextState)
    {
        if (currentState == nextState) return;

        currentState = nextState;

        if (OnStateChanged != null)
        {
            // Action<GameState> 传值类型枚举不会装箱。
            OnStateChanged(nextState);
        }
    }

    /// <summary>倒计时广播统一入口，避免重复发同一个数字。</summary>
    private void AnnounceCountdown(int seconds)
    {
        if (lastAnnouncedCountdown == seconds) return;

        lastAnnouncedCountdown = seconds;

        if (OnCountdownChanged != null)
        {
            OnCountdownChanged(seconds);
        }
    }

    /// <summary>Inspector 参数保护，只在编辑器中执行。</summary>
    private void OnValidate()
    {
        if (countdownStart < 1) countdownStart = 1;
        if (targetAltitude < 0f) targetAltitude = 0f;
        if (targetVelocity < 0f) targetVelocity = 0f;
        if (maxSafePitchAngle < 0f) maxSafePitchAngle = 0f;
        if (maxSafePitchAngle > 45f) maxSafePitchAngle = 45f;
        if (separationStateDuration < 0f) separationStateDuration = 0f;
    }
}

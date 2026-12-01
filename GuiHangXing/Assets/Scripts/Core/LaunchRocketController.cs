using System;
using UnityEngine;

/// <summary>
/// 第二关火箭控制器：KSP 核心（KspPhysics）的适配层。
///
/// 背景：
///   第二关最初由一套独立的简化物理脚本实现；为了让 KSP 核心与第二关组件
///   （LauncherLevelManager / StagingSystem）能够共存，这里保留原有公开接口，
///   但全部飞行状态改为读取 KspPhysics，避免同一枚火箭被两套物理重复积分。
///
/// 职责：
///   1. 把 KspPhysics 的质量/推力/高度/速度/姿态数据转发给关卡层；
///   2. 使用 AerodynamicsSystem 计算动压，实现 Max Q 过载保护；
///   3. 地面撞击、重力转弯提示、失败事件等第二关玩法判定；
///   4. 在不带 SASController 的场景里提供最简单的姿态回退控制。
///
/// WebGL 优化：
///   Update 内不 new 对象、不拼接字符串；
///   所有失败原因使用 const 字符串，事件只在状态切换时触发。
/// </summary>
[DisallowMultipleComponent]
public sealed class LaunchRocketController : MonoBehaviour
{
    private const float Gravity = 9.81f;
    private const float MaxDeltaTime = 0.05f;
    private const float MaxQThreshold = 45000f;
    private const float GroundAltitude = 0.001f;

    private const string ReasonMaxQ = "动压过高，结构解体";

    [Header("引用（KSP 核心）")]
    [SerializeField] private KspPhysics physics;
    [SerializeField] private AerodynamicsSystem aerodynamics;
    [SerializeField] private SASController sas;

    [Header("Max Q 过载保护")]
    [Tooltip("动压超限后，允许玩家收油门的宽限时间（秒）")]
    [SerializeField] private float maxQGraceSeconds = 1.5f;

    [Tooltip("动压超限时，玩家必须把油门降到该值以下")]
    [SerializeField, Range(0f, 1f)] private float maxQThrottleLimit = 0.7f;

    [Header("姿态回退（场景中没有 SAS 时生效）")]
    [SerializeField] private float fallbackPitchKp = 2f;
    [SerializeField] private float fallbackPitchKd = 1.5f;
    [SerializeField] private float fallbackMaxAngularAcceleration = 8f;

    // ---------------- 运行时状态 ----------------

    private bool isDestroyed;
    private bool hasImpactedGround;
    private float maxQTimer;
    private bool gravityTurnWindowActive;
    private bool hasPitchTarget;
    private float targetPitchAngle;
    private float lastVerticalSpeed;

    // ---------------- 公共只读数据（保持第二关原接口） ----------------

    public AerodynamicsSystem Aerodynamics => aerodynamics;
    public KspPhysics Physics => physics;
    public SASController SAS => sas;

    public float Altitude => physics != null ? physics.Altitude : 0f;
    public float VerticalSpeed => physics != null ? physics.VerticalVelocity : 0f;
    public float HorizontalSpeed => physics != null ? physics.HorizontalVelocity : 0f;
    public float TotalSpeed => physics != null ? physics.Speed : 0f;

    public float PitchAngle => physics != null ? physics.PitchAngle : 0f;
    public float TargetPitchAngle => targetPitchAngle;
    public float Throttle => physics != null ? physics.Throttle : 0f;

    public float DryMass => physics != null ? physics.Mass : 0f;
    public float CurrentFuel => physics != null ? physics.CurrentFuel : 0f;
    public float CurrentMass => physics != null ? physics.Mass : 0.001f;

    public float Fuel01
    {
        get
        {
            if (physics == null) return 0f;
            float capacity = physics.CurrentFuelCapacity;
            return capacity > 0.0001f ? Mathf.Clamp01(physics.CurrentFuel / capacity) : 0f;
        }
    }

    public float CurrentThrust => physics != null ? physics.CurrentThrust : 0f;

    public float ThrustToWeightRatio => physics != null ? physics.ThrustToWeightRatio : 0f;

    /// <summary>教学/遥测用标量加速度：(Thrust - Drag) / Mass - g。</summary>
    public float CurrentAcceleration
    {
        get
        {
            if (physics == null) return 0f;
            float mass = Mathf.Max(physics.Mass, 0.001f);
            return (physics.CurrentThrust - DragForce) / mass - Gravity;
        }
    }

    public float DynamicPressure =>
        aerodynamics != null
            ? aerodynamics.DynamicPressure
            : (physics != null ? physics.DynamicPressure : 0f);

    public float DragForce =>
        aerodynamics != null
            ? aerodynamics.DragForce
            : (physics != null ? physics.DragForce : 0f);

    public bool IsMaxQExceeded =>
        aerodynamics != null
            ? aerodynamics.IsMaxQExceeded()
            : DynamicPressure > MaxQThreshold;

    public bool IsLaunched => physics != null && physics.HasLaunched;
    public bool IsDestroyed => isDestroyed;
    public bool HasImpactedGround => hasImpactedGround;
    public bool IsFuelExhausted => physics != null && physics.CurrentFuel <= 0.0001f;

    /// <summary>是否处于 10 km ~ 25 km 的重力转向建议区间。</summary>
    public bool IsInGravityTurnWindow => Altitude >= 10000f && Altitude <= 25000f;

    public int RecommendedPitchMin => IsInGravityTurnWindow ? 10 : 0;
    public int RecommendedPitchMax => IsInGravityTurnWindow ? 30 : 0;

    // ---------------- 事件 ----------------

    /// <summary>火箭结构损坏时触发，参数为失败原因。仅在失败时触发一次。</summary>
    public event Action<string> OnRocketDestroyed;

    /// <summary>重力转向提示：进入 10~25 km 发送 (10, 30)，离开发送 (0, 0)。</summary>
    public event Action<int, int> OnGravityTurnHint;

    // ---------------- Unity 生命周期 ----------------

    private void Awake()
    {
        if (physics == null) physics = GetComponent<KspPhysics>();
        if (aerodynamics == null) aerodynamics = GetComponent<AerodynamicsSystem>();
        if (sas == null) sas = GetComponent<SASController>();

        targetPitchAngle = physics != null ? physics.PitchAngle : 0f;

        if (physics == null)
        {
            Debug.LogError("LaunchRocketController: 缺少 KspPhysics，第二关无法飞行。");
            enabled = false;
        }
    }

    private void Update()
    {
        if (physics == null) return;

        float dt = Mathf.Min(Time.deltaTime, MaxDeltaTime);
        if (dt <= 0f) return;

        // 动压仪表：AerodynamicsSystem 没有自己的 Update，由这里每帧推送一次。
        if (aerodynamics != null)
        {
            aerodynamics.Evaluate(Altitude, TotalSpeed, physics.DragCoefficient, 1f);
        }

        if (physics.HasLaunched)
        {
            CheckMaxQ(dt);
            CheckGroundImpact();
            UpdateGravityTurnHint();

            if (hasPitchTarget && sas == null)
            {
                ApplyFallbackPitch(dt);
            }
        }
        else
        {
            maxQTimer = 0f;
        }

        lastVerticalSpeed = physics.VerticalVelocity;
    }

    // ---------------- 外部控制接口 ----------------

    /// <summary>开始飞行。由 LaunchLevelManager 在倒计时结束时调用。</summary>
    public bool BeginFlight()
    {
        if (physics == null || isDestroyed) return false;
        if (physics.CurrentFuel <= 0.0001f) return false;

        hasImpactedGround = false;
        maxQTimer = 0f;
        lastVerticalSpeed = 0f;
        gravityTurnWindowActive = false;

        return physics.Launch();
    }

    /// <summary>停止物理更新，用于成功/失败后冻结火箭。</summary>
    public void StopFlight()
    {
        if (physics != null) physics.StopFlight();
    }

    /// <summary>设置油门 0~1（转发给 KspPhysics）。</summary>
    public void SetThrottle(float value)
    {
        if (physics != null) physics.SetThrottle(value);
    }

    /// <summary>
    /// 设置目标倾角（度）。场景里挂了 SAS 时由 SASController 接管姿态，
    /// 这里只在没有 SAS 的情况下做最简单的 PD 回退。
    /// </summary>
    public void SetPitch(float angle)
    {
        if (physics == null) return;

        targetPitchAngle = Mathf.Clamp(angle, -physics.MaxPitchAngle, physics.MaxPitchAngle);
        hasPitchTarget = true;
    }

    /// <summary>结构解体：停止飞行并广播失败原因。</summary>
    public void DestroyRocket(string reason)
    {
        if (isDestroyed) return;

        isDestroyed = true;
        SetThrottle(0f);
        StopFlight();

        if (OnRocketDestroyed != null)
        {
            OnRocketDestroyed(reason);
        }
    }

    /// <summary>
    /// 保留第二关原本的接口。KspPhysics 的分级质量由 StageSpec 管理，
    /// 因此这里不直接改干质量，返回 0。
    /// </summary>
    public float RemoveDryMassFraction(float fraction)
    {
        return 0f;
    }

    /// <summary>抛整流罩后降低阻力系数（转发给 KspPhysics）。</summary>
    public void ReduceDragCoefficient(float factor)
    {
        if (physics != null) physics.ReduceDragCoefficient(factor);
    }

    // ---------------- 内部判定 ----------------

    private void CheckMaxQ(float dt)
    {
        bool overLimit = aerodynamics != null
            ? aerodynamics.IsMaxQExceeded()
            : DynamicPressure > MaxQThreshold;

        if (overLimit && physics.Throttle > maxQThrottleLimit)
        {
            maxQTimer += dt;
            if (maxQTimer >= maxQGraceSeconds)
            {
                DestroyRocket(ReasonMaxQ);
            }
        }
        else
        {
            maxQTimer = 0f;
        }
    }

    private void CheckGroundImpact()
    {
        if (hasImpactedGround) return;

        // KspPhysics 在高度 <= 0 时会把垂直速度清零；
        // 因此用上一帧的下降速度判断是否真的撞地。
        if (physics.Altitude <= GroundAltitude && lastVerticalSpeed < -1f)
        {
            hasImpactedGround = true;
        }
    }

    private void UpdateGravityTurnHint()
    {
        bool inWindow = IsInGravityTurnWindow;
        if (inWindow == gravityTurnWindowActive) return;

        gravityTurnWindowActive = inWindow;

        if (OnGravityTurnHint != null)
        {
            OnGravityTurnHint(inWindow ? 10 : 0, inWindow ? 30 : 0);
        }
    }

    private void ApplyFallbackPitch(float dt)
    {
        float error = Mathf.DeltaAngle(physics.PitchAngle, targetPitchAngle);
        float acceleration = error * fallbackPitchKp - physics.PitchAngularVelocity * fallbackPitchKd;
        acceleration = Mathf.Clamp(
            acceleration,
            -fallbackMaxAngularAcceleration,
            fallbackMaxAngularAcceleration);

        physics.ApplyAttitudeCommand(acceleration, dt);
    }
}

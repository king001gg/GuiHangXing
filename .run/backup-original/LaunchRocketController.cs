using System;
using UnityEngine;

/// <summary>
/// 第二关火箭核心控制器：
/// - 质量/燃料/推力实时更新；
/// - 二维速度积分（水平/垂直）；
/// - 重力转向提示；
/// - Max Q 动压结构过载判定；
/// - 通过 Transform.Translate 更新表现位置，不使用 Rigidbody。
///
/// 坐标约定：
///   0°   = 竖直向上
///   正角度 = 向右（东）倾斜
///   水平速度可正可负
///
/// WebGL 优化：
/// - Update 内不创建字符串、不 new 数组/List；
/// - UI 通知使用 event + int 参数，事件只在进入/离开重力转弯窗口时触发；
/// - 所有物理量使用 float，重力等常量使用 const。
/// </summary>
[DisallowMultipleComponent]
public sealed class LaunchRocketController : MonoBehaviour
{
    private const float Gravity = 9.81f;
    private const float MinDryMass = 1000f;
    private const float MaxDeltaTime = 0.05f;

    private const string ReasonMaxQ = "动压过高，结构解体";

    [Header("引用")]
    [SerializeField] private AerodynamicsSystem aerodynamics;

    [Header("质量与推进")]
    [Tooltip("结构干质量（kg）")]
    [SerializeField] private float dryMass = 30000f;

    [Tooltip("初始燃料质量（kg）")]
    [SerializeField] private float initialFuelMass = 55000f;

    [Tooltip("满油门推力（N）")]
    [SerializeField] private float maxThrust = 8000000f;

    [Tooltip("满油门燃料消耗率（kg/s）")]
    [SerializeField] private float fuelBurnRate = 900f;

    [Header("气动参数")]
    [Tooltip("当前综合阻力系数")]
    [SerializeField] private float dragCoefficient = 0.45f;

    [Tooltip("迎风面积（m²）")]
    [SerializeField] private float crossSectionArea = 3.2f;

    [Header("姿态控制")]
    [Tooltip("最大机械倾角（度）")]
    [SerializeField] private float maxPitchAngle = 85f;

    [Tooltip("姿态角跟踪速度（度/秒）")]
    [SerializeField] private float pitchTrackingRate = 15f;

    [Tooltip("1 物理米对应的场景单位")]
    [SerializeField] private float worldUnitsPerMeter = 0.001f;

    [Header("Max Q 过载保护")]
    [Tooltip("动压超限后，允许玩家收油门的宽限时间（秒）")]
    [SerializeField] private float maxQGraceSeconds = 1.5f;

    [Tooltip("动压超限时，玩家必须把油门降到该值以下")]
    [SerializeField, Range(0f, 1f)] private float maxQThrottleLimit = 0.7f;

    // ---------------- 运行时状态 ----------------

    private float currentFuel;
    private float throttle = 1f;

    private float targetPitchAngle;
    private float pitchAngle;

    private float altitude;
    private float verticalSpeed;
    private float horizontalSpeed;

    private float currentThrust;
    private float currentAcceleration;

    private bool isLaunched;
    private bool isDestroyed;
    private bool hasImpactedGround;
    private float maxQTimer;
    private bool gravityTurnWindowActive;

    private Quaternion launchRotation;

    // ---------------- 公共只读属性 ----------------

    public AerodynamicsSystem Aerodynamics => aerodynamics;

    public float Altitude => altitude;
    public float VerticalSpeed => verticalSpeed;
    public float HorizontalSpeed => horizontalSpeed;
    public float TotalSpeed =>
        Mathf.Sqrt(horizontalSpeed * horizontalSpeed + verticalSpeed * verticalSpeed);

    public float PitchAngle => pitchAngle;
    public float TargetPitchAngle => targetPitchAngle;
    public float Throttle => throttle;

    public float DryMass => dryMass;
    public float CurrentFuel => currentFuel;
    public float CurrentMass => Mathf.Max(dryMass + currentFuel, 0.001f);
    public float Fuel01 => initialFuelMass > 0f
        ? Mathf.Clamp01(currentFuel / initialFuelMass)
        : 0f;

    public float CurrentThrust => currentThrust;
    public float ThrustToWeightRatio =>
        CurrentMass > 0.001f ? currentThrust / (CurrentMass * Gravity) : 0f;

    /// <summary>
    /// 教学/遥测用标量加速度。
    /// 公式：(Thrust - Drag) / Mass - g。
    /// 实际飞行使用水平/垂直分量积分，方向由俯仰角决定。
    /// </summary>
    public float CurrentAcceleration => currentAcceleration;

    public float DynamicPressure =>
        aerodynamics != null ? aerodynamics.DynamicPressure : 0f;

    public float DragForce =>
        aerodynamics != null ? aerodynamics.DragForce : 0f;

    public bool IsMaxQExceeded =>
        aerodynamics != null && aerodynamics.IsMaxQExceeded();

    public bool IsLaunched => isLaunched;
    public bool IsDestroyed => isDestroyed;
    public bool HasImpactedGround => hasImpactedGround;
    public bool IsFuelExhausted => currentFuel <= 0.0001f;

    /// <summary>是否处于 10 km ~ 25 km 的重力转向建议区间。</summary>
    public bool IsInGravityTurnWindow =>
        altitude >= 10000f && altitude <= 25000f;

    /// <summary>建议最小倾角（度）。</summary>
    public int RecommendedPitchMin => IsInGravityTurnWindow ? 10 : 0;

    /// <summary>建议最大倾角（度）。</summary>
    public int RecommendedPitchMax => IsInGravityTurnWindow ? 30 : 0;

    // ---------------- 事件 ----------------

    /// <summary>火箭结构损坏时触发，参数为失败原因。仅在失败时触发一次。</summary>
    public event Action<string> OnRocketDestroyed;

    /// <summary>
    /// 重力转向提示事件。
    /// 进入 10~25 km 时发送 (10, 30)，离开时发送 (0, 0)。
    /// 不传字符串，UI 可在事件回调里使用预缓存的提示文本。
    /// </summary>
    public event Action<int, int> OnGravityTurnHint;

    // ---------------- Unity 生命周期 ----------------

    private void Awake()
    {
        if (aerodynamics == null)
        {
            aerodynamics = GetComponent<AerodynamicsSystem>();
        }

        currentFuel = Mathf.Max(0f, initialFuelMass);
        pitchAngle = 0f;
        targetPitchAngle = 0f;
        launchRotation = transform.rotation;
    }

    private void Update()
    {
        if (!isLaunched || isDestroyed) return;

        float dt = Mathf.Min(Time.deltaTime, MaxDeltaTime);
        if (dt <= 0f) return;

        UpdatePitch(dt);
        UpdatePropulsion(dt);
        UpdateAerodynamics();
        IntegrateMotion(dt);
        CheckMaxQ(dt);
        UpdateGravityTurnHint();
        UpdateVisualTransform(dt);
    }

    // ---------------- 外部控制接口 ----------------

    /// <summary>开始飞行。由 LaunchLevelManager 在倒计时结束时调用。</summary>
    public bool BeginFlight()
    {
        if (isDestroyed) return false;
        if (currentFuel <= 0.0001f) return false;

        isLaunched = true;
        hasImpactedGround = false;
        maxQTimer = 0f;
        throttle = Mathf.Clamp01(throttle);
        return true;
    }

    /// <summary>停止物理更新，用于成功/失败后冻结火箭。</summary>
    public void StopFlight()
    {
        isLaunched = false;
        currentThrust = 0f;
    }

    /// <summary>设置油门 0~1。</summary>
    public void SetThrottle(float value)
    {
        throttle = Mathf.Clamp01(value);
    }

    /// <summary>设置目标倾角（度）。实际角度会按 pitchTrackingRate 平滑跟上。</summary>
    public void SetPitch(float angle)
    {
        targetPitchAngle = Mathf.Clamp(angle, -maxPitchAngle, maxPitchAngle);
    }

    /// <summary>
    /// 结构解体。使用字符串常量作为原因；失败路径不在每帧热路径中。
    /// 不直接 Destroy 对象，让 UI/特效订阅事件处理表现。
    /// </summary>
    public void DestroyRocket(string reason)
    {
        if (isDestroyed) return;

        isDestroyed = true;
        isLaunched = false;
        currentThrust = 0f;
        throttle = 0f;

        if (OnRocketDestroyed != null)
        {
            OnRocketDestroyed(reason);
        }
    }

    /// <summary>扣除一定比例的干质量，例如分离助推器/级间分离。</summary>
    public float RemoveDryMassFraction(float fraction)
    {
        if (fraction <= 0f) return 0f;

        float removed = dryMass * Mathf.Clamp01(fraction);
        dryMass = Mathf.Max(MinDryMass, dryMass - removed);
        return removed;
    }

    /// <summary>抛整流罩后降低阻力系数。</summary>
    public void ReduceDragCoefficient(float factor)
    {
        dragCoefficient = Mathf.Max(0.01f, dragCoefficient * Mathf.Clamp01(factor));
    }

    // ---------------- 内部物理 ----------------

    private void UpdatePitch(float dt)
    {
        pitchAngle = Mathf.MoveTowards(
            pitchAngle,
            targetPitchAngle,
            pitchTrackingRate * dt);

        pitchAngle = Mathf.Clamp(pitchAngle, -maxPitchAngle, maxPitchAngle);
    }

    /// <summary>
    /// 推进与质量更新：
    /// 1. 消耗燃料；
    /// 2. 总质量 = 干质量 + 剩余燃料；
    /// 3. 当前推力 = 满推力 * 油门。
    /// </summary>
    private void UpdatePropulsion(float dt)
    {
        float effectiveThrottle = Mathf.Clamp01(throttle);

        if (currentFuel <= 0.0001f || effectiveThrottle <= 0.0001f)
        {
            currentThrust = 0f;
            return;
        }

        float burned = fuelBurnRate * effectiveThrottle * dt;
        if (burned > currentFuel) burned = currentFuel;

        currentFuel -= burned;
        if (currentFuel < 0f) currentFuel = 0f;

        currentThrust = currentFuel > 0.0001f
            ? maxThrust * effectiveThrottle
            : 0f;
    }

    private void UpdateAerodynamics()
    {
        if (aerodynamics == null) return;

        float speed = TotalSpeed;
        aerodynamics.Evaluate(altitude, speed, dragCoefficient, crossSectionArea);
    }

    /// <summary>
    /// 二维运动积分：
    /// 水平加速度 = 推力水平分量 - 阻力水平分量
    /// 垂直加速度 = 推力垂直分量 - 阻力垂直分量 - g
    ///
    /// 阻力方向始终与速度方向相反，因此用速度分量归一化后做减法。
    /// </summary>
    private void IntegrateMotion(float dt)
    {
        float speed = TotalSpeed;
        float pitchRadians = pitchAngle * Mathf.Deg2Rad;

        float mass = CurrentMass;
        float thrustAcceleration = currentThrust / mass;
        float dragAcceleration = DragForce / mass;

        float accelerationX = Mathf.Sin(pitchRadians) * thrustAcceleration;
        float accelerationY = Mathf.Cos(pitchRadians) * thrustAcceleration - Gravity;

        if (speed > 0.01f)
        {
            float inverseSpeed = 1f / speed;
            accelerationX -= dragAcceleration * horizontalSpeed * inverseSpeed;
            accelerationY -= dragAcceleration * verticalSpeed * inverseSpeed;
        }

        // 用户要求的 HUD 标量加速度公式。
        currentAcceleration = (currentThrust - DragForce) / mass - Gravity;

        horizontalSpeed += accelerationX * dt;
        verticalSpeed += accelerationY * dt;

        altitude += verticalSpeed * dt;

        if (altitude <= 0f)
        {
            altitude = 0f;
            if (verticalSpeed < 0f)
            {
                verticalSpeed = 0f;
                hasImpactedGround = true;
            }
        }
    }

    /// <summary>
    /// Max Q 结构保护：
    /// 动压超限时给玩家一个短暂宽限窗口，要求油门降到 maxQThrottleLimit 以下；
    /// 超时仍未收油门则解体。
    /// </summary>
    private void CheckMaxQ(float dt)
    {
        if (aerodynamics == null) return;

        if (aerodynamics.IsMaxQExceeded() && throttle > maxQThrottleLimit)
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

    /// <summary>
    /// 高度 10~25 km 时通知 UI 可以开始重力转向。
    /// 只在进入/退出时触发事件，避免每帧发消息。
    /// </summary>
    private void UpdateGravityTurnHint()
    {
        bool inWindow = IsInGravityTurnWindow;
        if (inWindow == gravityTurnWindowActive) return;

        gravityTurnWindowActive = inWindow;

        if (OnGravityTurnHint != null)
        {
            OnGravityTurnHint(
                inWindow ? 10 : 0,
                inWindow ? 30 : 0);
        }
    }

    /// <summary>
    /// 使用 Transform.Translate 做表现位移，满足“无 Rigidbody”的约束。
    /// 位置只做可视化，物理高度/速度仍然由上面的标量积分维护。
    /// </summary>
    private void UpdateVisualTransform(float dt)
    {
        float deltaX = horizontalSpeed * worldUnitsPerMeter * dt;
        float deltaY = verticalSpeed * worldUnitsPerMeter * dt;

        transform.Translate(deltaX, deltaY, 0f, Space.World);
        transform.rotation = launchRotation * Quaternion.Euler(0f, 0f, -pitchAngle);
    }
}

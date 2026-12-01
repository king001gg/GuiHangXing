using System;
using UnityEngine;

/// <summary>SAS 工作模式。</summary>
public enum SASMode
{
    Manual,       // 关闭自动稳定，直接接受玩家输入
    HoldAttitude, // 锁定当前姿态
    Prograde,     // 指向顺行方向
    Retrograde,   // 指向逆行方向
    Horizon       // 指向当前地平线/东向水平
}

/// <summary>
/// KSP 风格姿态稳定系统。
///
/// 控制器使用 PD：
///   torque = Kp * angleError - Kd * angularVelocity
///
/// 执行机构分为：
/// 1. TVC：只在发动机工作时有效，推力 × 力臂 × sin(最大摆角)；
/// 2. 动量轮：不依赖发动机，但消耗电池。
///
/// 最终力矩通过转动惯量换算为角加速度，交给 KspPhysics 做无刚体积分。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class SASController : MonoBehaviour
{
    private static readonly string[] ModeLabels =
    {
        "手动", "锁定姿态", "顺行", "逆行", "地平线"
    };

    [Header("引用")]
    [SerializeField] private KspPhysics physics;

    [Header("PD 参数（角加速度域）")]
    [Tooltip("比例增益，单位：度/秒² / 度误差")]
    [SerializeField] private float kp = 1.5f;

    [Tooltip("微分增益，单位：度/秒² / (度/秒)")]
    [SerializeField] private float kd = 0.9f;

    [Tooltip("最大角加速度（度/秒²）")]
    [SerializeField] private float maxAngularAccelerationDeg = 20f;

    [Tooltip("火箭绕俯仰轴的转动惯量（kg·m²）")]
    [SerializeField] private float inertiaKgM2 = 120000f;

    [Header("TVC 推力矢量")]
    [Tooltip("TVC 力臂（m）")]
    [SerializeField] private float tvcLeverArmMeters = 16f;

    [Tooltip("最大推力矢量摆角（度）")]
    [SerializeField] private float maxTvcGimbalDegrees = 5f;

    [Tooltip("TVC 可用力矩上限（N·m），防止数值过大")]
    [SerializeField] private float tvcTorqueLimitNm = 700000f;

    [Header("动量轮")]
    [SerializeField] private float reactionWheelMaxTorqueNm = 30000f;

    [Tooltip("满动量轮力矩时每秒消耗的电池比例")]
    [SerializeField] private float batteryDrainPerSecond = 0.05f;

    [Header("手动控制")]
    [Tooltip("手动模式最大角加速度")]
    [SerializeField] private float manualAngularAccelerationDeg = 7f;

    [SerializeField] private bool readLegacyInput = true;
    [SerializeField] private KeyCode cycleModeKey = KeyCode.T;

    [Header("初始状态")]
    [SerializeField] private SASMode initialMode = SASMode.HoldAttitude;
    [SerializeField, Range(0f, 1f)] private float initialBattery = 1f;

    private SASMode mode;
    private float holdPitch;
    private float manualInput;
    private float battery01;
    private float currentTargetPitch;
    private float lastTvcTorque;
    private float lastWheelTorque;

    public SASMode CurrentMode => mode;
    public float Battery01 => battery01;
    public float CurrentTargetPitch => currentTargetPitch;
    public float LastTvcTorque => lastTvcTorque;
    public float LastWheelTorque => lastWheelTorque;
    public bool HasReactionWheelPower => battery01 > 0.0001f;

    public event Action<SASMode> OnModeChanged;

    private void Awake()
    {
        if (physics != null)
        {
            holdPitch = physics.PitchAngle;
        }
        battery01 = Mathf.Clamp01(initialBattery);
        mode = initialMode;
        currentTargetPitch = physics != null ? physics.PitchAngle : 0f;
    }

    private void Update()
    {
        if (physics == null) return;

        if (Input.GetKeyDown(cycleModeKey))
        {
            CycleMode();
        }

        if (readLegacyInput && mode == SASMode.Manual)
        {
            // 旧 Input 系统足够本项目使用；触屏可直接调用 SetManualInput。
            manualInput = Input.GetAxisRaw("Horizontal");
        }

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        if (mode == SASMode.Manual)
        {
            UpdateManual(dt);
            return;
        }

        UpdateAutoPilot(dt);
    }

    // ---------------- 对外接口 ----------------

    public void SetMode(SASMode newMode)
    {
        if (mode == newMode) return;

        mode = newMode;
        manualInput = 0f;

        if (mode == SASMode.HoldAttitude && physics != null)
        {
            holdPitch = physics.PitchAngle;
        }

        if (OnModeChanged != null) OnModeChanged(mode);
    }

    public void CycleMode()
    {
        int next = ((int)mode + 1) % 5;
        SetMode((SASMode)next);
    }

    public void SetManualInput(float input)
    {
        manualInput = Mathf.Clamp(input, -1f, 1f);
    }

    public string GetModeLabel()
    {
        return ModeLabels[Mathf.Clamp((int)mode, 0, ModeLabels.Length - 1)];
    }

    // ---------------- 控制实现 ----------------

    private void UpdateManual(float dt)
    {
        float desiredAngularAcceleration = manualInput * manualAngularAccelerationDeg;

        // 手动模式仍然消耗动量轮电量，TVC 关闭。
        if (Mathf.Abs(manualInput) > 0.01f)
        {
            battery01 = Mathf.Max(0f, battery01 - Mathf.Abs(manualInput) * batteryDrainPerSecond * dt);
        }

        lastTvcTorque = 0f;
        lastWheelTorque = desiredAngularAcceleration * Mathf.Deg2Rad * inertiaKgM2;
        physics.ApplyAttitudeCommand(desiredAngularAcceleration, dt);
    }

    private void UpdateAutoPilot(float dt)
    {
        float target = ComputeTargetPitch();
        currentTargetPitch = target;

        float error = Mathf.DeltaAngle(physics.PitchAngle, target);
        float angularVelocity = physics.PitchAngularVelocity;

        // PD 输出角加速度（先不区分执行机构）。
        float desiredAngularAcceleration = kp * error - kd * angularVelocity;
        desiredAngularAcceleration = Mathf.Clamp(
            desiredAngularAcceleration,
            -maxAngularAccelerationDeg,
            maxAngularAccelerationDeg);

        // 转成力矩：tau = I * alpha，角加速度用弧度。
        float desiredTorque = desiredAngularAcceleration * Mathf.Deg2Rad * inertiaKgM2;

        // 1) TVC 优先使用，只有发动机工作时可用。
        float tvcAvailable = 0f;
        if (physics.IsEngineOn && physics.CurrentThrust > 0.01f)
        {
            float gimbalRad = maxTvcGimbalDegrees * Mathf.Deg2Rad;
            tvcAvailable = physics.CurrentThrust * tvcLeverArmMeters * Mathf.Sin(gimbalRad);
            tvcAvailable = Mathf.Min(tvcAvailable, tvcTorqueLimitNm);
        }

        float tvcTorque = Mathf.Clamp(desiredTorque, -tvcAvailable, tvcAvailable);

        // 2) 剩余部分交给动量轮，同时检查电池余量。
        float wheelDemand = desiredTorque - tvcTorque;
        float batteryFactor = battery01 > 0.0001f ? 1f : 0f;
        float wheelTorque = Mathf.Clamp(
            wheelDemand * batteryFactor,
            -reactionWheelMaxTorqueNm,
            reactionWheelMaxTorqueNm);

        float totalTorque = tvcTorque + wheelTorque;
        float actualAngularAcceleration = (totalTorque / inertiaKgM2) * Mathf.Rad2Deg;
        actualAngularAcceleration = Mathf.Clamp(
            actualAngularAcceleration,
            -maxAngularAccelerationDeg,
            maxAngularAccelerationDeg);

        // 3) 电池消耗只与动量轮实际出力有关。
        if (battery01 > 0f && reactionWheelMaxTorqueNm > 0.001f)
        {
            float torqueRatio = Mathf.Abs(wheelTorque) / reactionWheelMaxTorqueNm;
            battery01 = Mathf.Max(0f, battery01 - torqueRatio * batteryDrainPerSecond * dt);
        }

        lastTvcTorque = tvcTorque;
        lastWheelTorque = wheelTorque;

        // 4) 交给 KspPhysics 做 Transform/角度积分，不施加刚体力。
        physics.ApplyAttitudeCommand(actualAngularAcceleration, dt);
    }

    private float ComputeTargetPitch()
    {
        switch (mode)
        {
            case SASMode.HoldAttitude:
                return holdPitch;

            case SASMode.Prograde:
                // atan2(水平速度, 垂直速度)：0° 竖直向上，90° 水平向东。
                return Mathf.Atan2(physics.HorizontalVelocity, physics.VerticalVelocity) * Mathf.Rad2Deg;

            case SASMode.Retrograde:
                return NormalizeAngle(
                    Mathf.Atan2(physics.HorizontalVelocity, physics.VerticalVelocity) * Mathf.Rad2Deg + 180f);

            case SASMode.Horizon:
                return 90f;

            default:
                return physics.PitchAngle;
        }
    }

    private static float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }

    private void OnValidate()
    {
        if (kp < 0f) kp = 0f;
        if (kd < 0f) kd = 0f;
        if (maxAngularAccelerationDeg < 0f) maxAngularAccelerationDeg = 0f;
        if (inertiaKgM2 < 1f) inertiaKgM2 = 1f;
        if (tvcLeverArmMeters < 0f) tvcLeverArmMeters = 0f;
        if (maxTvcGimbalDegrees < 0f) maxTvcGimbalDegrees = 0f;
        if (reactionWheelMaxTorqueNm < 0f) reactionWheelMaxTorqueNm = 0f;
        if (batteryDrainPerSecond < 0f) batteryDrainPerSecond = 0f;
        if (manualAngularAccelerationDeg < 0f) manualAngularAccelerationDeg = 0f;
    }
}

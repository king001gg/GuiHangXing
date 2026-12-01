using System;
using UnityEngine;

/// <summary>
/// 火箭核心物理与 Delta-V 计算。
///
/// 设计原则：
/// 1. 不使用 Rigidbody / 物理引擎，所有加速度由数学公式计算后直接积分；
/// 2. 位置、速度、姿态全部使用标量/值类型，不产生每帧托管分配；
/// 3. 大气、重力、质量、Delta-V 均使用游戏化调优常量，不引入真实地球数据表；
/// 4. 分级质量按“当前级 + 所有上面级”计算，保证齐奥尔科夫斯基公式成立。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class KspPhysics : MonoBehaviour
{
    [Serializable]
    public class StageSpec
    {
        [Tooltip("级名称，用于 HUD 分级堆栈显示")]
        public string displayName = "一级";

        [Tooltip("该级结构干质量（kg），最后一级应包含载荷质量")]
        [Min(0f)] public float dryMass = 5000f;

        [Tooltip("该级满燃料质量（kg）")]
        [Min(0f)] public float fuelMass = 60000f;

        [Tooltip("该级真空/海平面平均推力（N）")]
        [Min(0f)] public float thrust = 8000000f;

        [Tooltip("比冲 Isp（s）")]
        [Min(0.1f)] public float specificImpulse = 300f;

        [Tooltip("满推力燃料消耗率（kg/s）。填 0 时自动按 thrust / (Isp * g) 推导")]
        [Min(0f)] public float fuelBurnRate = 0f;

        [Tooltip("最小节流阀，0 表示可完全关机")]
        [Range(0f, 1f)] public float minThrottle = 0f;
    }

    [Header("火箭分级（从下到上，最后一级包含载荷）")]
    [SerializeField] private StageSpec[] stages = new StageSpec[1];

    [Header("环境与游戏化常量")]
    [Tooltip("重力加速度 g（m/s²）")]
    [SerializeField] private float gravity = 9.81f;

    [Tooltip("海平面大气密度（kg/m³）")]
    [SerializeField] private float seaLevelDensity = 1.225f;

    [Tooltip("大气标高（m），密度按 exp(-高度/标高) 衰减")]
    [SerializeField] private float scaleHeight = 8500f;

    [Tooltip("大气层顶（m）。超过该高度后密度视为 0")]
    [SerializeField] private float atmosphereHeight = 70000f;

    [Tooltip("综合阻力系数（已并入参考面积，量纲视为 m²）")]
    [SerializeField] private float dragCoefficient = 0.5f;

    [Header("姿态与表现")]
    [Tooltip("机械俯仰角限制（度）。0 为竖直，正值为向东倾斜")]
    [Range(0f, 180f)] [SerializeField] private float maxPitchAngle = 180f;

    [Tooltip("1 物理米对应的场景单位。0.001 表示 100 km = 100 场景单位")]
    [SerializeField] private float worldUnitsPerMeter = 0.001f;

    [Tooltip("位置平滑系数，越大越贴近物理位置")]
    [SerializeField] private float positionSmoothing = 20f;

    [Tooltip("姿态平滑系数，越大越跟手")]
    [SerializeField] private float rotationSmoothing = 20f;

    // ---------------- 运行时状态 ----------------

    private int activeStageIndex;
    private float activeFuel;
    private float massAboveActive;
    private float currentMass;

    private float altitude;
    private float downrange;
    private float horizontalVelocity;
    private float verticalVelocity;

    // pitchAngle：0 = 竖直向上，+90 = 向东水平，-90 = 向西水平
    private float pitchAngle;
    private float pitchAngularVelocity; // 度/秒

    private float throttle = 1f;
    private float currentThrust;
    private bool hasLaunched;
    private bool engineOn;
    private bool flameOutRaised;

    private float atmosphereDensity;
    private float dynamicPressure;
    private float dragForce;

    private float currentStageFullDeltaV;
    private float totalDeltaV;

    // 起飞位姿缓存，避免每帧读取 Transform。
    private Vector3 launchPosition;
    private Quaternion launchRotation;

    // ---------------- 公共只读数据 ----------------

    public int StageCount => stages != null ? stages.Length : 0;
    public int ActiveStageIndex => activeStageIndex;
    public bool IsLastStage => activeStageIndex >= StageCount - 1;
    public bool HasLaunched => hasLaunched;
    public bool IsEngineOn => engineOn;

    public float Mass => currentMass;
    public float CurrentFuel => activeFuel;
    public float CurrentFuelCapacity =>
        stages != null && activeStageIndex >= 0 && activeStageIndex < stages.Length
            ? stages[activeStageIndex].fuelMass
            : 0f;

    public float CurrentThrust => currentThrust;
    public float Throttle => throttle;
    public float ThrustToWeightRatio =>
        currentMass > 0.0001f ? currentThrust / (currentMass * gravity) : 0f;

    public float Altitude => altitude;
    public float Downrange => downrange;
    public float VerticalVelocity => verticalVelocity;
    public float HorizontalVelocity => horizontalVelocity;
    public float Speed =>
        Mathf.Sqrt(horizontalVelocity * horizontalVelocity + verticalVelocity * verticalVelocity);

    public float PitchAngle => pitchAngle;
    public float PitchAngularVelocity => pitchAngularVelocity;
    public float MaxPitchAngle => maxPitchAngle;

    public float Gravity => gravity;
    public float WorldUnitsPerMeter => worldUnitsPerMeter;
    public float AtmosphereHeight => atmosphereHeight;
    public float DragCoefficient => dragCoefficient;

    public float AtmosphereDensity => atmosphereDensity;
    public float DynamicPressure => dynamicPressure;
    public float DragForce => dragForce;

    /// <summary>当前级在满燃料时的完整 Delta-V（m/s）。</summary>
    public float CurrentStageFullDeltaV => currentStageFullDeltaV;

    /// <summary>当前级剩余燃料对应的 Delta-V（m/s）。</summary>
    public float CurrentStageDeltaVRemaining
    {
        get
        {
            StageSpec stage = GetActiveStage();
            if (stage == null || stage.specificImpulse <= 0.1f) return 0f;
            if (currentMass <= 0.001f || activeFuel <= 0.001f) return 0f;

            float dryMassNow = currentMass - activeFuel;
            if (dryMassNow <= 0.001f) return 0f;

            // Tsiolkovsky：dv = Isp * g * ln(wet / dry)
            return stage.specificImpulse * gravity * Mathf.Log(currentMass / dryMassNow);
        }
    }

    /// <summary>全火箭所有级 Delta-V 之和（m/s）。</summary>
    public float TotalDeltaV => totalDeltaV;

    // ---------------- 事件 ----------------

    /// <summary>新的一级被激活时触发，参数为级索引。事件只在级切换时触发。</summary>
    public event Action<int> OnStageActivated;

    /// <summary>当前级燃料耗尽时触发一次。</summary>
    public event Action OnEngineFlameOut;

    // ---------------- Unity 生命周期 ----------------

    private void Awake()
    {
        launchPosition = transform.position;
        launchRotation = transform.rotation;
        maxPitchAngle = Mathf.Clamp(maxPitchAngle, 0f, 180f);

        if (stages == null || stages.Length == 0)
        {
            stages = new StageSpec[1];
            stages[0] = new StageSpec();
        }

        activeStageIndex = 0;
        throttle = 1f;
        RecalculateStageMass();
        currentStageFullDeltaV = GetStageFullDeltaV(activeStageIndex);
        totalDeltaV = CalculateTotalDeltaV();
    }

    private void Update()
    {
        if (!hasLaunched) return;

        // 限制单帧步长，避免浏览器切后台再回来时数值爆炸。
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        UpdatePropulsion(dt);
        IntegrateMotion(dt);
    }

    private void LateUpdate()
    {
        if (!hasLaunched) return;
        UpdateVisualTransform();
    }

    // ---------------- 对外控制接口 ----------------

    /// <summary>点火。返回 false 表示当前没有可用燃料。</summary>
    public bool Launch()
    {
        if (hasLaunched) return true;
        if (activeFuel <= 0.001f) return false;

        hasLaunched = true;
        engineOn = true;
        flameOutRaised = false;
        return true;
    }

    /// <summary>
    /// 激活下一级。当前级结构质量和剩余燃料会从总质量中移除，
    /// 上面级作为新的活动级点燃。
    /// </summary>
    public bool AdvanceStage()
    {
        if (!hasLaunched) return false;
        if (activeStageIndex >= stages.Length - 1)
        {
            engineOn = false;
            currentThrust = 0f;
            return false;
        }

        activeStageIndex++;
        engineOn = true;
        throttle = 1f;
        flameOutRaised = false;

        RecalculateStageMass();
        currentStageFullDeltaV = GetStageFullDeltaV(activeStageIndex);
        currentThrust = GetActiveStage().thrust * throttle;

        if (OnStageActivated != null)
        {
            OnStageActivated(activeStageIndex);
        }

        return true;
    }

    /// <summary>设置节流阀，0~1。</summary>
    public void SetThrottle(float value)
    {
        throttle = Mathf.Clamp01(value);
    }

    /// <summary>
    /// 冻结飞行积分。成功/失败结算后由第二关适配层调用，
    /// 让火箭停在当前位置，不再继续消耗燃料和位移。
    /// </summary>
    public void StopFlight()
    {
        hasLaunched = false;
        engineOn = false;
        currentThrust = 0f;
    }

    /// <summary>按比例调整综合阻力系数，例如抛整流罩后降低阻力。</summary>
    public void ReduceDragCoefficient(float factor)
    {
        dragCoefficient = Mathf.Max(0.01f, dragCoefficient * Mathf.Clamp01(factor));
    }

    /// <summary>
    /// SAS 或手动姿态控制器调用。
    /// 只负责把角加速度积分为俯仰角速度/俯仰角，不产生刚体受力。
    /// </summary>
    public void ApplyAttitudeCommand(float angularAccelerationDegPerSecond2, float dt)
    {
        if (dt <= 0f) return;

        pitchAngularVelocity += angularAccelerationDegPerSecond2 * dt;
        pitchAngle += pitchAngularVelocity * dt;
        pitchAngle = Mathf.Clamp(pitchAngle, -maxPitchAngle, maxPitchAngle);

        // 到达机械限位时吸收继续向外的角速度，避免视觉上持续抖动。
        if (Mathf.Abs(pitchAngle) >= maxPitchAngle - 0.001f &&
            Mathf.Sign(pitchAngularVelocity) == Mathf.Sign(pitchAngle))
        {
            pitchAngularVelocity = 0f;
        }
    }

    public StageSpec GetStage(int index)
    {
        if (stages == null || index < 0 || index >= stages.Length) return null;
        return stages[index];
    }

    public string GetStageDisplayName(int index)
    {
        StageSpec stage = GetStage(index);
        return stage != null ? stage.displayName : "Stage " + index;
    }

    /// <summary>指定高度的大气密度（kg/m³）。地图轨迹预测也会调用。</summary>
    public float GetDensityAtAltitude(float sampleAltitude)
    {
        if (sampleAltitude >= atmosphereHeight) return 0f;
        if (sampleAltitude < 0f) sampleAltitude = 0f;
        return seaLevelDensity * Mathf.Exp(-sampleAltitude / scaleHeight);
    }

    // ---------------- 质量 / Delta-V ----------------

    private StageSpec GetActiveStage()
    {
        if (stages == null || activeStageIndex < 0 || activeStageIndex >= stages.Length) return null;
        return stages[activeStageIndex];
    }

    /// <summary>
    /// 重新计算当前总质量。
    /// 总质量 = 当前级干质量 + 当前级剩余燃料 + 所有上面级的干质量与满燃料。
    /// </summary>
    private void RecalculateStageMass()
    {
        massAboveActive = 0f;
        for (int i = activeStageIndex + 1; i < stages.Length; i++)
        {
            massAboveActive += stages[i].dryMass + stages[i].fuelMass;
        }

        StageSpec current = stages[activeStageIndex];
        activeFuel = current.fuelMass;
        currentMass = massAboveActive + current.dryMass + activeFuel;
    }

    /// <summary>
    /// 齐奥尔科夫斯基公式：
    /// Δv = Isp * g * ln(湿质量 / 干质量)
    ///
    /// 对第 i 级来说：
    /// 湿质量 = 第 i 级到最上面级的全部质量（含满燃料）
    /// 干质量 = 烧完第 i 级燃料后的质量（即第 i 级干质量 + 所有上面级质量）
    /// </summary>
    public float GetStageFullDeltaV(int stageIndex)
    {
        if (stages == null || stageIndex < 0 || stageIndex >= stages.Length) return 0f;

        float wetMass = 0f;
        for (int i = stageIndex; i < stages.Length; i++)
        {
            wetMass += stages[i].dryMass + stages[i].fuelMass;
        }

        float dryMass = wetMass - stages[stageIndex].fuelMass;
        float isp = stages[stageIndex].specificImpulse;

        if (wetMass <= 0.001f || dryMass <= 0.001f || isp <= 0.1f) return 0f;
        return isp * gravity * Mathf.Log(wetMass / dryMass);
    }

    private float CalculateTotalDeltaV()
    {
        float sum = 0f;
        for (int i = 0; i < StageCount; i++)
        {
            sum += GetStageFullDeltaV(i);
        }
        return sum;
    }

    // ---------------- 物理积分 ----------------

    /// <summary>
    /// 推进系统：
    /// 1. 根据 Isp 或显式燃料消耗率计算 kg/s；
    /// 2. 扣除燃料与总质量；
    /// 3. 由当前推力得到加速度。
    /// </summary>
    private void UpdatePropulsion(float dt)
    {
        StageSpec stage = GetActiveStage();
        if (stage == null)
        {
            engineOn = false;
            currentThrust = 0f;
            return;
        }

        float effectiveThrottle = Mathf.Clamp(throttle, stage.minThrottle, 1f);

        if (!engineOn || activeFuel <= 0.0001f)
        {
            currentThrust = 0f;
            if (engineOn && activeFuel <= 0.0001f)
            {
                engineOn = false;
                RaiseFlameOut();
            }
            return;
        }

        // 若没有填写显式消耗率，则由 F = mdot * Isp * g 反推 mdot。
        float burnRate = stage.fuelBurnRate;
        if (burnRate <= 0.0001f && stage.specificImpulse > 0.1f)
        {
            burnRate = stage.thrust / (stage.specificImpulse * gravity);
        }

        float burned = burnRate * effectiveThrottle * dt;
        if (burned > activeFuel) burned = activeFuel;

        activeFuel -= burned;
        currentMass = Mathf.Max(0.001f, currentMass - burned);

        currentThrust = stage.thrust * effectiveThrottle;

        if (activeFuel <= 0.0001f)
        {
            activeFuel = 0f;
            engineOn = false;
            currentThrust = 0f;
            RaiseFlameOut();
        }
    }

    private void RaiseFlameOut()
    {
        if (flameOutRaised) return;
        flameOutRaised = true;
        if (OnEngineFlameOut != null) OnEngineFlameOut();
    }

    /// <summary>
    /// 二维运动积分：俯仰角把推力分解为水平/垂直分量，
    /// 再叠加重力与平方阻力，最后使用半隐式欧拉更新速度和位置。
    /// </summary>
    private void IntegrateMotion(float dt)
    {
        float pitchRadians = pitchAngle * Mathf.Deg2Rad;
        float thrustAcceleration = currentMass > 0.0001f ? currentThrust / currentMass : 0f;

        float accelerationX = Mathf.Sin(pitchRadians) * thrustAcceleration;
        float accelerationY = Mathf.Cos(pitchRadians) * thrustAcceleration - gravity;

        atmosphereDensity = GetDensityAtAltitude(altitude);
        float speed = Mathf.Sqrt(
            horizontalVelocity * horizontalVelocity +
            verticalVelocity * verticalVelocity);

        // 动压 q = 0.5 * rho * v²
        dynamicPressure = 0.5f * atmosphereDensity * speed * speed;

        // 阻力 F = 0.5 * rho * v² * Cd
        dragForce = dynamicPressure * dragCoefficient;

        if (speed > 0.01f)
        {
            float dragAcceleration = dragForce / Mathf.Max(currentMass, 0.0001f);
            float inverseSpeed = 1f / speed;
            accelerationX -= dragAcceleration * horizontalVelocity * inverseSpeed;
            accelerationY -= dragAcceleration * verticalVelocity * inverseSpeed;
        }

        horizontalVelocity += accelerationX * dt;
        verticalVelocity += accelerationY * dt;

        altitude += verticalVelocity * dt;
        downrange += horizontalVelocity * dt;

        if (altitude < 0f)
        {
            altitude = 0f;
            if (verticalVelocity < 0f) verticalVelocity = 0f;
        }
    }

    private void UpdateVisualTransform()
    {
        Vector3 targetPosition =
            launchPosition +
            Vector3.up * (altitude * worldUnitsPerMeter) +
            Vector3.right * (downrange * worldUnitsPerMeter);

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        float positionT = 1f - Mathf.Exp(-positionSmoothing * dt);
        transform.position = Vector3.Lerp(transform.position, targetPosition, positionT);

        Quaternion targetRotation = launchRotation * Quaternion.Euler(0f, 0f, -pitchAngle);
        float rotationT = 1f - Mathf.Exp(-rotationSmoothing * dt);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationT);
    }

    private void OnValidate()
    {
        if (gravity <= 0f) gravity = 9.81f;
        if (seaLevelDensity < 0f) seaLevelDensity = 0f;
        if (scaleHeight < 1f) scaleHeight = 1f;
        if (atmosphereHeight < 0f) atmosphereHeight = 0f;
        if (dragCoefficient < 0f) dragCoefficient = 0f;
        if (worldUnitsPerMeter < 0.00001f) worldUnitsPerMeter = 0.00001f;
        if (positionSmoothing < 0.01f) positionSmoothing = 0.01f;
        if (rotationSmoothing < 0.01f) rotationSmoothing = 0.01f;
    }
}

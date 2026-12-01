using System;
using UnityEngine;

/// <summary>
/// “桂航星”火箭控制器。
/// 职责：组装参数、推进计算、姿态控制、级间分离，以及把数值映射到 Transform 表现。
///
/// WebGL 性能红线：
/// 1. 不使用 Rigidbody / 物理引擎，运动全部由标量积分 + Transform 插值完成；
/// 2. Update 内不 new 托管对象、不拼接字符串、不使用 LINQ / foreach；
/// 3. 尾焰、分离烟雾、相机跟随只留空方法，由后续对象池和 Cinemachine 接入，禁止在此直接 Instantiate / Destroy；
/// 4. 物理数值与场景坐标解耦，用 worldUnitsPerMeter 缩小位移，避免 WebGL 大坐标浮点抖动。
/// </summary>
[DisallowMultipleComponent]
public sealed class RocketController : MonoBehaviour
{
    /// <summary>地球表面重力加速度，原型阶段视为常量。</summary>
    private const float GRAVITY = 9.8f;

    /// <summary>
    /// 单帧最大积分步长。
    /// 浏览器切后台再切回来时 deltaTime 可能异常大，钳制后可避免火箭瞬移和数值爆炸。
    /// </summary>
    private const float MAX_DELTA_TIME = 0.1f;

    [Header("推进参数（N / kg / kg·s⁻¹）")]
    // 说明：为了让原型在约 1 分钟内跑到 100 km / 7000 m/s 的判定线，
    // 默认推重比高于真实运载火箭；做写实教学关卡时可直接替换为真实分级参数，逻辑不用改。
    [Tooltip("海平面总推力，单位牛顿。")]
    [SerializeField] private float thrust = 8000000f;
    [Tooltip("当前总质量，单位 kg；会随燃料消耗与级间分离而降低。")]
    [SerializeField] private float mass = 80000f;
    [Tooltip("当前剩余燃料质量，单位 kg。")]
    [SerializeField] private float fuel = 60000f;
    [Tooltip("燃料消耗速率，单位 kg/s。")]
    [SerializeField] private float fuelBurnRate = 800f;

    [Header("点火 / 分离参数")]
    [Tooltip("允许点火的最小推重比。推重比必须严格大于该值。")]
    [SerializeField] private float minIgnitionTwr = 1.2f;
    [Tooltip("级间分离时抛掉的助推器结构质量，单位 kg。")]
    [SerializeField] private float boosterMass = 15000f;
    [Tooltip("质量下限，防止燃料计算异常时出现 0 或负质量。")]
    [SerializeField] private float minimumMass = 2000f;
    [Tooltip("允许执行级间分离的最低高度，单位 m。默认 50 km。")]
    [SerializeField] private float separationAltitude = 50000f;

    [Header("姿态参数")]
    [Tooltip("最大机械俯仰角（度）。高空重力转弯辅助需要接近水平的姿态。")]
    [SerializeField, Range(0f, 90f)] private float maxPitchAngle = 85f;
    [Tooltip("俯仰角变化速率，单位 度/秒。")]
    [SerializeField] private float pitchRate = 15f;

    [Header("重力转弯辅助 / 简化气动")]
    [Tooltip("开启后按高度自动执行重力转弯；玩家仍可关闭后手动压杆。")]
    [SerializeField] private bool gravityTurnAssist = true;
    [Tooltip("辅助模式的俯仰跟踪速率，单位 度/秒。")]
    [SerializeField] private float assistTurnRate = 12f;
    [Tooltip("简化气动阻力系数 Cd × 参考面积（m²）。0 表示关闭气动。")]
    [SerializeField, Range(0f, 3f)] private float dragCoefficient = 0.8f;

    [Header("Transform 表现（不参与任务判定）")]
    [Tooltip("1 物理米对应的场景单位。默认 0.001，即 100 km 高度对应 100 个场景单位。")]
    [SerializeField] private float worldUnitsPerMeter = 0.001f;
    [Tooltip("位置平滑系数，越大越贴合物理高度。")]
    [SerializeField] private float positionSmoothing = 8f;
    [Tooltip("姿态平滑系数，越大转向越跟手。")]
    [SerializeField] private float rotationSmoothing = 8f;

    // 发射台基准，在 Awake 缓存，避免每帧反复读取 Transform。
    private Vector3 launchPosition;
    private Quaternion launchRotation;

    // 以下数值全部是标量，计算量为 O(1)，没有物理引擎和托管集合。
    private float altitude;             // 当前高度（m）
    private float downrange;            // 水平航程（m）
    private float horizontalVelocity;   // 水平速度（m/s，向东为正）
    private float verticalVelocity;     // 垂直速度（m/s）
    private float acceleration;         // 当前推力加速度（m/s²）
    private float pitchAngle;           // 当前俯仰角（度，-45 ~ +45）
    private float initialFuel;          // 起飞时燃料质量，用于 HUD 百分比显示

    private bool isLaunched;
    private bool hasSeparated;
    private bool engineOn;
    private float postSeparationThrustScale = 1f;

    /// <summary>推力（N）。</summary>
    public float Thrust { get { return thrust; } }

    /// <summary>当前总质量（kg）。</summary>
    public float Mass { get { return mass; } }

    /// <summary>剩余燃料质量（kg）。</summary>
    public float Fuel { get { return fuel; } }

    /// <summary>燃料剩余比例 0~1，供 HUD 燃料条使用。</summary>
    public float FuelRatio
    {
        get
        {
            if (initialFuel <= 0.0001f) return 0f;
            return Mathf.Clamp01(fuel / initialFuel);
        }
    }

    /// <summary>当前高度（m）。</summary>
    public float Altitude { get { return altitude; } }

    /// <summary>水平航程（m）。</summary>
    public float Downrange { get { return downrange; } }

    /// <summary>水平速度（m/s）。入轨判定使用的关键速度。</summary>
    public float HorizontalVelocity { get { return horizontalVelocity; } }

    /// <summary>垂直速度（m/s）。</summary>
    public float VerticalVelocity { get { return verticalVelocity; } }

    /// <summary>总速度（m/s），主要用于调试和总览显示。</summary>
    public float Velocity
    {
        get { return Mathf.Sqrt(horizontalVelocity * horizontalVelocity + verticalVelocity * verticalVelocity); }
    }

    /// <summary>当前推力加速度（m/s²），不含重力分量。</summary>
    public float Acceleration { get { return acceleration; } }

    /// <summary>当前俯仰角（度）。</summary>
    public float PitchAngle { get { return pitchAngle; } }

    /// <summary>火箭允许的最大机械俯仰角（度）。</summary>
    public float MaxPitchAngle { get { return maxPitchAngle; } }

    /// <summary>触发级间分离所需的高度（m）。</summary>
    public float SeparationAltitude { get { return separationAltitude; } }

    /// <summary>是否已经点火。</summary>
    public bool IsLaunched { get { return isLaunched; } }

    /// <summary>是否已经完成级间分离。</summary>
    public bool HasSeparated { get { return hasSeparated; } }

    /// <summary>发动机是否仍在工作。</summary>
    public bool IsEngineOn { get { return engineOn; } }

    /// <summary>重力转弯辅助是否开启。</summary>
    public bool IsGravityTurnAssistOn { get { return gravityTurnAssist; } }

    /// <summary>
    /// 当前高度下的推荐俯仰角。辅助模式按这个目标自动转弯；
    /// 手动模式也可以把它当作 HUD 指引。
    /// </summary>
    public float RecommendedPitchAngle
    {
        get
        {
            float alt = altitude;
            if (alt < 2000f) return 0f;
            if (alt < 10000f) return Mathf.Lerp(0f, 20f, (alt - 2000f) / 8000f);
            if (alt < 30000f) return Mathf.Lerp(20f, 45f, (alt - 10000f) / 20000f);
            if (alt < 50000f) return Mathf.Lerp(45f, 60f, (alt - 30000f) / 20000f);
            if (alt < 70000f) return Mathf.Lerp(60f, 75f, (alt - 50000f) / 20000f);
            return 80f;
        }
    }

    /// <summary>当前是否满足级间分离条件，供 UI 按钮置灰等逻辑使用。</summary>
    public bool CanSeparate
    {
        get { return isLaunched && !hasSeparated && altitude >= separationAltitude; }
    }

    /// <summary>
    /// 推重比 = 推力 / (总质量 × 9.8)。
    /// 只做标量除法，不产生任何堆分配。
    /// </summary>
    public float ThrustToWeightRatio
    {
        get
        {
            if (mass <= 0.0001f) return 0f;
            return thrust / (mass * GRAVITY);
        }
    }

    /// <summary>级间分离成功时广播，GameManager 用它进入 Separation 状态。</summary>
    public event Action OnStageSeparated;

    private void Awake()
    {
        // 缓存初始位姿；后续位移/旋转都在这个基准上插值，避免累积误差。
        launchPosition = transform.position;
        launchRotation = transform.rotation;

        altitude = 0f;
        downrange = 0f;
        horizontalVelocity = 0f;
        verticalVelocity = 0f;
        acceleration = 0f;
        pitchAngle = 0f;
        initialFuel = Mathf.Max(fuel, 0.0001f);
        isLaunched = false;
        hasSeparated = false;
        engineOn = false;
        postSeparationThrustScale = 1f;
    }

    /// <summary>
    /// 发射前应用组装方案。只在 Assembly 状态调用，参数来自 RocketAssembly.Calculate。
    /// 返回 false 表示火箭已经点火，配置已锁定。
    /// </summary>
    public bool ApplyLaunchConfiguration(
        float configuredMass,
        float configuredFuel,
        float configuredThrust,
        float configuredBurnRate,
        float configuredBoosterMass,
        float configuredPostSeparationThrustScale)
    {
        if (isLaunched) return false;

        mass = Mathf.Max(configuredMass, 1f);
        fuel = Mathf.Max(configuredFuel, 0f);
        thrust = Mathf.Max(configuredThrust, 0f);
        fuelBurnRate = Mathf.Max(configuredBurnRate, 0.01f);
        boosterMass = Mathf.Max(configuredBoosterMass, 0f);
        postSeparationThrustScale = Mathf.Max(configuredPostSeparationThrustScale, 0.01f);
        initialFuel = Mathf.Max(fuel, 0.0001f);
        acceleration = 0f;

        return true;
    }

    /// <summary>切换重力转弯辅助。开启后手动压杆输入会被忽略。</summary>
    public void SetGravityTurnAssist(bool enabled)
    {
        gravityTurnAssist = enabled;
    }

    private void Update()
    {
        // 未点火时不进行任何物理计算，节省移动端 CPU。
        if (!isLaunched) return;

        // 只取一次 deltaTime，并限制最大值。
        float dt = Time.deltaTime;
        if (dt > MAX_DELTA_TIME) dt = MAX_DELTA_TIME;
        if (dt <= 0f) return;

        // 辅助模式根据高度自动执行重力转弯；关闭后由玩家手动压杆。
        if (gravityTurnAssist)
        {
            float targetPitch = RecommendedPitchAngle;
            pitchAngle = Mathf.MoveTowards(pitchAngle, targetPitch, assistTurnRate * dt);
        }

        SimulatePropulsion(dt);
        SimulateMotion(dt);
        UpdateTransformVisuals(dt);
    }

    private void LateUpdate()
    {
        // 相机跟随在 LateUpdate 中处理，保证看到的是本帧最终位姿。
        if (!isLaunched) return;
        UpdateCameraFollow();
    }

    /// <summary>
    /// 点火。只有推重比严格大于 1.2 且仍有燃料时才允许起飞。
    /// 返回 true 表示点火成功；GameManager 据此进入 Ascent 状态。
    /// </summary>
    public bool Ignite()
    {
        if (isLaunched) return true;

        float twr = ThrustToWeightRatio;
        if (twr <= minIgnitionTwr)
        {
            // 该分支只在点火时执行一次，不进入热更新路径，不构成 GC 压力。
            Debug.LogWarning("RocketController: 推重比不足 1.2，点火失败。");
            return false;
        }

        if (fuel <= 0f)
        {
            Debug.LogWarning("RocketController: 没有剩余燃料，点火失败。");
            return false;
        }

        isLaunched = true;
        engineOn = true;
        acceleration = 0f;

        PlayIgnitionEffect();
        return true;
    }

    /// <summary>
    /// 姿态控制。
    /// 采用“保持式”姿态：按住输入持续改变俯仰角，松开后保持当前角度。
    /// 这更接近 KSP 的重力转弯操作，也方便触屏按钮逐步压杆。
    /// </summary>
    public void ControlPitch(float input)
    {
        if (!isLaunched) return;
        if (gravityTurnAssist) return;

        // 外部 UI 可能传入异常值，先做一次安全限幅。
        if (input > 1f) input = 1f;
        else if (input < -1f) input = -1f;

        // 按住方向输入持续改变角度，松开后不自动回正。
        pitchAngle += input * pitchRate * Time.deltaTime;

        // 机械俯仰角上限 ±45°；任务安全走廊由 GameManager 以更严格的角度判定。
        pitchAngle = Mathf.Clamp(pitchAngle, -maxPitchAngle, maxPitchAngle);
    }

    /// <summary>
    /// 级间分离。
    /// 只有飞行中、尚未分离且高度不低于 50 km 时才有效。
    /// 分离后扣除助推器质量，推重比和当前加速度会在当帧提升。
    /// </summary>
    public bool SeparateStage()
    {
        if (!isLaunched || hasSeparated) return false;
        if (altitude < separationAltitude) return false;

        hasSeparated = true;

        // 质量降低 => TWR 升高；增强上面级会在分离后提供额外推力。
        mass -= boosterMass;
        if (mass < minimumMass) mass = minimumMass;
        thrust *= postSeparationThrustScale;

        if (engineOn && fuel > 0f)
        {
            acceleration = thrust / Mathf.Max(mass, 0.0001f);
        }

        // 视觉与逻辑解耦：这里只发空特效接口和状态事件。
        PlaySeparationEffect();

        if (OnStageSeparated != null)
        {
            OnStageSeparated();
        }

        return true;
    }

    /// <summary>
    /// 推进计算。全部为标量运算，不使用 Rigidbody。
    /// </summary>
    private void SimulatePropulsion(float dt)
    {
        if (engineOn == false || fuel <= 0f)
        {
            if (engineOn)
            {
                StopIgnitionEffect();
            }

            engineOn = false;
            acceleration = 0f;
            return;
        }

        // 消耗燃料：先用剩余量兜底，避免极端 dt 下出现负燃料。
        float burnedFuel = fuelBurnRate * dt;
        if (burnedFuel > fuel) burnedFuel = fuel;

        fuel -= burnedFuel;

        // 原型阶段将燃料质量计入总质量，并随燃烧同步扣除。
        // 这样 TWR 会逐渐升高，符合“越飞越轻”的直觉，且只有一次减法。
        mass -= burnedFuel;
        if (mass < minimumMass) mass = minimumMass;

        // 推力加速度大小；方向由当前俯仰角决定。
        acceleration = thrust / Mathf.Max(mass, 0.0001f);

        if (fuel <= 0f)
        {
            // 燃料刚好在本帧耗尽：停止尾焰，后续只保留重力。
            engineOn = false;
            acceleration = 0f;
            StopIgnitionEffect();
        }
    }

    /// <summary>
    /// 二维简化飞行积分：俯仰角把推力分解为水平和垂直分量。
    /// 水平速度是入轨的核心指标，只有把火箭逐步压低才能积累足够水平速度。
    /// 复杂度 O(1)，不包含刚体、碰撞和物理查询。
    /// </summary>
    private void SimulateMotion(float dt)
    {
        float pitchRadians = pitchAngle * Mathf.Deg2Rad;
        float thrustAcceleration = engineOn ? acceleration : 0f;

        float horizontalAcceleration = Mathf.Sin(pitchRadians) * thrustAcceleration;
        float verticalAcceleration = Mathf.Cos(pitchRadians) * thrustAcceleration - GRAVITY;

        // 简化气动：低空按指数大气密度计算阻力，阻力方向与速度相反。
        // 它主要降低低空速度和“垂直速度过大”的非写实感；高空密度趋近 0，不影响入轨判定。
        if (dragCoefficient > 0.0001f && altitude < 80000f)
        {
            float density = 1.225f * Mathf.Exp(-altitude / 8500f);
            float speed = Mathf.Sqrt(horizontalVelocity * horizontalVelocity + verticalVelocity * verticalVelocity);
            if (speed > 0.5f)
            {
                float dragAcceleration = 0.5f * density * speed * speed * dragCoefficient /
                                         Mathf.Max(mass, 0.0001f);
                dragAcceleration = Mathf.Min(dragAcceleration, 70f);
                float inverseSpeed = 1f / speed;
                horizontalAcceleration -= dragAcceleration * horizontalVelocity * inverseSpeed;
                verticalAcceleration -= dragAcceleration * verticalVelocity * inverseSpeed;
            }
        }

        horizontalVelocity += horizontalAcceleration * dt;
        verticalVelocity += verticalAcceleration * dt;

        altitude += verticalVelocity * dt;
        downrange += horizontalVelocity * dt;

        if (altitude < 0f)
        {
            altitude = 0f;
            if (verticalVelocity < 0f) verticalVelocity = 0f;
        }
    }

    /// <summary>
    /// 用 Transform 插值表现位置和姿态，不使用 Rigidbody。
    /// 位置采用指数平滑，让 30 / 60 / 120 Hz 设备上的视觉速度尽量一致。
    /// </summary>
    private void UpdateTransformVisuals(float dt)
    {
        // 高度和水平航程都按 worldUnitsPerMeter 缩放到场景单位。
        Vector3 targetPosition =
            launchPosition +
            Vector3.up * (altitude * worldUnitsPerMeter) +
            Vector3.right * (downrange * worldUnitsPerMeter);

        float positionT = 1f - Mathf.Exp(-positionSmoothing * dt);
        transform.position = Vector3.Lerp(transform.position, targetPosition, positionT);

        // 俯仰角同时影响飞行方向（物理层）和箭体旋转（表现层）。
        Quaternion targetRotation = launchRotation * Quaternion.Euler(0f, 0f, -pitchAngle);
        float rotationT = 1f - Mathf.Exp(-rotationSmoothing * dt);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationT);
    }

    /// <summary>
    /// 待接入 Cinemachine 和 Particle System。
    /// 相机跟随建议放到 Cinemachine Virtual Camera 上，避免每帧修改 Camera.transform。
    /// </summary>
    private void UpdateCameraFollow()
    {
        // 待接入 Cinemachine 和 Particle System。
    }

    /// <summary>
    /// 待接入 Cinemachine 和 Particle System。
    /// 对象池约定：尾焰粒子必须从预热池中取出，禁止这里 Instantiate。
    /// </summary>
    private void PlayIgnitionEffect()
    {
        // 待接入 Cinemachine 和 Particle System。
        // 正式实现示例（仅注释，不执行）：
        // VfxPool.Instance.Play(VfxId.ThrustFlame, transform.position, transform.rotation);
    }

    /// <summary>
    /// 停止尾焰。
    /// 对象池约定：调用粒子池的 Stop / Release，禁止 Destroy。
    /// </summary>
    private void StopIgnitionEffect()
    {
        // 待接入 Cinemachine 和 Particle System。
        // 正式实现时把尾焰发射器归还对象池，避免 Destroy 触发 GC。
    }

    /// <summary>
    /// 播放级间分离特效。
    /// 对象池约定：烟雾和碎片必须复用，禁止在这里 Instantiate / Destroy。
    /// </summary>
    private void PlaySeparationEffect()
    {
        // 待接入 Cinemachine 和 Particle System。
        // 建议在关卡开始时预热 2~3 组分离烟雾，运行时只切换粒子系统发射开关。
    }

    /// <summary>
    /// Inspector 参数保护，只在编辑器中执行，不会进入 WebGL 运行时热路径。
    /// </summary>
    private void OnValidate()
    {
        if (thrust < 0f) thrust = 0f;
        if (mass < 1f) mass = 1f;
        if (fuel < 0f) fuel = 0f;
        if (fuelBurnRate < 0.01f) fuelBurnRate = 0.01f;
        if (minIgnitionTwr < 1f) minIgnitionTwr = 1f;
        if (boosterMass < 0f) boosterMass = 0f;
        if (minimumMass < 1f) minimumMass = 1f;
        if (separationAltitude < 0f) separationAltitude = 0f;
        if (maxPitchAngle < 0f) maxPitchAngle = 0f;
        if (maxPitchAngle > 85f) maxPitchAngle = 85f;
        if (pitchRate < 0f) pitchRate = 0f;
        if (assistTurnRate < 0f) assistTurnRate = 0f;
        if (dragCoefficient < 0f) dragCoefficient = 0f;
        if (worldUnitsPerMeter < 0.00001f) worldUnitsPerMeter = 0.00001f;
        if (positionSmoothing < 0.01f) positionSmoothing = 0.01f;
        if (rotationSmoothing < 0.01f) rotationSmoothing = 0.01f;
    }
}

using System;
using UnityEngine;

/// <summary>
/// 第二关分级、助推器分离与整流罩抛弃系统：KSP 核心的适配层。
///
/// 分级流程（与 KspPhysics.stages 一一对应）：
///   0 = 助推器：第一次按分离键，由 StagingManager 抛掉两侧助推器；
///   1 = 核心级：高度 &gt; 50 km 后第一次按分离键优先抛整流罩（降低阻力），
///               再按一次抛掉芯一级，进入载荷级；
///   2 = 载荷：已经是最上面一级，不再分离。
///
/// 真正的分离动作（解除父子关系、分离体独立下坠、发动机视觉切换）
/// 全部交给 StagingManager 完成；本脚本只负责第二关的流程与整流罩。
/// </summary>
[DisallowMultipleComponent]
public sealed class StagingSystem : MonoBehaviour
{
    public const int StageBoosters = 0;
    public const int StageCore = 1;
    public const int StagePayload = 2;

    private const float FairingDragFactor = 0.55f;
    private const float FairingAltitude = 50000f;

    [Header("引用")]
    [SerializeField] private LaunchRocketController rocket;
    [SerializeField] private KspPhysics physics;
    [SerializeField] private StagingManager stagingManager;

    [Header("整流罩视觉")]
    [SerializeField] private GameObject fairingRoot;
    [SerializeField] private GameObject fairingTip;
    [SerializeField] private ParticleSystem fairingSmoke;

    [Header("输入")]
    [SerializeField] private KeyCode separationKey = KeyCode.Space;
    [SerializeField] private bool readLegacyInput = true;

    private int currentStage = StageBoosters;
    private bool fairingAttached = true;

    public int CurrentStage => currentStage;
    public bool FairingAttached => fairingAttached;

    /// <summary>当前级变化时触发，参数为新级索引。</summary>
    public event Action<int> OnStageChanged;

    /// <summary>整流罩成功抛弃时触发。</summary>
    public event Action OnFairingJettisoned;

    private void Awake()
    {
        if (rocket == null) rocket = GetComponent<LaunchRocketController>();
        if (physics == null) physics = GetComponent<KspPhysics>();
        if (stagingManager == null) stagingManager = GetComponent<StagingManager>();

        if (rocket == null || physics == null)
        {
            Debug.LogError("StagingSystem: 缺少 LaunchRocketController 或 KspPhysics。");
            enabled = false;
        }
    }

    private void Update()
    {
        if (physics == null) return;

        // 允许外部（如自动化脚本）直接推进物理分级，这里保持状态同步。
        if (physics.ActiveStageIndex != currentStage)
        {
            currentStage = physics.ActiveStageIndex;
        }

        if (!readLegacyInput) return;

        if (Input.GetKeyDown(separationKey))
        {
            ActivateNextStage();
        }
    }

    /// <summary>
    /// 玩家点击“分离”时调用。
    /// 返回 false 表示当前没有可执行的分级动作。
    /// </summary>
    public bool ActivateNextStage()
    {
        if (rocket == null || rocket.IsDestroyed || physics == null) return false;

        // 第 1 级：第一次分离键优先抛整流罩。
        if (currentStage == StageCore &&
            fairingAttached &&
            physics.Altitude > FairingAltitude)
        {
            JettisonFairing();
            return true;
        }

        if (currentStage >= StagePayload) return false;

        if (stagingManager == null) return false;

        // 物理分级 + 视觉分离 + 分离体独立物理，全部由 StagingManager 完成。
        if (!stagingManager.TrySeparateNextStage()) return false;

        currentStage = physics.ActiveStageIndex;

        if (OnStageChanged != null)
        {
            OnStageChanged(currentStage);
        }

        return true;
    }

    private void JettisonFairing()
    {
        fairingAttached = false;

        if (fairingRoot != null) fairingRoot.SetActive(false);
        if (fairingTip != null) fairingTip.SetActive(false);

        if (fairingSmoke != null) fairingSmoke.Play();

        // 抛罩后箭体迎风面积与阻力系数下降。
        if (physics != null) physics.ReduceDragCoefficient(FairingDragFactor);

        if (OnFairingJettisoned != null)
        {
            OnFairingJettisoned();
        }
    }
}

using System;
using UnityEngine;

/// <summary>
/// 分级、助推器分离与整流罩抛弃系统。
///
/// 级索引：
///   0 = 助推器
///   1 = 核心级
///   2 = 载荷
///
/// 分离规则：
/// 1. 第 0 级分离：扔掉 40% 干质量，质量立刻下降，推重比上升；
/// 2. 第 1 级且高度 > 50 km：第一次按分离键抛整流罩，降低阻力系数；
/// 3. 再次按分离键：核心级分离，进入载荷级。
///
/// WebGL 优化：
/// - 输入只在按下分离键时处理，不轮询字符串/不生成对象；
/// - 事件回调用 int 参数广播，UI 可用缓存文本；
/// - 不创建特效对象，由订阅者自行处理对象池。
/// </summary>
[DisallowMultipleComponent]
public sealed class StagingSystem : MonoBehaviour
{
    public const int StageBoosters = 0;
    public const int StageCore = 1;
    public const int StagePayload = 2;

    private const float BoosterDryMassFraction = 0.4f;
    private const float CoreDryMassFraction = 0.35f;
    private const float FairingDragFactor = 0.55f;
    private const float FairingAltitude = 50000f;

    [Header("引用")]
    [SerializeField] private LaunchRocketController rocket;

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
        if (rocket == null)
        {
            rocket = GetComponent<LaunchRocketController>();
        }

        if (rocket == null)
        {
            Debug.LogError("StagingSystem: 未绑定 LaunchRocketController。");
            enabled = false;
        }
    }

    private void Update()
    {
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
        if (rocket == null || rocket.IsDestroyed) return false;

        // 第 2 阶段：第一次分离键优先抛整流罩。
        if (currentStage == StageCore &&
            fairingAttached &&
            rocket.Altitude > FairingAltitude)
        {
            fairingAttached = false;
            rocket.ReduceDragCoefficient(FairingDragFactor);

            if (OnFairingJettisoned != null)
            {
                OnFairingJettisoned();
            }

            return true;
        }

        if (currentStage >= StagePayload) return false;

        if (currentStage == StageBoosters)
        {
            // 扔掉助推器结构质量，剩余质量变轻，当前加速度会在下一帧增加。
            rocket.RemoveDryMassFraction(BoosterDryMassFraction);
            currentStage = StageCore;

            if (OnStageChanged != null) OnStageChanged(currentStage);
            return true;
        }

        if (currentStage == StageCore)
        {
            // 扔掉核心级结构质量，进入载荷级。
            rocket.RemoveDryMassFraction(CoreDryMassFraction);
            currentStage = StagePayload;

            if (OnStageChanged != null) OnStageChanged(currentStage);
            return true;
        }

        return false;
    }
}

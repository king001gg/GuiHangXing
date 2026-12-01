using System;
using UnityEngine;

/// <summary>
/// 分级与分离系统。
///
/// 约束：
/// 1. 不使用 Rigidbody.AddForce，分离体使用独立的 Transform + 数学积分；
/// 2. 分离事件低频触发，运行时只有固定的 detached 数组，不产生持续 GC；
/// 3. 用“等效分离速度”代替瞬时冲量，视觉效果和物理轨迹一致；
/// 4. FuelCrossFeed 是芦笋式供油扩展接口，不默认启用。
/// </summary>
[DisallowMultipleComponent]
public sealed class StagingManager : MonoBehaviour
{
    [Serializable]
    public class StageAction
    {
        [Tooltip("级名称，用于 HUD 堆栈")]
        public string displayName = "一级";

        [Tooltip("本级的分离组。分离时会被解除父子关系并独立运动")]
        public Transform[] separationGroups;

        [Tooltip("分离方向（火箭本地坐标）")]
        public Vector3 ejectionLocalDirection = Vector3.down;

        [Tooltip("等效分离速度（m/s），相当于冲量 / 质量")]
        public float ejectionSpeed = 8f;

        [Tooltip("分离后的初始自旋（度/秒）")]
        public float ejectionSpinDegPerSecond = 25f;

        [Tooltip("分离粒子特效，可为空")]
        public ParticleSystem separationFx;

        [Tooltip("本级发动机火焰/喷口视觉。本级激活时显示，其余级隐藏")]
        public GameObject[] engineVisuals;
    }

    [Header("引用")]
    [SerializeField] private KspPhysics physics;

    [Header("分级顺序（与 KspPhysics.stages 对应，从下到上）")]
    [SerializeField] private StageAction[] actions;

    [Header("输入")]
    [SerializeField] private KeyCode separationKey = KeyCode.Space;
    [SerializeField] private bool readLegacyInput = true;

    [Header("分离体物理")]
    [Tooltip("分离体独立更新多长时间后关闭")]
    [SerializeField] private float detachedLifetime = 10f;

    [Tooltip("最多同时存在的分离体组数，超出后不再记录新分离组")]
    [SerializeField] private int maxDetachedBodies = 16;

    /// <summary>
    /// 芦笋式供油扩展接口。实现类每帧从助推器向核心级输油，
    /// 但不允许在接口内部创建托管对象或使用 LINQ。
    /// </summary>
    public interface IFuelCrossFeedController
    {
        void TickCrossFeed(KspPhysics targetPhysics, float dt);
    }

    /// <summary>外部注入的供油控制器，可为 null。</summary>
    public IFuelCrossFeedController FuelCrossFeed { get; set; }

    private struct DetachedBody
    {
        public Transform transform;
        public Vector3 velocity;      // 物理米/秒
        public float spinDegPerSecond;
        public float age;
    }

    private DetachedBody[] detachedBodies;
    private int detachedCount;

    private int lastActivatedStage = -1;

    // ---------------- 公共只读数据 ----------------

    public int StageCount =>
        actions != null && actions.Length > 0
            ? actions.Length
            : (physics != null ? physics.StageCount : 0);

    public int ActiveStageIndex => physics != null ? physics.ActiveStageIndex : 0;
    public bool IsLastStage => physics != null ? physics.IsLastStage : true;

    /// <summary>分离下一级完成时触发，参数为被分离级索引。</summary>
    public event Action<int> OnStageSeparated;

    /// <summary>新一级激活时触发，HUD 用来刷新分级堆栈。</summary>
    public event Action<int> OnStageActivated;

    // ---------------- Unity 生命周期 ----------------

    private void Awake()
    {
        maxDetachedBodies = Mathf.Max(1, maxDetachedBodies);
        detachedBodies = new DetachedBody[maxDetachedBodies];

        if (physics == null)
        {
            Debug.LogError("StagingManager: 未绑定 KspPhysics。");
            enabled = false;
            return;
        }

        if (actions == null || actions.Length != physics.StageCount)
        {
            Debug.LogWarning(
                "StagingManager: StageAction 数量与 KspPhysics.stages 不一致，" +
                "请让两者一一对应；不足的部分将只做物理分级，不做视觉分离。");
        }

        ApplyStageVisuals(physics.ActiveStageIndex);
        lastActivatedStage = physics.ActiveStageIndex;
    }

    private void Update()
    {
        if (physics == null) return;

        if (readLegacyInput && Input.GetKeyDown(separationKey))
        {
            TrySeparateNextStage();
        }

        // 芦笋式供油预留接口。只有外部显式注入时才会执行。
        if (FuelCrossFeed != null && physics.HasLaunched)
        {
            FuelCrossFeed.TickCrossFeed(physics, Mathf.Min(Time.deltaTime, 0.05f));
        }

        UpdateDetachedBodies(Mathf.Min(Time.deltaTime, 0.05f));
    }

    // ---------------- 对外接口 ----------------

    /// <summary>
    /// 分离当前级并进入下一级。可以由空格、UI 按钮或自动化脚本调用。
    /// 返回 false 表示当前不可分离（未发射或已经是最后一级）。
    /// </summary>
    public bool TrySeparateNextStage()
    {
        if (physics == null) return false;
        if (!physics.HasLaunched) return false;
        if (physics.IsLastStage) return false;

        int separatedStage = physics.ActiveStageIndex;
        StageAction action = GetAction(separatedStage);

        if (action != null)
        {
            if (action.separationFx != null)
            {
                action.separationFx.Play();
            }

            DetachGroups(action);
            SetEngineVisuals(separatedStage, false);
        }

        // 物理层移除当前级质量并激活下一级。
        if (!physics.AdvanceStage()) return false;

        ApplyStageVisuals(physics.ActiveStageIndex);

        if (OnStageSeparated != null) OnStageSeparated(separatedStage);
        if (lastActivatedStage != physics.ActiveStageIndex)
        {
            lastActivatedStage = physics.ActiveStageIndex;
            if (OnStageActivated != null) OnStageActivated(lastActivatedStage);
        }

        return true;
    }

    public string GetStageLabel(int index)
    {
        if (actions != null && index >= 0 && index < actions.Length && actions[index] != null)
        {
            return actions[index].displayName;
        }
        return physics != null ? physics.GetStageDisplayName(index) : "Stage " + index;
    }

    /// <summary>判断某级是否已经被抛掉，供 HUD 堆栈变色。</summary>
    public bool IsStageSeparated(int index)
    {
        return index < ActiveStageIndex;
    }

    // ---------------- 分离实现 ----------------

    private StageAction GetAction(int index)
    {
        if (actions == null || index < 0 || index >= actions.Length) return null;
        return actions[index];
    }

    private void DetachGroups(StageAction action)
    {
        if (action.separationGroups == null || action.separationGroups.Length == 0) return;

        Vector3 localDirection = action.ejectionLocalDirection;
        if (localDirection.sqrMagnitude < 0.0001f) localDirection = Vector3.down;
        localDirection.Normalize();

        // 把本地分离方向转换到世界方向；火箭倾斜时分离方向也随之旋转。
        Vector3 worldDirection = physics.transform.TransformDirection(localDirection);

        for (int i = 0; i < action.separationGroups.Length; i++)
        {
            Transform part = action.separationGroups[i];
            if (part == null) continue;

            // 分离体脱离主火箭，世界位置保持不变。
            part.SetParent(null, true);

            DetachedBody body = new DetachedBody();
            body.transform = part;
            body.velocity = new Vector3(
                physics.HorizontalVelocity + worldDirection.x * action.ejectionSpeed,
                physics.VerticalVelocity + worldDirection.y * action.ejectionSpeed,
                0f);
            body.spinDegPerSecond = action.ejectionSpinDegPerSecond;
            body.age = 0f;

            AddDetachedBody(body);
        }
    }

    private void AddDetachedBody(DetachedBody body)
    {
        if (detachedCount >= maxDetachedBodies) return;
        detachedBodies[detachedCount] = body;
        detachedCount++;
    }

    /// <summary>
    /// 分离体独立物理更新：
    /// 只受重力和飞行速度影响，位置 = 速度 * 缩放，完全由 Transform 驱动。
    /// </summary>
    private void UpdateDetachedBodies(float dt)
    {
        if (detachedCount <= 0) return;

        float scale = physics.WorldUnitsPerMeter;
        float gravity = physics.Gravity;

        for (int i = 0; i < detachedCount; i++)
        {
            DetachedBody body = detachedBodies[i];
            if (body.transform == null)
            {
                RemoveDetachedBody(i);
                i--;
                continue;
            }

            body.age += dt;
            body.velocity.y -= gravity * dt;

            body.transform.position += body.velocity * scale * dt;

            if (Mathf.Abs(body.spinDegPerSecond) > 0.01f)
            {
                body.transform.Rotate(0f, 0f, -body.spinDegPerSecond * dt, Space.Self);
            }

            if (body.age >= detachedLifetime)
            {
                body.transform.gameObject.SetActive(false);
                RemoveDetachedBody(i);
                i--;
                continue;
            }

            detachedBodies[i] = body;
        }
    }

    private void RemoveDetachedBody(int index)
    {
        int last = detachedCount - 1;
        if (index != last)
        {
            detachedBodies[index] = detachedBodies[last];
        }
        detachedCount--;
    }

    private void ApplyStageVisuals(int stageIndex)
    {
        if (actions == null) return;
        for (int i = 0; i < actions.Length; i++)
        {
            SetEngineVisuals(i, i == stageIndex);
        }
    }

    private void SetEngineVisuals(int stageIndex, bool active)
    {
        if (actions == null || stageIndex < 0 || stageIndex >= actions.Length) return;
        StageAction action = actions[stageIndex];
        if (action == null || action.engineVisuals == null) return;

        for (int i = 0; i < action.engineVisuals.Length; i++)
        {
            GameObject visual = action.engineVisuals[i];
            if (visual != null) visual.SetActive(active);
        }
    }
}

using UnityEngine;

/// <summary>
/// 大气与动压计算模块。
///
/// 数学公式：
/// 1. 指数大气模型：
///    AirDensity = SeaLevelDensity * e^(-altitude / ScaleHeight)
/// 2. 动压：
///    q = 0.5f * AirDensity * velocity²
/// 3. 空气阻力：
///    Drag = q * DragCoefficient * CrossSectionArea
///
/// WebGL 优化：
/// - 本组件没有 Update，只由 LaunchRocketController 每物理帧调用一次 Evaluate；
/// - 所有状态都是 float 字段，不产生任何托管分配；
/// - 公式常量全部使用 const，避免运行时读取或修改。
/// </summary>
[DisallowMultipleComponent]
public sealed class AerodynamicsSystem : MonoBehaviour
{
    // ---- 游戏化调优常量 ----

    /// <summary>海平面大气密度（kg/m³）。</summary>
    public const float SeaLevelDensity = 1.225f;

    /// <summary>大气标高（m）。</summary>
    public const float ScaleHeight = 8500f;

    /// <summary>大气层顶部高度（m）。超过该高度后密度视为 0。</summary>
    public const float AtmosphereHeight = 70000f;

    /// <summary>Max Q 结构解体阈值（Pa）。q 超过 45000 时触发警告。</summary>
    public const float MaxQThreshold = 45000f;

    public float AirDensity { get; private set; }
    public float DynamicPressure { get; private set; }
    public float DragForce { get; private set; }

    /// <summary>
    /// 每帧更新一次大气与气动数据。
    /// 调用方传入当前高度、总速度、阻力系数和迎风面积。
    /// </summary>
    public void Evaluate(
        float altitude,
        float velocity,
        float dragCoefficient,
        float crossSectionArea)
    {
        if (altitude < 0f) altitude = 0f;

        // 高度超过大气层顶后直接视为真空，避免 exp 极小值继续参与计算。
        AirDensity = altitude >= AtmosphereHeight
            ? 0f
            : SeaLevelDensity * Mathf.Exp(-altitude / ScaleHeight);

        float safeVelocity = velocity > 0f ? velocity : 0f;

        // 动压 q = 0.5 * ρ * v²
        DynamicPressure = 0.5f * AirDensity * safeVelocity * safeVelocity;

        // 阻力 F = q * Cd * A
        DragForce = DynamicPressure *
                    Mathf.Max(0f, dragCoefficient) *
                    Mathf.Max(0f, crossSectionArea);
    }

    /// <summary>当前动压是否超过结构解体阈值。</summary>
    public bool IsMaxQExceeded()
    {
        return DynamicPressure > MaxQThreshold;
    }
}

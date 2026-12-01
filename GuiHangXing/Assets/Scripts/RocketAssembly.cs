using UnityEngine;

/// <summary>
/// 简化的火箭组装/配方计算。助推器数量、燃料装载比例和上面级类型共同决定
/// 起飞质量、推力、燃烧时间与分离质量。所有计算都是标量，运行时只执行一次。
/// </summary>
public enum UpperStageType
{
    Standard = 0,
    Enhanced = 1
}

public struct RocketSpecs
{
    public int BoosterCount;
    public int FuelPercent;
    public UpperStageType UpperStage;
    public float DryMass;
    public float FuelMass;
    public float TotalMass;
    public float Thrust;
    public float BurnRate;
    public float BoosterMass;
    public float PostSeparationThrustScale;
    public float ThrustToWeightRatio;
    public float BurnDuration;

    public bool IsValid
    {
        get { return ThrustToWeightRatio > 1.2f && FuelMass > 0f; }
    }
}

public static class RocketAssembly
{
    // 基础芯级参数。2 个助推器时正好对应原型的 80 t / 8 MN 配置。
    public const float CoreDryMass = 5000f;
    public const float CoreFuelCapacity = 46000f;
    public const float CoreThrust = 5000000f;
    public const float CoreBurnRate = 600f;

    public const float BoosterDryMass = 7500f;
    public const float BoosterFuelCapacity = 7000f;
    public const float BoosterThrust = 1500000f;
    public const float BoosterBurnRate = 100f;

    public const int BoosterOptionCount = 3;
    public static readonly int[] BoosterOptions = { 0, 2, 4 };

    public const int FuelOptionCount = 3;
    public static readonly int[] FuelOptions = { 60, 80, 100 };

    public const int UpperStageOptionCount = 2;

    public static RocketSpecs Calculate(int boosterCount, int fuelPercent, int upperStageIndex, float payloadMass)
    {
        if (boosterCount != 0 && boosterCount != 2 && boosterCount != 4) boosterCount = 2;
        if (fuelPercent < 0) fuelPercent = 0;
        if (fuelPercent > 100) fuelPercent = 100;

        UpperStageType upper = upperStageIndex == 1 ? UpperStageType.Enhanced : UpperStageType.Standard;

        float upperDryMass = upper == UpperStageType.Enhanced ? 1800f : 0f;
        float postSeparationThrustScale = upper == UpperStageType.Enhanced ? 1.22f : 1f;

        float dryMass = CoreDryMass + boosterCount * BoosterDryMass + upperDryMass + Mathf.Max(0f, payloadMass);
        float fuelCapacity = CoreFuelCapacity + boosterCount * BoosterFuelCapacity;
        float fuelMass = fuelCapacity * (fuelPercent / 100f);
        float totalMass = dryMass + fuelMass;

        RocketSpecs specs = new RocketSpecs();
        specs.BoosterCount = boosterCount;
        specs.FuelPercent = fuelPercent;
        specs.UpperStage = upper;
        specs.DryMass = dryMass;
        specs.FuelMass = fuelMass;
        specs.TotalMass = totalMass;
        specs.Thrust = CoreThrust + boosterCount * BoosterThrust;
        specs.BurnRate = CoreBurnRate + boosterCount * BoosterBurnRate;
        specs.BoosterMass = boosterCount * BoosterDryMass;
        specs.PostSeparationThrustScale = postSeparationThrustScale;
        specs.ThrustToWeightRatio = totalMass > 0.0001f
            ? specs.Thrust / (totalMass * 9.8f)
            : 0f;
        specs.BurnDuration = specs.BurnRate > 0.0001f ? fuelMass / specs.BurnRate : 0f;
        return specs;
    }

    public static string BoosterLabel(int boosterCount)
    {
        return boosterCount == 0 ? "无助推" : boosterCount + " 个助推器";
    }

    public static string UpperStageLabel(int upperStageIndex)
    {
        return upperStageIndex == 1 ? "增强上面级" : "标准上面级";
    }
}

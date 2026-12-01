using UnityEngine;

/// <summary>
/// 关卡和任务目标定义。四个关卡共用一套飞行系统，只改变目标高度、目标速度、
/// 载荷质量和推荐配置，保持 WebGL 构建体积和运行时代码路径不变。
/// </summary>
public enum MissionId
{
    Sounding = 0,
    Karman = 1,
    Orbit = 2,
    Payload = 3
}

public sealed class MissionDefinition
{
    public MissionId Id;
    public string Title;
    public string Objective;
    public string SuccessTitle;
    public string SuccessReason;
    public float TargetAltitude;
    public float TargetHorizontalVelocity;
    public bool RequiresHorizontalVelocity;
    public float PayloadMass;
    public int RecommendedBoosters;
    public int RecommendedFuelPercent;
    public int RecommendedUpperStage;
    public float ReferenceTime;
}

public static class MissionCatalog
{
    public const int Count = 4;
    private const string BestStarsKeyPrefix = "GuiHangXing.BestStars.";

    public static readonly MissionDefinition[] Missions =
    {
        new MissionDefinition
        {
            Id = MissionId.Sounding,
            Title = "探空火箭",
            Objective = "把探空火箭送到 15 km 高空，验证点火、推重比与基本姿态控制。",
            SuccessTitle = "探空成功",
            SuccessReason = "火箭越过 15 km，探空任务完成。",
            TargetAltitude = 15000f,
            TargetHorizontalVelocity = 0f,
            RequiresHorizontalVelocity = false,
            PayloadMass = 0f,
            RecommendedBoosters = 0,
            RecommendedFuelPercent = 60,
            RecommendedUpperStage = 0,
            ReferenceTime = 20f
        },
        new MissionDefinition
        {
            Id = MissionId.Karman,
            Title = "跨卡门线",
            Objective = "高度越过 100 km 卡门线。尝试更长的燃烧和更轻的构型。",
            SuccessTitle = "穿越卡门线",
            SuccessReason = "火箭越过 100 km，进入近太空。",
            TargetAltitude = 100000f,
            TargetHorizontalVelocity = 0f,
            RequiresHorizontalVelocity = false,
            PayloadMass = 0f,
            RecommendedBoosters = 2,
            RecommendedFuelPercent = 80,
            RecommendedUpperStage = 0,
            ReferenceTime = 50f
        },
        new MissionDefinition
        {
            Id = MissionId.Orbit,
            Title = "首次入轨",
            Objective = "高度达到 100 km，并把水平速度提升到 7000 m/s。",
            SuccessTitle = "入轨成功",
            SuccessReason = "高度与水平速度均达到目标，火箭进入预定轨道。",
            TargetAltitude = 100000f,
            TargetHorizontalVelocity = 7000f,
            RequiresHorizontalVelocity = true,
            PayloadMass = 0f,
            RecommendedBoosters = 2,
            RecommendedFuelPercent = 100,
            RecommendedUpperStage = 0,
            ReferenceTime = 75f
        },
        new MissionDefinition
        {
            Id = MissionId.Payload,
            Title = "载荷入轨",
            Objective = "把 2 t 载荷送入 120 km 轨道，水平速度达到 7200 m/s。",
            SuccessTitle = "载荷入轨成功",
            SuccessReason = "载荷已进入目标轨道，任务完成。",
            TargetAltitude = 120000f,
            TargetHorizontalVelocity = 7200f,
            RequiresHorizontalVelocity = true,
            PayloadMass = 2000f,
            RecommendedBoosters = 4,
            RecommendedFuelPercent = 100,
            RecommendedUpperStage = 1,
            ReferenceTime = 95f
        }
    };

    public static MissionDefinition Get(int index)
    {
        if (index < 0) index = 0;
        if (index >= Missions.Length) index = Missions.Length - 1;
        return Missions[index];
    }

    public static int GetBestStars(int index)
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(BestStarsKeyPrefix + index, 0), 0, 3);
    }

    public static void SaveBestStars(int index, int stars)
    {
        if (stars <= GetBestStars(index)) return;
        PlayerPrefs.SetInt(BestStarsKeyPrefix + index, stars);
        PlayerPrefs.Save();
    }

    /// <summary>生成固定长度的星级字符串，例如 ★★☆。只在界面刷新时调用。</summary>
    public static string StarString(int stars)
    {
        stars = Mathf.Clamp(stars, 0, 3);
        char[] chars = new char[3];
        for (int i = 0; i < 3; i++)
        {
            chars[i] = i < stars ? '★' : '☆';
        }
        return new string(chars);
    }
}

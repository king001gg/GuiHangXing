using UnityEngine;

/// <summary>
/// 运行时渲染质量设置：
/// 项目质量档默认关闭了阴影与像素灯光，这里按设备能力统一打开，
/// 并限制阴影距离/像素灯数量，保证 WebGL 桌面端有质感、移动端不崩。
/// </summary>
public static class RenderQualitySetup
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        bool mobile = Application.isMobilePlatform;

        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = mobile ? ShadowResolution.Medium : ShadowResolution.High;
        QualitySettings.shadowDistance = mobile ? 60f : 150f;
        QualitySettings.shadowCascades = mobile ? 1 : 4;
        QualitySettings.pixelLightCount = mobile ? 3 : 8;
        QualitySettings.antiAliasing = mobile ? 0 : 4;
        QualitySettings.softParticles = false;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        QualitySettings.masterTextureLimit = 0;

        Application.targetFrameRate = 60;
        RenderSettings.reflectionIntensity = 0.9f;
    }
}

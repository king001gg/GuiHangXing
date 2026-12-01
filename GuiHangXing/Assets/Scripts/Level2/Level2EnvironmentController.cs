using UnityEngine;

/// <summary>
/// 第二关环境表现（P3 强化）：
///   - 随高度隐藏发射场、显示高空星空；
///   - 天空从黄昏渐变到近太空（天空盒颜色 / 雾 / 环境光插值）；
///   - 8 km 附近出现云层，火箭穿过时叠加一次云层白闪；
///   - 所有资源在运行时创建/插值，不在每帧 new 对象。
/// </summary>
[DisallowMultipleComponent]
public sealed class Level2EnvironmentController : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private KspPhysics physics;
    [SerializeField] private GameObject launchSiteRoot;
    [SerializeField] private GameObject starfield;
    [SerializeField] private ParticleSystem starParticles;
    [SerializeField] private GameObject cloudLayer;
    [SerializeField] private CanvasGroup cloudOverlay;

    [Header("高度参数（m）")]
    [SerializeField] private float showStarsAltitude = 16000f;
    [SerializeField] private float hideSiteAltitude = 30000f;

    [Header("天空过渡（地平线到近太空）")]
    [SerializeField] private float spaceAltitude = 42000f;
    [SerializeField] private Color spaceTop = new Color(0.004f, 0.010f, 0.030f);
    [SerializeField] private Color spaceMid = new Color(0.015f, 0.040f, 0.110f);
    [SerializeField] private Color spaceHorizon = new Color(0.060f, 0.120f, 0.240f);
    [SerializeField] private Color spaceGround = new Color(0.010f, 0.012f, 0.020f);
    [SerializeField] private Color spaceFog = new Color(0.010f, 0.020f, 0.045f);
    [SerializeField] private Color spaceAmbient = new Color(0.030f, 0.038f, 0.055f);

    [Header("云层（8 km 附近）")]
    [SerializeField] private float cloudAltitude = 8000f;
    [SerializeField] private float cloudVisibleBelow = 3500f;
    [SerializeField] private float cloudVisibleAbove = 13500f;
    [SerializeField] private float cloudFadeRange = 1100f;
    [SerializeField] private float cloudOverlayStrength = 0.55f;

    private Material skyInstance;
    private Color dawnTop;
    private Color dawnMid;
    private Color dawnHorizon;
    private Color dawnGround;
    private float dawnExposure;
    private Color dawnFog;
    private Color dawnAmbient;
    private int lastPhase = -1;

    private void Awake()
    {
        InitializeSky();
    }

    private void InitializeSky()
    {
        Material source = RenderSettings.skybox;
        if (source != null)
        {
            skyInstance = new Material(source);
            skyInstance.name = source.name + " (Runtime)";
            RenderSettings.skybox = skyInstance;

            if (skyInstance.HasProperty("_TopColor")) dawnTop = skyInstance.GetColor("_TopColor");
            if (skyInstance.HasProperty("_MidColor")) dawnMid = skyInstance.GetColor("_MidColor");
            if (skyInstance.HasProperty("_HorizonColor")) dawnHorizon = skyInstance.GetColor("_HorizonColor");
            if (skyInstance.HasProperty("_GroundColor")) dawnGround = skyInstance.GetColor("_GroundColor");
            if (skyInstance.HasProperty("_Exposure")) dawnExposure = skyInstance.GetFloat("_Exposure");
        }

        dawnFog = RenderSettings.fogColor;
        dawnAmbient = RenderSettings.ambientLight;
    }

    private void Update()
    {
        if (physics == null) return;

        float altitude = physics.Altitude;
        UpdateSky(altitude);
        UpdateClouds(altitude);
        UpdatePhases(altitude);
    }

    private void UpdateSky(float altitude)
    {
        float t = Mathf.Clamp01(Mathf.InverseLerp(6000f, spaceAltitude, altitude));

        if (skyInstance != null)
        {
            if (skyInstance.HasProperty("_TopColor"))
                skyInstance.SetColor("_TopColor", Color.Lerp(dawnTop, spaceTop, t));
            if (skyInstance.HasProperty("_MidColor"))
                skyInstance.SetColor("_MidColor", Color.Lerp(dawnMid, spaceMid, t));
            if (skyInstance.HasProperty("_HorizonColor"))
                skyInstance.SetColor("_HorizonColor", Color.Lerp(dawnHorizon, spaceHorizon, t));
            if (skyInstance.HasProperty("_GroundColor"))
                skyInstance.SetColor("_GroundColor", Color.Lerp(dawnGround, spaceGround, t));
            if (skyInstance.HasProperty("_Exposure"))
                skyInstance.SetFloat("_Exposure", Mathf.Lerp(dawnExposure, 0.85f, t));
        }

        RenderSettings.fogColor = Color.Lerp(dawnFog, spaceFog, t);
        RenderSettings.ambientLight = Color.Lerp(dawnAmbient, spaceAmbient, t);
    }

    private void UpdateClouds(float altitude)
    {
        if (cloudLayer != null)
        {
            bool visible = altitude > cloudVisibleBelow && altitude < cloudVisibleAbove;
            if (cloudLayer.activeSelf != visible) cloudLayer.SetActive(visible);
        }

        if (cloudOverlay != null)
        {
            float distance = Mathf.Abs(altitude - cloudAltitude);
            float alpha = Mathf.Clamp01(1f - distance / Mathf.Max(1f, cloudFadeRange)) * cloudOverlayStrength;
            cloudOverlay.alpha = alpha;
        }
    }

    private void UpdatePhases(float altitude)
    {
        int phase;
        if (altitude < showStarsAltitude) phase = 0;       // 地面：发射场 + 天空
        else if (altitude < hideSiteAltitude) phase = 1;  // 过渡：发射场 + 星空
        else phase = 2;                                   // 高空：只留星空

        if (phase == lastPhase) return;
        lastPhase = phase;

        if (launchSiteRoot != null) launchSiteRoot.SetActive(phase < 2);
        if (starfield != null) starfield.SetActive(phase >= 1);
        if (starParticles != null)
        {
            if (phase >= 1 && !starParticles.isPlaying) starParticles.Play();
            if (phase < 1 && starParticles.isPlaying) starParticles.Stop();
        }
    }
}

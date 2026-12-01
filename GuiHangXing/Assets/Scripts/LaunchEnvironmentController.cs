using UnityEngine;

/// <summary>
/// 高度环境过渡：把程序化天空的大气厚度逐渐降为太空值，并在高空打开星空。
/// 所有参数在 0.2 秒的定时器里更新，避免每帧修改材质。
/// </summary>
[DisallowMultipleComponent]
public sealed class LaunchEnvironmentController : MonoBehaviour
{
    [SerializeField] private RocketController rocket;
    [SerializeField] private Material skyMaterial;
    [SerializeField] private GameObject starfield;
    [SerializeField] private ParticleSystem starParticles;
    [SerializeField] private GameObject launchSiteRoot;
    [SerializeField] private float hideLaunchSiteAbove = 8000f;
    [SerializeField] private float updateInterval = 0.2f;

    [Header("大气过渡")]
    [SerializeField] private float startAtmosphere = 1.15f;
    [SerializeField] private float endAtmosphere = 0.035f;
    [SerializeField] private float altitudeForSpace = 100000f;
    [SerializeField] private Color lowSkyTint = new Color(0.34f, 0.55f, 0.78f);
    [SerializeField] private Color highSkyTint = new Color(0.04f, 0.07f, 0.14f);

    [Header("星空出现高度")]
    [SerializeField] private float starfieldAltitude = 35000f;

    private float timer;
    private bool starsVisible;
    private bool siteVisible = true;

    private void Start()
    {
        if (starfield != null) starfield.SetActive(false);
        if (launchSiteRoot != null) launchSiteRoot.SetActive(true);
        ApplyAtmosphere(0f);
    }

    private void Update()
    {
        if (rocket == null) return;

        timer += Time.deltaTime;
        if (timer < updateInterval) return;
        timer = 0f;

        float t = Mathf.Clamp01(rocket.Altitude / altitudeForSpace);
        float smoothT = Mathf.SmoothStep(0f, 1f, t);
        ApplyAtmosphere(smoothT);

        bool shouldShowSite = rocket.Altitude < hideLaunchSiteAbove;
        if (shouldShowSite != siteVisible)
        {
            siteVisible = shouldShowSite;
            if (launchSiteRoot != null) launchSiteRoot.SetActive(siteVisible);
        }

        bool shouldShowStars = rocket.Altitude >= starfieldAltitude;
        if (shouldShowStars != starsVisible)
        {
            starsVisible = shouldShowStars;
            if (starfield != null) starfield.SetActive(starsVisible);
            if (starParticles != null)
            {
                if (starsVisible) starParticles.Play();
                else starParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    private void ApplyAtmosphere(float t)
    {
        if (skyMaterial == null)
        {
            skyMaterial = RenderSettings.skybox;
            if (skyMaterial == null) return;
        }

        if (skyMaterial.HasProperty("_AtmosphereThickness"))
        {
            skyMaterial.SetFloat("_AtmosphereThickness", Mathf.Lerp(startAtmosphere, endAtmosphere, t));
        }

        if (skyMaterial.HasProperty("_SkyTint"))
        {
            skyMaterial.SetColor("_SkyTint", Color.Lerp(lowSkyTint, highSkyTint, t));
        }
    }
}

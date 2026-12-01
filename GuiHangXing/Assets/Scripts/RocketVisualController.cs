using UnityEngine;

/// <summary>
/// 火箭视觉层：发动机火焰、尾焰粒子、起飞扬尘和级间分离表现。
/// 所有粒子系统都在场景中预热复用，运行时只 Play/Stop，不 Instantiate/Destroy。
/// </summary>
[DisallowMultipleComponent]
public sealed class RocketVisualController : MonoBehaviour
{
    [Header("逻辑与模型引用")]
    [SerializeField] private RocketController rocket;
    [SerializeField] private DetachedStage detachedStage;

    [Header("发动机表现")]
    [SerializeField] private Transform flameRoot;
    [SerializeField] private Light engineGlow;
    [SerializeField] private ParticleSystem exhaustParticles;
    [SerializeField] private ParticleSystem launchDust;

    [Header("分离表现")]
    [SerializeField] private ParticleSystem separationSmoke;

    private Vector3 flameBaseScale;
    private bool lastEngineOn;
    private bool lastLaunched;
    private bool lastSeparated;
    private float flickerTime;

    private void Awake()
    {
        if (rocket == null) rocket = GetComponent<RocketController>();

        if (flameRoot != null)
        {
            flameBaseScale = flameRoot.localScale;
            flameRoot.gameObject.SetActive(false);
        }

        if (engineGlow != null) engineGlow.enabled = false;
        if (exhaustParticles != null) exhaustParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (launchDust != null) launchDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (separationSmoke != null) separationSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnEnable()
    {
        if (rocket != null) rocket.OnStageSeparated += HandleStageSeparated;
    }

    private void OnDisable()
    {
        if (rocket != null) rocket.OnStageSeparated -= HandleStageSeparated;
    }

    private void Update()
    {
        if (rocket == null) return;

        if (!lastLaunched && rocket.IsLaunched)
        {
            lastLaunched = true;
            if (launchDust != null) launchDust.Play();
        }

        if (lastEngineOn != rocket.IsEngineOn)
        {
            lastEngineOn = rocket.IsEngineOn;
            SetEngineVisual(lastEngineOn);
        }

        if (lastEngineOn && flameRoot != null)
        {
            flickerTime += Time.deltaTime;
            float pulseX = 1f + Mathf.Sin(flickerTime * 37f) * 0.05f + Mathf.Sin(flickerTime * 13f) * 0.03f;
            float pulseY = 1f + Mathf.Sin(flickerTime * 23f) * 0.10f;
            flameRoot.localScale = new Vector3(
                flameBaseScale.x * pulseX,
                flameBaseScale.y * pulseY,
                flameBaseScale.z * pulseX);

            if (engineGlow != null)
            {
                engineGlow.intensity = 3.2f + Mathf.Sin(flickerTime * 45f) * 0.8f;
            }
        }
    }

    private void SetEngineVisual(bool engineOn)
    {
        if (flameRoot != null) flameRoot.gameObject.SetActive(engineOn);
        if (engineGlow != null) engineGlow.enabled = engineOn;

        if (exhaustParticles != null)
        {
            if (engineOn) exhaustParticles.Play();
            else exhaustParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void HandleStageSeparated()
    {
        if (lastSeparated) return;
        lastSeparated = true;

        if (separationSmoke != null) separationSmoke.Play();
        if (detachedStage != null) detachedStage.Detach();
    }
}

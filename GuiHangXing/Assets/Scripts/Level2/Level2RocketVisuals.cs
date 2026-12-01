using UnityEngine;

/// <summary>
/// 第二关火箭视觉：根据 KspPhysics 的发动机状态控制尾焰模型、发动机点光、
/// 尾迹粒子和起飞尘土。所有状态从物理层读取，不在本脚本里模拟飞行。
/// </summary>
[DisallowMultipleComponent]
public sealed class Level2RocketVisuals : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private KspPhysics physics;
    [SerializeField] private LaunchLevelManager level;
    [SerializeField] private GameObject flameRoot;
    [SerializeField] private Light engineGlow;
    [SerializeField] private ParticleSystem exhaustParticles;
    [SerializeField] private ParticleSystem launchDust;

    private bool dustPlayed;

    private void Update()
    {
        if (physics == null) return;

        bool engineOn = physics.IsEngineOn && physics.CurrentThrust > 1f;

        if (flameRoot != null && flameRoot.activeSelf != engineOn)
        {
            flameRoot.SetActive(engineOn);
        }

        if (engineGlow != null)
        {
            engineGlow.enabled = engineOn;
            engineGlow.intensity = engineOn ? 2.4f : 0f;
        }

        if (exhaustParticles != null)
        {
            if (engineOn && !exhaustParticles.isPlaying)
            {
                exhaustParticles.Play();
            }
            else if (!engineOn && exhaustParticles.isPlaying)
            {
                exhaustParticles.Stop();
            }
        }

        if (!dustPlayed &&
            launchDust != null &&
            level != null &&
            level.CurrentState == LaunchLevelManager.LaunchState.Ascending)
        {
            dustPlayed = true;
            launchDust.Play();
        }
    }
}

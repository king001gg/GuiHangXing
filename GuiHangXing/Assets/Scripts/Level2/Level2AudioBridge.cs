using UnityEngine;

/// <summary>
/// 第二关音效接线：把关卡事件、倒计时、发动机状态翻译成程序化音效，
/// 同时在点火/分离/失败时触发镜头反馈，让“声音+画面”同步。
/// </summary>
[DisallowMultipleComponent]
public sealed class Level2AudioBridge : MonoBehaviour
{
    [SerializeField] private LaunchLevelManager level;
    [SerializeField] private LaunchRocketController rocket;
    [SerializeField] private KspPhysics physics;
    [SerializeField] private StagingSystem staging;
    [SerializeField] private CinematicPostFX postFx;

    private int lastCountdownSecond = -1;
    private bool engineStarted;
    private bool lastMaxQExceeded;
    private float heatHaze;

    private void Start()
    {
        GameAudio.Ensure();
        GameAudio.Instance.SetAmbient(0f);
    }

    private void OnEnable()
    {
        if (level != null) level.OnStateChanged += HandleStateChanged;
        if (rocket != null) rocket.OnRocketDestroyed += HandleRocketDestroyed;
        if (staging != null)
        {
            staging.OnStageChanged += HandleStageChanged;
            staging.OnFairingJettisoned += HandleFairingJettisoned;
        }
    }

    private void OnDisable()
    {
        if (level != null) level.OnStateChanged -= HandleStateChanged;
        if (rocket != null) rocket.OnRocketDestroyed -= HandleRocketDestroyed;
        if (staging != null)
        {
            staging.OnStageChanged -= HandleStageChanged;
            staging.OnFairingJettisoned -= HandleFairingJettisoned;
        }
    }

    private void Update()
    {
        GameAudio audio = GameAudio.Instance;
        if (audio == null || level == null || physics == null) return;

        if (Input.GetKeyDown(KeyCode.V)) audio.ToggleMute();

        if (level.CurrentState == LaunchLevelManager.LaunchState.Countdown)
        {
            int seconds = Mathf.CeilToInt(level.CountdownRemaining);
            if (seconds > 0 && seconds != lastCountdownSecond)
            {
                lastCountdownSecond = seconds;
                audio.PlayBeep(seconds <= 3);
                if (seconds <= 3 && CameraFeedback.Instance != null)
                {
                    CameraFeedback.Instance.Shake(0.03f, 0.12f);
                }
            }
        }

        if (engineStarted)
        {
            audio.SetEngine(physics.Throttle, physics.Altitude / 70000f);
            audio.SetAmbient(physics.Altitude / 70000f);
        }

        // P3：发动机尾焰热浪（低空大油门时最明显，随高度平滑衰减）。
        if (postFx != null)
        {
            float air = Mathf.Clamp01(1f - physics.Altitude / 32000f);
            float thrust = physics.IsEngineOn ? physics.Throttle : 0f;
            float target = air * thrust;
            heatHaze = Mathf.Lerp(heatHaze, target, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
            postFx.SetHeatHaze(heatHaze * 0.55f);
        }

        // P3：Max Q 低频轰鸣。
        bool maxQ = rocket != null && rocket.IsMaxQExceeded;
        if (maxQ && !lastMaxQExceeded) audio.PlayRumble();
        lastMaxQExceeded = maxQ;
    }

    private void HandleStateChanged(LaunchLevelManager.LaunchState state)
    {
        GameAudio audio = GameAudio.Instance;
        CameraFeedback feedback = CameraFeedback.Instance;

        switch (state)
        {
            case LaunchLevelManager.LaunchState.Countdown:
                lastCountdownSecond = -1;
                if (audio != null)
                {
                    audio.SetAmbient(0f);
                    audio.SetEngine(0f, 0f);
                }
                break;

            case LaunchLevelManager.LaunchState.Ascending:
                engineStarted = true;
                if (audio != null)
                {
                    audio.PlayIgnition();
                    audio.StartEngine();
                    audio.SetEngine(1f, 0f);
                }
                if (feedback != null)
                {
                    feedback.Shake(0.55f, 0.75f);
                    feedback.PunchFov(4.5f, 0.5f);
                }
                break;

            case LaunchLevelManager.LaunchState.Success:
                engineStarted = false;
                if (audio != null)
                {
                    audio.StopEngine();
                    audio.PlaySuccess();
                }
                if (feedback != null) feedback.Shake(0.18f, 0.5f);
                break;

            case LaunchLevelManager.LaunchState.Failed:
                engineStarted = false;
                if (audio != null)
                {
                    audio.StopEngine();
                    audio.PlayFail();
                }
                if (feedback != null)
                {
                    feedback.Shake(0.85f, 0.9f);
                    feedback.PunchFov(-3.5f, 0.6f);
                }
                break;
        }
    }

    private void HandleStageChanged(int newStage)
    {
        GameAudio audio = GameAudio.Instance;
        if (audio != null)
        {
            audio.PlaySeparation();
            audio.PlayStageThump();
        }
        if (CameraFeedback.Instance != null)
        {
            CameraFeedback.Instance.Shake(0.28f, 0.35f);
            CameraFeedback.Instance.PunchFov(2.2f, 0.35f);
        }
    }

    private void HandleFairingJettisoned()
    {
        GameAudio audio = GameAudio.Instance;
        if (audio != null) audio.PlayFairing();
        if (CameraFeedback.Instance != null) CameraFeedback.Instance.Shake(0.16f, 0.25f);
    }

    private void HandleRocketDestroyed(string reason)
    {
        GameAudio audio = GameAudio.Instance;
        if (audio != null) audio.PlayExplosion();
        if (CameraFeedback.Instance != null) CameraFeedback.Instance.Shake(0.95f, 1.1f);
    }
}

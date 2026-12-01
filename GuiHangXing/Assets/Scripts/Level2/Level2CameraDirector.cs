using UnityEngine;

/// <summary>
/// 第二关电影化运镜（P2）：
///   倒计时：发射台低角度缓慢推近；
///   点火：切到发动机特写并伴随抖动；
///   跟踪：拉远到侧后方跟拍，交给 PrototypeCameraFollow 接管；
///   结算：围绕火箭缓慢环绕。
///
/// 相机结构是 Camera Rig + Camera，导演只控制 rig；
/// CameraFeedback 负责 Camera 自身的抖动，两者互不干扰。
/// 玩家在点火特写期间按任意操作键可立即跳到跟踪镜头。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public sealed class Level2CameraDirector : MonoBehaviour
{
    private enum Phase
    {
        Countdown = 0,
        Ignition = 1,
        Blend = 2,
        Following = 3,
        Orbit = 4
    }

    [Header("引用")]
    [SerializeField] private LaunchLevelManager level;
    [SerializeField] private Transform rocket;
    [SerializeField] private Transform cameraRig;
    [SerializeField] private PrototypeCameraFollow follow;
    [SerializeField] private CameraFeedback feedback;

    [Header("构图")]
    [SerializeField] private float ignitionCloseUpDuration = 1.15f;
    [SerializeField] private float blendToTrackDuration = 0.9f;
    [SerializeField] private Vector3 trackingOffset = new Vector3(-4.5f, 5f, -24f);
    [SerializeField] private float orbitRadius = 22f;
    [SerializeField] private float orbitSpeedDegPerSecond = 24f;

    private Phase phase = Phase.Countdown;
    private float phaseTime;
    private Vector3 countdownFrom;
    private Vector3 countdownTo;
    private Vector3 blendFrom;
    private float orbitAngle;
    private bool subscribed;

    private void Awake()
    {
        countdownFrom = new Vector3(8.6f, 1.8f, -13.6f);
        countdownTo = new Vector3(6.2f, 2.3f, -10.6f);

        if (follow != null) follow.enabled = false;
        if (cameraRig != null)
        {
            cameraRig.position = countdownFrom;
            cameraRig.rotation = LookAtFromRig(new Vector3(0f, 4.2f, 0f));
        }
        if (feedback != null) feedback.SetBaseFieldOfView(50f);
    }

    private void OnEnable()
    {
        if (level == null || subscribed) return;
        level.OnStateChanged += HandleStateChanged;
        subscribed = true;
    }

    private void OnDisable()
    {
        if (level == null || !subscribed) return;
        level.OnStateChanged -= HandleStateChanged;
        subscribed = false;
    }

    private void HandleStateChanged(LaunchLevelManager.LaunchState state)
    {
        if (state == LaunchLevelManager.LaunchState.Ascending && phase == Phase.Countdown)
        {
            phase = Phase.Ignition;
            phaseTime = 0f;
            if (feedback != null)
            {
                feedback.SetBaseFieldOfView(42f);
                feedback.Shake(0.5f, 0.65f);
            }
        }
        else if ((state == LaunchLevelManager.LaunchState.Success ||
                  state == LaunchLevelManager.LaunchState.Failed) && phase != Phase.Orbit)
        {
            phase = Phase.Orbit;
            phaseTime = 0f;
            orbitAngle = 0f;
            if (follow != null) follow.enabled = false;
            if (feedback != null) feedback.SetBaseFieldOfView(50f);
        }
    }

    private void Update()
    {
        if (level == null || rocket == null || cameraRig == null) return;

        switch (phase)
        {
            case Phase.Countdown:
                UpdateCountdownShot();
                break;
            case Phase.Ignition:
                UpdateIgnitionShot();
                break;
            case Phase.Blend:
                UpdateBlendShot();
                break;
            case Phase.Following:
                break;
            case Phase.Orbit:
                UpdateOrbitShot();
                break;
        }

        // 点火特写 / 过渡阶段允许玩家按操作键立即跳过。
        if ((phase == Phase.Ignition || phase == Phase.Blend) &&
            (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.D) ||
             Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S) ||
             Input.GetKeyDown(KeyCode.Space)))
        {
            SwitchToTracking();
        }
    }

    private void UpdateCountdownShot()
    {
        // 固定按 10 秒倒计时做归一化，保证推轨平稳。
        float t = Mathf.Clamp01(1f - level.CountdownRemaining / 10f);

        cameraRig.position = Vector3.Lerp(countdownFrom, countdownTo, t);
        // 构图上把火箭放在画面左侧 1/3，右侧留给任务简报面板。
        Vector3 lookTarget = rocket.position + new Vector3(0f, 4.6f, 0f) + cameraRig.right * 2.8f;
        cameraRig.rotation = LookAtFromRig(lookTarget);
    }

    private void UpdateIgnitionShot()
    {
        phaseTime += Time.deltaTime;
        cameraRig.position = rocket.position + new Vector3(3.1f, 1.0f, -5.4f);
        cameraRig.rotation = LookAtFromRig(rocket.position + new Vector3(0f, 1.4f, 0f));

        if (phaseTime >= ignitionCloseUpDuration)
        {
            blendFrom = cameraRig.position;
            phase = Phase.Blend;
            phaseTime = 0f;
            if (feedback != null) feedback.SetBaseFieldOfView(55f);
        }
    }

    private void UpdateBlendShot()
    {
        phaseTime += Time.deltaTime;
        float t = Mathf.Clamp01(phaseTime / Mathf.Max(0.05f, blendToTrackDuration));
        float eased = UiEase.InOutCubic(t);

        Vector3 target = rocket.position + trackingOffset;
        cameraRig.position = Vector3.Lerp(blendFrom, target, eased);
        cameraRig.rotation = LookAtFromRig(rocket.position + new Vector3(0f, 2.0f, 0f));

        if (t >= 1f)
        {
            phase = Phase.Following;
            if (follow != null) follow.enabled = true;
        }
    }

    private void UpdateOrbitShot()
    {
        phaseTime += Time.deltaTime;
        orbitAngle += orbitSpeedDegPerSecond * Time.deltaTime;

        float radians = orbitAngle * Mathf.Deg2Rad;
        Vector3 center = rocket.position;
        cameraRig.position = center + new Vector3(
            Mathf.Sin(radians) * orbitRadius,
            4.5f,
            -Mathf.Cos(radians) * orbitRadius);
        // 结算面板居中，构图上把火箭放到画面右侧，保证环绕镜头可见。
        cameraRig.rotation = LookAtFromRig(center + new Vector3(0f, 2.5f, 0f) + cameraRig.right * -7f);
    }

    private void SwitchToTracking()
    {
        phase = Phase.Following;
        if (feedback != null) feedback.SetBaseFieldOfView(55f);
        if (cameraRig != null)
        {
            cameraRig.position = rocket.position + trackingOffset;
            cameraRig.rotation = LookAtFromRig(rocket.position + new Vector3(0f, 2f, 0f));
        }
        if (follow != null) follow.enabled = true;
    }

    private Quaternion LookAtFromRig(Vector3 target)
    {
        Vector3 direction = target - cameraRig.position;
        if (direction.sqrMagnitude < 0.0001f) return cameraRig.rotation;
        return Quaternion.LookRotation(direction.normalized, Vector3.up);
    }
}

using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 第二关输入：键盘 A/D（或左右方向键）压杆、W/S 调油门、T 切换 SAS 模式、R 重开。
/// 触屏按钮通过 SetTouchPitch / SetTouchThrottle 注入同样的输入。
///
/// 压杆逻辑参考 KSP：按住时临时切到 SAS 手动模式，松开后恢复原来的自动模式，
/// 自动模式的“锁定姿态”会用 PD 把火箭稳定在松手时的角度。
/// 分离键由 StagingSystem 自己读取（空格），这里不重复处理。
/// </summary>
[DisallowMultipleComponent]
public sealed class Level2InputController : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private LaunchLevelManager level;
    [SerializeField] private LaunchRocketController rocket;
    [SerializeField] private SASController sas;
    [SerializeField] private KspPhysics physics;

    [Header("参数")]
    [Tooltip("键盘/按钮调节油门的速率（每秒）")]
    [SerializeField] private float throttleRate = 0.6f;

    private float touchPitch;
    private float touchThrottle;
    private bool manualOverride;
    private SASMode savedMode = SASMode.HoldAttitude;

    private void Update()
    {
        if (level == null || physics == null || sas == null) return;

        // Esc：随时返回游戏入口。
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            GameAudio audio = GameAudio.Instance;
            if (audio != null) audio.PlayClick();
            SceneTransition.Load("GuiHangXingEntry");
            return;
        }

        if (level.CurrentState == LaunchLevelManager.LaunchState.Failed ||
            level.CurrentState == LaunchLevelManager.LaunchState.Success)
        {
            ReleaseManualOverride();
            return;
        }

        // ---- 姿态：A/D 或左右方向键 ----
        float pitchInput = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) pitchInput -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) pitchInput += 1f;
        pitchInput += touchPitch;
        pitchInput = Mathf.Clamp(pitchInput, -1f, 1f);

        if (Mathf.Abs(pitchInput) > 0.01f)
        {
            if (!manualOverride)
            {
                savedMode = sas.CurrentMode == SASMode.Manual ? SASMode.HoldAttitude : sas.CurrentMode;
                sas.SetMode(SASMode.Manual);
                manualOverride = true;
            }
            sas.SetManualInput(pitchInput);
        }
        else
        {
            ReleaseManualOverride();
        }

        // ---- 油门：W/S 或上下方向键，1/0 满推/关机 ----
        float throttleInput = 0f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) throttleInput += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) throttleInput -= 1f;
        throttleInput += touchThrottle;
        throttleInput = Mathf.Clamp(throttleInput, -1f, 1f);

        if (Mathf.Abs(throttleInput) > 0.01f)
        {
            physics.SetThrottle(physics.Throttle + throttleInput * throttleRate * Time.deltaTime);
        }

        if (Input.GetKeyDown(KeyCode.Alpha1)) physics.SetThrottle(1f);
        if (Input.GetKeyDown(KeyCode.Alpha2)) physics.SetThrottle(0.7f);
        if (Input.GetKeyDown(KeyCode.Alpha3)) physics.SetThrottle(0.5f);
        if (Input.GetKeyDown(KeyCode.Alpha0)) physics.SetThrottle(0f);

        // ---- SAS 模式 / 重开 ----
        if (Input.GetKeyDown(KeyCode.T)) sas.CycleMode();
        if (Input.GetKeyDown(KeyCode.R))
        {
            SceneTransition.ReloadCurrent();
        }
    }

    private void ReleaseManualOverride()
    {
        if (!manualOverride) return;

        manualOverride = false;
        sas.SetManualInput(0f);
        sas.SetMode(savedMode == SASMode.Manual ? SASMode.HoldAttitude : savedMode);
    }

    /// <summary>触屏压杆按钮注入（direction: -1 左 / +1 右）。</summary>
    public void SetTouchPitch(float direction, bool pressed)
    {
        touchPitch = pressed ? Mathf.Clamp(direction, -1f, 1f) : 0f;
    }

    /// <summary>触屏油门按钮注入（direction: -1 减油门 / +1 加油门）。</summary>
    public void SetTouchThrottle(float direction, bool pressed)
    {
        touchThrottle = pressed ? Mathf.Clamp(direction, -1f, 1f) : 0f;
    }
}

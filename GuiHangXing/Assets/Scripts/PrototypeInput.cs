using UnityEngine;

/// <summary>
/// 原型阶段的键盘输入桥接。
/// 正式版本应替换为 UI 按钮 / 移动端摇杆，但本组件只负责“把输入传给核心逻辑”，
/// 不参与火箭运动、任务判定或 UI 显示。
///
/// 操作：
///   A / ←         向左压姿态
///   D / →         向右压姿态
///   Space         尝试级间分离
///   Enter         由 MissionUIController 处理，以便先应用当前组装方案。
/// </summary>
[DisallowMultipleComponent]
public sealed class PrototypeInput : MonoBehaviour
{
    [Header("引用")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private RocketController rocket;

    [Header("自动倒计时（调试用）")]
    [SerializeField] private bool autoStartCountdown = false;
    [SerializeField] private float autoStartDelay = 2f;

    [Header("键位")]
    [SerializeField] private KeyCode separationKey = KeyCode.Space;
    [SerializeField] private KeyCode pitchLeftKey = KeyCode.A;
    [SerializeField] private KeyCode pitchRightKey = KeyCode.D;

    private float elapsedTime;
    private bool autoStartTriggered;
    private bool touchPitchLeft;
    private bool touchPitchRight;

    /// <summary>屏幕左转按钮按下/松开时调用。</summary>
    public void SetTouchPitchLeft(bool pressed)
    {
        touchPitchLeft = pressed;
    }

    /// <summary>屏幕右转按钮按下/松开时调用。</summary>
    public void SetTouchPitchRight(bool pressed)
    {
        touchPitchRight = pressed;
    }

    private void OnDisable()
    {
        touchPitchLeft = false;
        touchPitchRight = false;
    }

    private void Update()
    {
        if (gameManager == null || rocket == null) return;

        // Esc：返回游戏入口（主菜单）。
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SceneTransition.Load("GuiHangXingEntry");
            return;
        }

        // 仅用于调试的自动倒计时；正式关卡通过 MissionUIController 应用组装方案后发射。
        if (!autoStartTriggered)
        {
            elapsedTime += Time.deltaTime;

            if (gameManager.CurrentState != GameManager.GameState.Assembly)
            {
                autoStartTriggered = true;
            }
            else if (autoStartCountdown && elapsedTime >= autoStartDelay)
            {
                autoStartTriggered = true;
                gameManager.StartCountdown();
            }
        }

        // 组合按键和触屏按钮，得到 [-1, 1] 的俯仰输入，不产生任何托管分配。
        float pitchInput = 0f;
        if (Input.GetKey(pitchLeftKey) || Input.GetKey(KeyCode.LeftArrow) || touchPitchLeft) pitchInput -= 1f;
        if (Input.GetKey(pitchRightKey) || Input.GetKey(KeyCode.RightArrow) || touchPitchRight) pitchInput += 1f;
        rocket.ControlPitch(pitchInput);

        if (Input.GetKeyDown(separationKey))
        {
            rocket.SeparateStage();
        }
    }
}

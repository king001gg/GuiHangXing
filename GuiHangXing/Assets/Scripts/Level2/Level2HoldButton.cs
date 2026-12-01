using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 触屏/鼠标按住类按钮：按住持续输入，松开或移出即归零。
/// 用于第二关的左压杆、右压杆、加油门、减油门四个按钮。
/// </summary>
[DisallowMultipleComponent]
public sealed class Level2HoldButton : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public enum ActionKind
    {
        PitchLeft = 0,
        PitchRight = 1,
        ThrottleDown = 2,
        ThrottleUp = 3
    }

    [SerializeField] private Level2InputController input;
    [SerializeField] private ActionKind kind = ActionKind.PitchRight;

    private bool pressed;

    public void OnPointerDown(PointerEventData eventData)
    {
        SetPressed(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        SetPressed(false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetPressed(false);
    }

    private void OnDisable()
    {
        SetPressed(false);
    }

    private void SetPressed(bool value)
    {
        if (pressed == value) return;
        pressed = value;

        if (input == null) return;

        switch (kind)
        {
            case ActionKind.PitchLeft:
                input.SetTouchPitch(-1f, value);
                break;
            case ActionKind.PitchRight:
                input.SetTouchPitch(1f, value);
                break;
            case ActionKind.ThrottleDown:
                input.SetTouchThrottle(-1f, value);
                break;
            case ActionKind.ThrottleUp:
                input.SetTouchThrottle(1f, value);
                break;
        }
    }
}

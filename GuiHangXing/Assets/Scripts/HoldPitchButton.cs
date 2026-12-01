using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 屏幕上的左右压杆按钮：按住持续输入，松开归零。
/// 供 WebGL 移动端浏览器使用，和键盘 A / D 共享同一套 PrototypeInput 输入。
/// </summary>
[DisallowMultipleComponent]
public sealed class HoldPitchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private PrototypeInput input;
    [SerializeField] private bool isRightDirection;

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

        if (isRightDirection)
        {
            input.SetTouchPitchRight(value);
        }
        else
        {
            input.SetTouchPitchLeft(value);
        }
    }
}

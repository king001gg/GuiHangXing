using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 入口页的编号菜单行（U1）：悬停时金色细线 + 箭头 + 说明淡入，
/// 标签颜色轻微向暖金偏移；不改变布局，不产生每帧分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class UiMenuRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private Graphic hoverFill;
    [SerializeField] private Graphic hoverBar;
    [SerializeField] private TMP_Text number;
    [SerializeField] private TMP_Text label;
    [SerializeField] private TMP_Text description;
    [SerializeField] private TMP_Text arrow;
    [SerializeField] private bool activeByDefault;

    [SerializeField] private Color labelBaseColor = new Color(0.953f, 0.937f, 0.898f, 1f);
    [SerializeField] private Color labelHoverColor = new Color(1f, 0.969f, 0.913f, 1f);
    [SerializeField] private Color numberBaseColor = new Color(0.655f, 0.682f, 0.663f, 1f);
    [SerializeField] private Color numberHoverColor = new Color(0.843f, 0.718f, 0.478f, 1f);
    [SerializeField] private Color fillColor = new Color(0.843f, 0.718f, 0.478f, 0.065f);
    [SerializeField] private Color barColor = new Color(0.843f, 0.718f, 0.478f, 0.95f);

    private bool hovered;
    private bool selected;
    private bool pressed;
    private bool wasInteractable;
    private float hover;
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
        wasInteractable = button == null || button.IsInteractable();
        hovered = false;
        hover = activeByDefault ? 1f : 0f;
        Apply(hover);
    }

    private void Update()
    {
        bool interactable = button == null || button.IsInteractable();
        float target = interactable && (hovered || selected || activeByDefault) ? 1f : 0f;
        bool stateChanged = wasInteractable != interactable;
        wasInteractable = interactable;
        if (Mathf.Approximately(hover, target) && !stateChanged) return;

        hover = Mathf.MoveTowards(hover, target, Time.unscaledDeltaTime * 6.5f);
        Apply(hover);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
        Apply(hover);
    }

    public void OnSelect(BaseEventData eventData)
    {
        selected = true;
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressed = eventData.button == PointerEventData.InputButton.Left &&
                  (button == null || button.IsInteractable());
        Apply(hover);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
        Apply(hover);
    }

    private void Apply(float t)
    {
        float eased = t * t * (3f - 2f * t);

        if (hoverFill != null) hoverFill.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * eased);
        if (hoverBar != null) hoverBar.color = new Color(barColor.r, barColor.g, barColor.b, barColor.a * eased);
        if (arrow != null) arrow.color = new Color(arrow.color.r, arrow.color.g, arrow.color.b, eased);
        if (label != null) label.color = Color.Lerp(labelBaseColor, labelHoverColor, eased);
        if (number != null) number.color = Color.Lerp(numberBaseColor, numberHoverColor, eased);
        if (pressed)
        {
            if (label != null) label.color = new Color(labelHoverColor.r, labelHoverColor.g, labelHoverColor.b, 0.7f);
            if (hoverFill != null) hoverFill.color = new Color(fillColor.r, fillColor.g, fillColor.b, 0.14f);
        }
        if (description != null)
        {
            Color descColor = new Color(0.82f, 0.816f, 0.784f, Mathf.Lerp(0.82f, 1f, eased));
            description.color = descColor;
        }

        if (button != null && !button.IsInteractable())
        {
            Color disabled = new Color(0.655f, 0.682f, 0.663f, 0.45f);
            if (label != null) label.color = disabled;
            if (number != null) number.color = disabled;
            if (description != null) description.color = disabled;
        }
    }
}

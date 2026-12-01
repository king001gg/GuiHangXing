using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 入口页的编号菜单行（U1）：悬停时金色细线 + 箭头 + 说明淡入，
/// 标签颜色轻微向暖金偏移；不改变布局，不产生每帧分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class UiMenuRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Graphic hoverFill;
    [SerializeField] private Graphic hoverBar;
    [SerializeField] private TMP_Text number;
    [SerializeField] private TMP_Text label;
    [SerializeField] private TMP_Text description;
    [SerializeField] private TMP_Text arrow;
    [SerializeField] private bool activeByDefault;

    [SerializeField] private Color labelBaseColor = new Color(0.918f, 0.945f, 0.965f, 1f);
    [SerializeField] private Color labelHoverColor = new Color(0.941f, 0.722f, 0.376f, 1f);
    [SerializeField] private Color numberBaseColor = new Color(0.373f, 0.478f, 0.557f, 1f);
    [SerializeField] private Color numberHoverColor = new Color(0.941f, 0.722f, 0.376f, 1f);
    [SerializeField] private Color fillColor = new Color(0.941f, 0.722f, 0.376f, 0.075f);
    [SerializeField] private Color barColor = new Color(0.941f, 0.722f, 0.376f, 0.9f);

    private bool hovered;
    private float hover;

    private void Awake()
    {
        hovered = activeByDefault;
        hover = activeByDefault ? 1f : 0f;
        Apply(hover);
    }

    private void Update()
    {
        float target = hovered ? 1f : 0f;
        if (Mathf.Approximately(hover, target)) return;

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
    }

    private void Apply(float t)
    {
        float eased = t * t * (3f - 2f * t);

        if (hoverFill != null) hoverFill.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * eased);
        if (hoverBar != null) hoverBar.color = new Color(barColor.r, barColor.g, barColor.b, barColor.a * eased);
        if (arrow != null) arrow.color = new Color(arrow.color.r, arrow.color.g, arrow.color.b, eased);
        if (label != null) label.color = Color.Lerp(labelBaseColor, labelHoverColor, eased);
        if (number != null) number.color = Color.Lerp(numberBaseColor, numberHoverColor, eased);
        if (description != null)
        {
            Color descColor = new Color(0.941f, 0.722f, 0.376f, Mathf.Lerp(0.62f, 0.95f, eased));
            description.color = descColor;
        }
    }
}

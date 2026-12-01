using TMPro;
using UnityEngine;

/// <summary>
/// 数字滚轮（U2 文字动效）：新数值从下方滚入、旧数值向上滚出，带遮罩裁剪。
/// 用于左上角超大高度读数；只在数值变化时动，不产生每帧网格重建。
/// </summary>
[DisallowMultipleComponent]
public sealed class UiNumberRoller : MonoBehaviour
{
    [SerializeField] private TMP_Text currentText;
    [SerializeField] private TMP_Text nextText;
    [SerializeField] private float lineHeight = 126f;
    [SerializeField] private float rollDuration = 0.18f;

    private string targetValue;
    private bool rolling;
    private float progress;

    private void Awake()
    {
        if (currentText != null) currentText.rectTransform.anchoredPosition = Vector2.zero;
        if (nextText != null)
        {
            nextText.rectTransform.anchoredPosition = new Vector2(0f, -lineHeight);
            nextText.text = currentText != null ? currentText.text : string.Empty;
        }
    }

    public void SetText(string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        targetValue = value;
        if (!rolling) StartRoll();
    }

    private void StartRoll()
    {
        rolling = true;
        progress = 0f;

        if (nextText != null)
        {
            nextText.text = targetValue;
            nextText.rectTransform.anchoredPosition = new Vector2(0f, -lineHeight);
        }
        if (currentText != null) currentText.rectTransform.anchoredPosition = Vector2.zero;
    }

    private void Update()
    {
        if (!rolling) return;

        progress += Time.deltaTime / Mathf.Max(0.01f, rollDuration);
        float t = Mathf.Clamp01(progress);
        float eased = 1f - (1f - t) * (1f - t);

        if (currentText != null) currentText.rectTransform.anchoredPosition = new Vector2(0f, eased * lineHeight);
        if (nextText != null) nextText.rectTransform.anchoredPosition = new Vector2(0f, -lineHeight + eased * lineHeight);

        if (t < 1f) return;

        rolling = false;
        string shown = targetValue;
        if (currentText != null) currentText.text = shown;
        if (currentText != null) currentText.rectTransform.anchoredPosition = Vector2.zero;
        if (nextText != null) nextText.rectTransform.anchoredPosition = new Vector2(0f, -lineHeight);

        if (currentText != null && currentText.text != targetValue) StartRoll();
    }
}

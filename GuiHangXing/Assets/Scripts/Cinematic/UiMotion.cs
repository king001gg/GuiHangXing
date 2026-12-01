using UnityEngine;
using UnityEngine.UI;

/// <summary>缓动函数集合（纯静态，无分配）。</summary>
public static class UiEase
{
    public static float OutCubic(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        return t * t * t + 1f;
    }

    public static float OutQuart(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        return 1f - t * t * t * t;
    }

    public static float OutExpo(float t)
    {
        t = Mathf.Clamp01(t);
        return t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
    }

    public static float InOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }
}

/// <summary>
/// UI 入场动效：激活时淡入 + 轻微位移，用于关卡简报、结算面板、飞行 HUD。
/// 每次 OnEnable 播放一次，不产生每帧托管分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class UiEntrance : MonoBehaviour
{
    [SerializeField] private float duration = 0.38f;
    [SerializeField] private float delay = 0f;
    [SerializeField] private Vector2 slideOffset = new Vector2(0f, -26f);

    private CanvasGroup group;
    private RectTransform rect;
    private Vector2 targetPosition;
    private float elapsed;
    private bool playing;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        rect = transform as RectTransform;
        if (rect != null) targetPosition = rect.anchoredPosition;
    }

    private void OnEnable()
    {
        if (group == null) return;
        elapsed = 0f;
        playing = true;
        group.alpha = 0f;
        if (rect != null) rect.anchoredPosition = targetPosition + slideOffset;
        group.blocksRaycasts = false;
    }

    private void Update()
    {
        if (!playing || group == null) return;

        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01((elapsed - delay) / Mathf.Max(0.01f, duration));
        float eased = UiEase.OutCubic(t);

        group.alpha = eased;
        if (rect != null)
        {
            rect.anchoredPosition = Vector2.LerpUnclamped(targetPosition + slideOffset, targetPosition, eased);
        }

        if (t >= 1f)
        {
            playing = false;
            group.alpha = 1f;
            group.blocksRaycasts = true;
            if (rect != null) rect.anchoredPosition = targetPosition;
        }
    }
}

/// <summary>呼吸/脉冲：用于警告文字、倒计时数字等，让画面“活”起来。</summary>
[DisallowMultipleComponent]
public sealed class UiPulse : MonoBehaviour
{
    [SerializeField] private Graphic target;
    [SerializeField] private float speed = 3.2f;
    [SerializeField] private float minAlpha = 0.55f;
    [SerializeField] private float maxAlpha = 1f;
    [SerializeField] private float scaleAmplitude = 0.02f;

    private Color baseColor;
    private Vector3 baseScale;
    private bool initialized;

    private void Awake()
    {
        if (target == null) target = GetComponent<Graphic>();
        if (target != null) baseColor = target.color;
        baseScale = transform.localScale;
        initialized = true;
    }

    private void OnEnable()
    {
        if (!initialized) return;
        if (target != null) target.color = baseColor;
        transform.localScale = baseScale;
    }

    private void Update()
    {
        if (target == null) return;

        float wave = (Mathf.Sin(Time.unscaledTime * speed) + 1f) * 0.5f;
        Color color = baseColor;
        color.a = Mathf.Lerp(minAlpha, maxAlpha, wave);
        target.color = color;

        if (scaleAmplitude > 0.0001f)
        {
            transform.localScale = baseScale * (1f + (wave - 0.5f) * 2f * scaleAmplitude);
        }
    }
}

/// <summary>按钮悬停微交互：轻微放大 + 提亮，让 UI 更有“手感”。</summary>
[DisallowMultipleComponent]
public sealed class UiButtonHover : MonoBehaviour,
    UnityEngine.EventSystems.IPointerEnterHandler,
    UnityEngine.EventSystems.IPointerExitHandler
{
    [SerializeField] private float hoverScale = 1.025f;
    [SerializeField] private float speed = 10f;

    private Vector3 baseScale;
    private float targetScale = 1f;
    private bool initialized;

    private void Awake()
    {
        baseScale = transform.localScale;
        targetScale = 1f;
        initialized = true;
    }

    private void OnDisable()
    {
        if (!initialized) return;
        transform.localScale = baseScale;
        targetScale = 1f;
    }

    private void Update()
    {
        if (!initialized) return;
        transform.localScale = Vector3.Lerp(
            transform.localScale,
            baseScale * targetScale,
            Time.unscaledDeltaTime * speed);
    }

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
    {
        targetScale = hoverScale;
    }

    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
    {
        targetScale = 1f;
    }
}

/// <summary>进度条平滑：把 fillAmount 以缓动方式趋近目标值。</summary>
[DisallowMultipleComponent]
public sealed class UiFillSmoother : MonoBehaviour
{
    [SerializeField] private Image target;
    [SerializeField] private float speed = 6f;

    private float targetValue;
    private float currentValue;
    private bool initialized;

    private void Awake()
    {
        if (target == null) target = GetComponent<Image>();
        if (target != null) currentValue = target.fillAmount = 0f;
        initialized = true;
    }

    public void SetValue(float value01)
    {
        targetValue = Mathf.Clamp01(value01);
    }

    private void Update()
    {
        if (!initialized || target == null) return;
        currentValue = Mathf.Lerp(currentValue, targetValue, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
        target.fillAmount = currentValue;
    }
}

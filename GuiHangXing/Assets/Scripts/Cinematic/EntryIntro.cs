using System.Collections;
using UnityEngine;

/// <summary>
/// 入口页标题与按钮的编排入场：逐个淡入 + 上移，营造“开机画面”感。
/// 由 Entry 场景构建器把需要的元素按顺序传进来。
/// </summary>
[DisallowMultipleComponent]
public sealed class EntryIntro : MonoBehaviour
{
    [SerializeField] private RectTransform[] elements;
    [SerializeField] private float stagger = 0.07f;
    [SerializeField] private float duration = 0.5f;
    [SerializeField] private Vector2 slideOffset = new Vector2(0f, -30f);

    private Vector2[] targetPositions;
    private CanvasGroup[] groups;
    private bool started;

    private void Start()
    {
        if (started || elements == null || elements.Length == 0) return;
        started = true;
        PlayAsync();
    }

    private void PlayAsync()
    {
        targetPositions = new Vector2[elements.Length];
        groups = new CanvasGroup[elements.Length];

        for (int i = 0; i < elements.Length; i++)
        {
            RectTransform rect = elements[i];
            if (rect == null) continue;

            targetPositions[i] = rect.anchoredPosition;

            CanvasGroup group = rect.GetComponent<CanvasGroup>();
            if (group == null) group = rect.gameObject.AddComponent<CanvasGroup>();
            groups[i] = group;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            rect.anchoredPosition = targetPositions[i] + slideOffset;
        }

        StartCoroutine(Animate());
    }

    private IEnumerator Animate()
    {
        float elapsed = 0f;
        float total = duration + stagger * Mathf.Max(0, elements.Length - 1);

        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;

            for (int i = 0; i < elements.Length; i++)
            {
                if (elements[i] == null || groups[i] == null) continue;

                float local = Mathf.Clamp01((elapsed - stagger * i) / duration);
                float eased = UiEase.OutCubic(local);
                groups[i].alpha = eased;
                elements[i].anchoredPosition = Vector2.LerpUnclamped(
                    targetPositions[i] + slideOffset,
                    targetPositions[i],
                    eased);

                if (local >= 1f) groups[i].blocksRaycasts = true;
            }

            yield return null;
        }

        for (int i = 0; i < elements.Length; i++)
        {
            if (elements[i] == null || groups[i] == null) continue;
            groups[i].alpha = 1f;
            groups[i].blocksRaycasts = true;
            elements[i].anchoredPosition = targetPositions[i];
        }
    }
}

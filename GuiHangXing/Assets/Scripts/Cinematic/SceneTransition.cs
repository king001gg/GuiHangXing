using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 场景切换黑场过渡：
///   - 应用启动时从黑场淡入；
///   - 入口 → 关卡 / 关卡 → 入口时先淡出到黑，再加载场景并淡入；
///   - 覆盖层使用独立 Overlay Canvas（sortingOrder 9000），跨场景常驻。
/// </summary>
public static class SceneTransition
{
    private const float DefaultFadeOut = 0.28f;
    private const float DefaultFadeIn = 0.45f;

    private static SceneTransitionOverlay overlay;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Ensure().PlayFadeIn(0.8f);
    }

    public static void Load(string sceneName)
    {
        Ensure().FadeOutThenLoad(() => SceneManager.LoadScene(sceneName));
    }

    public static void Load(int sceneBuildIndex)
    {
        Ensure().FadeOutThenLoad(() => SceneManager.LoadScene(sceneBuildIndex));
    }

    public static void ReloadCurrent()
    {
        Ensure().FadeOutThenLoad(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));
    }

    private static SceneTransitionOverlay Ensure()
    {
        if (overlay != null) return overlay;

        SceneTransitionOverlay existing = Object.FindObjectOfType<SceneTransitionOverlay>();
        if (existing != null)
        {
            overlay = existing;
            return overlay;
        }

        GameObject root = new GameObject("Scene Transition");
        overlay = root.AddComponent<SceneTransitionOverlay>();
        return overlay;
    }
}

public sealed class SceneTransitionOverlay : MonoBehaviour
{
    private CanvasGroup group;
    private Image image;
    private bool built;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        Build();
    }

    private void Build()
    {
        if (built) return;
        built = true;

        GameObject canvasObject = new GameObject("Transition Canvas", typeof(Canvas), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9000;

        group = canvasObject.GetComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 1f;

        GameObject imageObject = new GameObject("Black", typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(canvasObject.transform, false);

        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        image = imageObject.GetComponent<Image>();
        image.sprite = CreateWhiteSprite();
        image.color = Color.black;
        image.raycastTarget = false;
    }

    private static Sprite CreateWhiteSprite()
    {
        Texture2D texture = Texture2D.whiteTexture;
        return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 1f);
    }

    public void PlayFadeIn(float duration)
    {
        Build();
        StopAllCoroutines();
        StartCoroutine(FadeTo(0f, duration));
    }

    public void FadeOutThenLoad(System.Action loadAction)
    {
        Build();
        StopAllCoroutines();
        StartCoroutine(FadeOutAndLoad(loadAction));
    }

    private IEnumerator FadeOutAndLoad(System.Action loadAction)
    {
        yield return FadeTo(1f, SceneTransitionDuration.FadeOut);
        if (loadAction != null) loadAction();
        yield return null;
        yield return FadeTo(0f, SceneTransitionDuration.FadeIn);
    }

    private IEnumerator FadeTo(float target, float duration)
    {
        if (group == null) yield break;

        float start = group.alpha;
        if (duration <= 0.001f)
        {
            group.alpha = target;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        group.alpha = target;
    }
}

internal static class SceneTransitionDuration
{
    public const float FadeOut = 0.28f;
    public const float FadeIn = 0.45f;
}

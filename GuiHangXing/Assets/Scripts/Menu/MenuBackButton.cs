using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 常驻“返回菜单”按钮：运行时在独立 Overlay Canvas 上生成一个按钮，
/// 点击后回到游戏入口（主菜单）。任何关卡场景挂上它就有可见的退出入口，
/// 不再只依赖 Esc 快捷键。
///
/// 位置/尺寸通过序列化字段配置，由场景构建器按场景 UI 布局分别设置。
/// 只创建一次 UI 对象，不在每帧产生托管分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class MenuBackButton : MonoBehaviour
{
    [Header("外观")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private string label = "← 返回菜单";
    [SerializeField] private Color backgroundColor = new Color(0.016f, 0.024f, 0.039f, 0.55f);
    [SerializeField] private Color textColor = new Color(0.918f, 0.945f, 0.965f);

    [Header("布局（1920×1080 参考分辨率）")]
    [Tooltip("Canvas 归一化锚点")]
    [SerializeField] private Vector2 anchor = new Vector2(1f, 1f);
    [SerializeField] private Vector2 pivot = new Vector2(1f, 1f);
    [SerializeField] private Vector2 anchoredPosition = new Vector2(-36f, -520f);
    [SerializeField] private Vector2 size = new Vector2(250f, 58f);
    [SerializeField] private float fontSize = 17f;

    [Header("行为")]
    [SerializeField] private string entrySceneName = "GuiHangXingEntry";

    private GameObject menuCanvas;
    private bool requestedVisible = true;

    public void SetVisible(bool visible)
    {
        requestedVisible = visible;
        if (menuCanvas != null) menuCanvas.SetActive(visible);
    }

    private void OnDestroy()
    {
        if (menuCanvas != null) Destroy(menuCanvas);
    }

    private void Start()
    {
        EnsureEventSystem();
        CreateButton();
    }

    private void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private void CreateButton()
    {
        if (menuCanvas != null) return;
        GameObject canvasObject = new GameObject(
            "Menu Back Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        menuCanvas = canvasObject;
        menuCanvas.SetActive(requestedVisible);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        GameObject buttonObject = new GameObject(
            "Menu Back Button", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(canvasObject.transform, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Image image = buttonObject.GetComponent<Image>();
        image.color = backgroundColor;
        image.raycastTarget = true;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;

        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(ReturnToMenu);

        Color borderColor = new Color(0.843f, 0.718f, 0.478f, 0.32f);
        CreateBorderLine(buttonObject.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f), borderColor);
        CreateBorderLine(buttonObject.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), borderColor);
        CreateBorderLine(buttonObject.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(1f, 0f), borderColor);
        CreateBorderLine(buttonObject.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(1f, 0f), borderColor);

        // 悬停/入场微交互。
        buttonObject.AddComponent<UiButtonHover>();
        buttonObject.AddComponent<UiEntrance>();

        GameObject textObject = new GameObject("Label", typeof(RectTransform));
        textObject.transform.SetParent(buttonObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = fontSize;
        text.text = label;
        text.color = textColor;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
    }

    private static void CreateBorderLine(
        Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 size, Color color)
    {
        GameObject line = new GameObject("Border", typeof(RectTransform), typeof(Image));
        line.transform.SetParent(parent, false);
        RectTransform rect = line.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        Image image = line.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private void ReturnToMenu()
    {
        GameAudio audio = GameAudio.Instance;
        if (audio != null) audio.PlayClick();
        SceneTransition.Load(entrySceneName);
    }
}

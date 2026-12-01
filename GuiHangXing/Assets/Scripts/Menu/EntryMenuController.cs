using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 游戏入口（主菜单）交互：
///   - “开始发射”进入第二关：发射入轨；
///   - “原型任务”进入第一版四任务原型；
///   - “操作说明”打开键位说明面板。
///
/// 入口页负责：启动程序化音频、播放 UI 点击音、黑场转场。
/// 键盘快捷键：
///   Enter / 空格：开始发射；P：原型任务；I：操作说明；Esc：关闭说明；V：静音。
/// </summary>
[DisallowMultipleComponent]
public sealed class EntryMenuController : MonoBehaviour
{
    private const string Level2SceneName = "GuiHangXingLevel2";
    private const string PrototypeSceneName = "GuiHangXingPrototype";

    [Header("按钮")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button prototypeButton;
    [SerializeField] private Button instructionsButton;
    [SerializeField] private Button closeInstructionsButton;

    [Header("面板")]
    [SerializeField] private GameObject instructionsPanel;

    private void Awake()
    {
        if (startButton != null) startButton.onClick.AddListener(HandleStartClicked);
        if (prototypeButton != null) prototypeButton.onClick.AddListener(HandlePrototypeClicked);
        if (instructionsButton != null) instructionsButton.onClick.AddListener(HandleInstructionsClicked);
        if (closeInstructionsButton != null) closeInstructionsButton.onClick.AddListener(HandleCloseInstructionsClicked);

        if (instructionsPanel != null) instructionsPanel.SetActive(false);
    }

    private void Start()
    {
        GameAudio.Ensure();
        GameAudio.Instance.SetAmbient(0.25f);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.V))
        {
            GameAudio audio = GameAudio.Instance;
            if (audio != null) audio.ToggleMute();
        }

        bool instructionsOpen = instructionsPanel != null && instructionsPanel.activeSelf;

        if (instructionsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape) ||
                Input.GetKeyDown(KeyCode.I) ||
                Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                CloseInstructions();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Input.GetKeyDown(KeyCode.Space))
        {
            PlayClick();
            StartLevel2();
            return;
        }

        if (Input.GetKeyDown(KeyCode.P))
        {
            PlayClick();
            StartPrototype();
            return;
        }

        if (Input.GetKeyDown(KeyCode.I))
        {
            PlayClick();
            ToggleInstructions();
        }
    }

    // ---------------- 按钮回调 ----------------

    private void HandleStartClicked()
    {
        PlayClick();
        StartLevel2();
    }

    private void HandlePrototypeClicked()
    {
        PlayClick();
        StartPrototype();
    }

    private void HandleInstructionsClicked()
    {
        PlayClick();
        ToggleInstructions();
    }

    private void HandleCloseInstructionsClicked()
    {
        PlayClick();
        CloseInstructions();
    }

    private void StartLevel2()
    {
        SceneTransition.Load(Level2SceneName);
    }

    private void StartPrototype()
    {
        SceneTransition.Load(PrototypeSceneName);
    }

    private void ToggleInstructions()
    {
        if (instructionsPanel == null) return;
        instructionsPanel.SetActive(!instructionsPanel.activeSelf);
    }

    private void CloseInstructions()
    {
        if (instructionsPanel != null) instructionsPanel.SetActive(false);
    }

    private static void PlayClick()
    {
        GameAudio audio = GameAudio.Instance;
        if (audio != null) audio.PlayClick();
    }
}

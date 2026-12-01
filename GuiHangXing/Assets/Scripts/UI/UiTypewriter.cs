using TMPro;
using UnityEngine;

/// <summary>
/// 简报打字机（U2 文字动效）：OnEnable 时从 0 个字符开始逐字显示。
/// 使用 TMP.maxVisibleCharacters，不修改文本、无每帧分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class UiTypewriter : MonoBehaviour
{
    [SerializeField] private TMP_Text target;
    [SerializeField] private float charactersPerSecond = 48f;
    [SerializeField] private float startDelay = 0.15f;
    [SerializeField] private bool playOnEnable = true;

    private float elapsed;
    private float shown;
    private int totalCharacters;
    private bool playing;

    private void OnEnable()
    {
        if (!playOnEnable) return;
        playing = true;
        elapsed = 0f;
        shown = 0f;
        if (target != null)
        {
            target.maxVisibleCharacters = 0;
            target.ForceMeshUpdate();
            totalCharacters = target.textInfo.characterCount;
        }
    }

    private void Update()
    {
        if (!playing || target == null) return;

        elapsed += Time.deltaTime;
        if (elapsed < startDelay) return;

        shown += charactersPerSecond * Time.deltaTime;
        int visible = Mathf.Clamp(Mathf.FloorToInt(shown), 0, totalCharacters);
        target.maxVisibleCharacters = visible;

        if (visible >= totalCharacters) playing = false;
    }
}

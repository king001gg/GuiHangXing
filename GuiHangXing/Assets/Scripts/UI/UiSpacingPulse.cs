using TMPro;
using UnityEngine;

/// <summary>
/// 倒计时字距脉冲（U2 文字动效）：每秒一次，字距轻微扩张再收回。
/// </summary>
[DisallowMultipleComponent]
public sealed class UiSpacingPulse : MonoBehaviour
{
    [SerializeField] private TMP_Text target;
    [SerializeField] private float baseSpacing = 4f;
    [SerializeField] private float amplitude = 8f;
    [SerializeField] private float frequency = 1f;

    private void Awake()
    {
        if (target == null) target = GetComponent<TMP_Text>();
        if (target != null) target.characterSpacing = baseSpacing;
    }

    private void Update()
    {
        if (target == null) return;
        float phase = 1f - Mathf.Repeat(Time.unscaledTime * frequency, 1f);
        float pulse = phase * phase;
        target.characterSpacing = baseSpacing + amplitude * pulse;
    }
}

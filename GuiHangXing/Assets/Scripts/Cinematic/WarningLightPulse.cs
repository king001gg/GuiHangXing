using UnityEngine;

/// <summary>
/// 发射塔警示灯：正弦波控制自发光强度 + 点光源亮度，带相位偏移，零 GC。
/// 由场景构建器挂在每个警示灯珠上。
/// </summary>
[DisallowMultipleComponent]
public sealed class WarningLightPulse : MonoBehaviour
{
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private Light targetLight;
    [SerializeField] private Color baseColor = new Color(1f, 0.16f, 0.08f);
    [SerializeField] private float baseIntensity = 1.6f;
    [SerializeField] private float frequency = 0.8f;
    [SerializeField] private float phase = 0f;

    private Material instanceMaterial;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Start()
    {
        if (targetRenderer != null)
        {
            instanceMaterial = targetRenderer.material;
        }
    }

    private void OnDestroy()
    {
        if (instanceMaterial != null)
        {
            Destroy(instanceMaterial);
            instanceMaterial = null;
        }
    }

    private void Update()
    {
        float wave = 0.5f + 0.5f * Mathf.Sin((Time.time + phase) * frequency * Mathf.PI * 2f);
        float value = Mathf.Lerp(0.25f, 1f, wave);

        if (instanceMaterial != null)
        {
            instanceMaterial.SetColor(EmissionColorId, baseColor * (baseIntensity * value));
        }

        if (targetLight != null)
        {
            targetLight.intensity = baseIntensity * value * 2.2f;
        }
    }
}

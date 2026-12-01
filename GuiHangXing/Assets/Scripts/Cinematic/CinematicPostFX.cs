using UnityEngine;

/// <summary>
/// 电影感后处理（Built-in 渲染管线，自研 shader，不依赖第三方包）。
///
/// 链路：
///   1. 亮度预过滤（半分辨率）提取 Bloom；
///   2. 可分离高斯模糊（多级：1/2 与 1/4 分辨率）；
///   3. 合成：Bloom 叠加 → 曝光 → ACES 色调映射 → 冷暖分级 →
///      饱和度/对比度 → 暗角 → 胶片颗粒 → 黑场转场。
///
/// WebGL 性能策略：
///   - Auto 档在移动端自动降级（只保留 1/2 分辨率、1 轮模糊）；
///   - 桌面端保留两级 Bloom；渲染目标格式优先 HDR，不支持时回退 LDR；
///   - 不使用每帧 new 材质/RenderTexture，临时 RT 全部走 GetTemporary。
/// </summary>
[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
[DefaultExecutionOrder(60)]
public sealed class CinematicPostFX : MonoBehaviour
{
    public enum Quality
    {
        Auto = 0,
        High = 1,
        Medium = 2,
        Low = 3
    }

    [Header("资源")]
    [SerializeField] private Shader postShader;

    [Header("画质")]
    [SerializeField] private Quality quality = Quality.Auto;

    [Header("Bloom")]
    [SerializeField] private float bloomThreshold = 0.78f;
    [SerializeField] private float bloomKnee = 0.28f;
    [SerializeField] private float bloomStrength = 0.85f;

    [Header("色调 / 分级")]
    [SerializeField] private float exposure = 1.08f;
    [Range(0f, 2f)] [SerializeField] private float saturation = 1.06f;
    [Range(0.5f, 1.5f)] [SerializeField] private float contrast = 1.05f;
    [SerializeField] private Color shadowTint = new Color(0.86f, 0.92f, 1.10f, 1f);
    [SerializeField] private Color highlightTint = new Color(1.10f, 1.02f, 0.90f, 1f);

    [Header("画面质感")]
    [Range(0f, 1.5f)] [SerializeField] private float vignette = 0.38f;
    [Range(0f, 0.08f)] [SerializeField] private float grain = 0.014f;
    [Range(0f, 1f)] [SerializeField] private float heatHaze = 0f;

    [Header("转场")]
    [Range(0f, 1f)] [SerializeField] private float fade = 0f;

    private Camera targetCamera;
    private Material material;
    private bool resolved;
    private bool useHighQuality;

    private static readonly int BloomThresholdId = Shader.PropertyToID("_BloomThreshold");
    private static readonly int BloomKneeId = Shader.PropertyToID("_BloomKnee");
    private static readonly int BloomStrengthId = Shader.PropertyToID("_BloomStrength");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int SaturationId = Shader.PropertyToID("_Saturation");
    private static readonly int ContrastId = Shader.PropertyToID("_Contrast");
    private static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
    private static readonly int HighlightTintId = Shader.PropertyToID("_HighlightTint");
    private static readonly int VignetteId = Shader.PropertyToID("_Vignette");
    private static readonly int GrainId = Shader.PropertyToID("_Grain");
    private static readonly int HeatHazeId = Shader.PropertyToID("_HeatHaze");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int TexelSizeId = Shader.PropertyToID("_TexelSize");
    private static readonly int BlurDirId = Shader.PropertyToID("_BlurDir");
    private static readonly int BloomTexAId = Shader.PropertyToID("_BloomTexA");
    private static readonly int BloomTexBId = Shader.PropertyToID("_BloomTexB");

    public float Fade
    {
        get { return fade; }
        set { fade = Mathf.Clamp01(value); }
    }

    private void Awake()
    {
        targetCamera = GetComponent<Camera>();
        ResolveQuality();
    }

    private void ResolveQuality()
    {
        if (resolved) return;
        resolved = true;

        bool mobile = Application.isMobilePlatform;
        Quality resolvedQuality = quality;

        if (quality == Quality.Auto)
        {
            resolvedQuality = mobile ? Quality.Low : Quality.High;
        }

        useHighQuality = resolvedQuality == Quality.High || resolvedQuality == Quality.Medium;
    }

    private void OnEnable()
    {
        if (material == null && postShader != null)
        {
            material = new Material(postShader);
            material.hideFlags = HideFlags.HideAndDontSave;
        }
    }

    private void OnDisable()
    {
        if (material != null)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
            material = null;
        }
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (material == null || targetCamera == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        RenderTextureFormat format = RenderTextureFormat.Default;
        if (targetCamera.allowHDR && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR))
        {
            format = RenderTextureFormat.DefaultHDR;
        }

        int halfWidth = Mathf.Max(1, source.width / 2);
        int halfHeight = Mathf.Max(1, source.height / 2);
        int quarterWidth = Mathf.Max(1, halfWidth / 2);
        int quarterHeight = Mathf.Max(1, halfHeight / 2);

        RenderTexture halfA = RenderTexture.GetTemporary(halfWidth, halfHeight, 0, format);
        RenderTexture halfB = RenderTexture.GetTemporary(halfWidth, halfHeight, 0, format);
        RenderTexture blurTemp = RenderTexture.GetTemporary(halfWidth, halfHeight, 0, format);

        material.SetFloat(BloomThresholdId, bloomThreshold);
        material.SetFloat(BloomKneeId, bloomKnee);
        Graphics.Blit(source, halfA, material, 0);

        BlurHorizontal(halfA, blurTemp, material);
        BlurVertical(blurTemp, halfB, material);

        RenderTexture quarterA = null;
        RenderTexture quarterB = null;
        RenderTexture quarterTemp = null;

        if (useHighQuality)
        {
            quarterA = RenderTexture.GetTemporary(quarterWidth, quarterHeight, 0, format);
            quarterB = RenderTexture.GetTemporary(quarterWidth, quarterHeight, 0, format);
            quarterTemp = RenderTexture.GetTemporary(quarterWidth, quarterHeight, 0, format);

            Graphics.Blit(halfB, quarterA);
            BlurHorizontal(quarterA, quarterTemp, material);
            BlurVertical(quarterTemp, quarterB, material);
        }

        material.SetFloat(BloomStrengthId, bloomStrength);
        material.SetFloat(ExposureId, exposure);
        material.SetFloat(SaturationId, saturation);
        material.SetFloat(ContrastId, contrast);
        material.SetColor(ShadowTintId, shadowTint);
        material.SetColor(HighlightTintId, highlightTint);
        material.SetFloat(VignetteId, vignette);
        material.SetFloat(GrainId, grain);
        material.SetFloat(HeatHazeId, heatHaze);
        material.SetFloat(FadeId, fade);

        material.SetTexture(BloomTexAId, halfB);
        material.SetTexture(BloomTexBId, useHighQuality ? quarterB : halfB);

        Graphics.Blit(source, destination, material, 2);

        if (quarterA != null) RenderTexture.ReleaseTemporary(quarterA);
        if (quarterB != null) RenderTexture.ReleaseTemporary(quarterB);
        if (quarterTemp != null) RenderTexture.ReleaseTemporary(quarterTemp);
        RenderTexture.ReleaseTemporary(blurTemp);
        RenderTexture.ReleaseTemporary(halfB);
        RenderTexture.ReleaseTemporary(halfA);
    }

    private static void BlurHorizontal(RenderTexture source, RenderTexture destination, Material mat)
    {
        mat.SetVector(TexelSizeId, new Vector4(1f / source.width, 1f / source.height, 0f, 0f));
        mat.SetVector(BlurDirId, new Vector4(1f, 0f, 0f, 0f));
        Graphics.Blit(source, destination, mat, 1);
    }

    private static void BlurVertical(RenderTexture source, RenderTexture destination, Material mat)
    {
        mat.SetVector(TexelSizeId, new Vector4(1f / source.width, 1f / source.height, 0f, 0f));
        mat.SetVector(BlurDirId, new Vector4(0f, 1f, 0f, 0f));
        Graphics.Blit(source, destination, mat, 1);
    }

    /// <summary>入口/关卡切换时的黑场淡入淡出可由外部调用。</summary>
    public void SetFade(float value)
    {
        fade = Mathf.Clamp01(value);
    }

    /// <summary>临时修改曝光（点火瞬间可用）。</summary>
    public void SetExposureBias(float bias)
    {
        exposure = Mathf.Max(0f, 1.08f + bias);
    }

    /// <summary>发动机尾焰热浪：0 关闭，1 最强（低空大油门时最明显）。</summary>
    public void SetHeatHaze(float value)
    {
        heatHaze = Mathf.Clamp01(value);
    }
}

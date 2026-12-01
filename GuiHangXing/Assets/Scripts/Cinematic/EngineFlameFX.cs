using UnityEngine;

/// <summary>
/// 发动机尾焰增强：在原有火焰模型上叠加两层面向相机的加法光晕，
/// 并根据推力/油门做闪烁、缩放和发动机点光强度变化。
/// 运行时生成柔光贴图和网格，不依赖外部资源。
/// </summary>
[DisallowMultipleComponent]
public sealed class EngineFlameFX : MonoBehaviour
{
    [SerializeField] private KspPhysics physics;
    [SerializeField] private Transform flameRoot;
    [SerializeField] private Light engineGlow;

    [Header("光晕")]
    [SerializeField] private float innerGlowSize = 3.2f;
    [SerializeField] private float outerGlowSize = 7.5f;
    [SerializeField] private Color innerGlowColor = new Color(1f, 0.86f, 0.55f, 1f);
    [SerializeField] private Color outerGlowColor = new Color(1f, 0.55f, 0.22f, 1f);

    [Header("闪烁")]
    [SerializeField] private float lightBaseIntensity = 2.6f;
    [SerializeField] private float lightFlicker = 1.3f;

    private Transform innerGlow;
    private Transform outerGlow;
    private Renderer innerRenderer;
    private Renderer outerRenderer;
    private Material innerMaterial;
    private Material outerMaterial;
    private Camera mainCamera;
    private float seed;

    private void Start()
    {
        seed = Random.value * 50f;
        mainCamera = Camera.main;
        BuildGlow();
    }

    private void BuildGlow()
    {
        if (flameRoot == null) return;

        Texture2D glowTexture = CreateSoftCircleTexture(64);
        Shader particleShader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (particleShader == null) return;

        Mesh quadMesh = CreateQuadMesh();

        innerGlow = CreateGlowQuad("Flame Glow Inner", quadMesh, particleShader, glowTexture,
            innerGlowColor, innerGlowSize, new Vector3(0f, -1.4f, 0f), out innerRenderer, out innerMaterial);
        outerGlow = CreateGlowQuad("Flame Glow Outer", quadMesh, particleShader, glowTexture,
            outerGlowColor, outerGlowSize, new Vector3(0f, -1.8f, 0f), out outerRenderer, out outerMaterial);
    }

    private Transform CreateGlowQuad(
        string objectName, Mesh mesh, Shader shader, Texture2D texture, Color color, float size,
        Vector3 localPosition, out Renderer quadRenderer, out Material quadMaterial)
    {
        GameObject quad = new GameObject(objectName);
        quad.transform.SetParent(flameRoot, false);
        quad.transform.localPosition = localPosition;
        quad.transform.localScale = new Vector3(size, size, 1f);

        MeshFilter filter = quad.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        quadRenderer = quad.AddComponent<MeshRenderer>();
        quadMaterial = new Material(shader);
        quadMaterial.mainTexture = texture;
        quadMaterial.SetColor("_TintColor", color);
        quadMaterial.renderQueue = 3100;
        quadRenderer.sharedMaterial = quadMaterial;
        quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quadRenderer.receiveShadows = false;

        return quad.transform;
    }

    private static Mesh CreateQuadMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "Flame Glow Quad";
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Texture2D CreateSoftCircleTexture(int size)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Flame Glow Texture";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - distance);
                alpha = alpha * alpha * alpha;
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void LateUpdate()
    {
        if (physics == null || flameRoot == null) return;

        bool engineOn = physics.IsEngineOn && physics.CurrentThrust > 1f;
        float throttle = Mathf.Clamp01(physics.Throttle);

        if (mainCamera == null) mainCamera = Camera.main;
        Quaternion billboard = mainCamera != null ? mainCamera.transform.rotation : Quaternion.identity;

        if (innerGlow != null)
        {
            innerGlow.gameObject.SetActive(engineOn);
            if (engineOn)
            {
                float flicker = 1f + Mathf.PerlinNoise(Time.time * 26f, seed) * 0.35f;
                innerGlow.localScale = new Vector3(innerGlowSize * flicker, innerGlowSize * flicker, 1f) * Mathf.Lerp(0.75f, 1f, throttle);
                innerGlow.rotation = billboard;
                if (innerMaterial != null)
                {
                    Color color = innerGlowColor;
                    color.a = Mathf.Lerp(0.5f, 0.9f, Mathf.PerlinNoise(Time.time * 18f, seed + 3f));
                    innerMaterial.SetColor("_TintColor", color);
                }
            }
        }

        if (outerGlow != null)
        {
            outerGlow.gameObject.SetActive(engineOn);
            if (engineOn)
            {
                float flicker = 1f + Mathf.PerlinNoise(Time.time * 15f, seed + 7f) * 0.28f;
                outerGlow.localScale = new Vector3(outerGlowSize * flicker, outerGlowSize * flicker, 1f) * Mathf.Lerp(0.7f, 1f, throttle);
                outerGlow.rotation = billboard;
                if (outerMaterial != null)
                {
                    Color color = outerGlowColor;
                    color.a = Mathf.Lerp(0.28f, 0.55f, Mathf.PerlinNoise(Time.time * 12f, seed + 11f));
                    outerMaterial.SetColor("_TintColor", color);
                }
            }
        }

        if (engineGlow != null)
        {
            engineGlow.enabled = engineOn;
            if (engineOn)
            {
                float flicker = Mathf.PerlinNoise(Time.time * 24f, seed + 21f);
                engineGlow.intensity = lightBaseIntensity * Mathf.Lerp(0.65f, 1.15f, flicker) * Mathf.Lerp(0.6f, 1f, throttle);
            }
        }
    }
}

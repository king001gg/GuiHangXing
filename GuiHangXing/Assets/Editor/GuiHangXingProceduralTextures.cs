using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P3 程序化贴图：所有纹理在编辑器里用噪声/位图字体生成，不引入外部图片资源。
///   - Soot：发动机熏黑 / 垂直流痕；
///   - Plaque：箭体铭牌（GHX-01）；
///   - Cloud：高空云层 alpha 贴图。
/// 生成后保存为资源，供 RocketBuilder / Level2 场景复用。
/// </summary>
public static class GuiHangXingProceduralTextures
{
    private const string TextureFolder = "Assets/Textures";
    private const string MaterialFolder = "Assets/Materials";

    public static void EnsureWeatheringAssets(
        out Material sootMaterial, out Material plaqueMaterial, out Material cloudMaterial)
    {
        EnsureFolder(TextureFolder);
        EnsureFolder(MaterialFolder);

        Texture2D soot = GetOrCreateTexture(TextureFolder + "/SootNoise.asset", 256, 256, BuildSootPixels);
        Texture2D plaque = GetOrCreateTexture(TextureFolder + "/RocketPlaque.asset", 256, 128, BuildPlaquePixels);
        Texture2D cloud = GetOrCreateTexture(TextureFolder + "/CloudNoise.asset", 512, 512, BuildCloudPixels);

        sootMaterial = GetOrCreateMaterial(
            "RocketSoot", "Legacy Shaders/Transparent/Diffuse",
            new Color(0.09f, 0.075f, 0.06f, 0.7f), soot);
        plaqueMaterial = GetOrCreateMaterial(
            "RocketPlaque", "Unlit/Texture", Color.white, plaque);
        cloudMaterial = GetOrCreateMaterial(
            "CloudLayer", "Unlit/Transparent",
            new Color(1f, 1f, 1f, 1f), cloud);
        if (cloudMaterial != null)
        {
            cloudMaterial.mainTextureScale = new Vector2(6f, 6f);
            EditorUtility.SetDirty(cloudMaterial);
        }
    }

    // ---------------- 纹理生成 ----------------

    private static Color[] BuildSootPixels(int width, int height, int seed)
    {
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)width;
                float ny = y / (float)height;

                // 垂直流痕 + 低频噪声，越靠下越黑。
                float streak = Mathf.PerlinNoise(nx * 9f + 13.7f, ny * 1.6f + 4.1f);
                float blotch = Mathf.PerlinNoise(nx * 4f + 1.3f, ny * 4f + 8.9f);
                float baseNoise = Mathf.PerlinNoise(nx * 18f, ny * 22f);

                float vertical = Mathf.Clamp01((1f - ny) * 0.85f + 0.15f);
                float value = Mathf.Clamp01(blotch * 0.55f + streak * 0.3f + baseNoise * 0.15f);
                value = Mathf.Lerp(0.25f, 1f, value) * vertical;

                float alpha = Mathf.Clamp01(value * 1.25f - 0.18f) * 0.85f;
                float rgb = Mathf.Lerp(0.02f, 0.16f, value);
                pixels[y * width + x] = new Color(rgb, rgb * 0.92f, rgb * 0.85f, alpha);
            }
        }
        return pixels;
    }

    private static Color[] BuildPlaquePixels(int width, int height, int seed)
    {
        Color[] pixels = new Color[width * height];
        Color plate = new Color(0.035f, 0.06f, 0.09f, 1f);
        Color border = new Color(0.85f, 0.65f, 0.22f, 1f);
        Color ink = new Color(0.92f, 0.95f, 0.92f, 1f);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool edge = x < 5 || x >= width - 5 || y < 5 || y >= height - 5;
                bool innerEdge = x < 9 || x >= width - 9 || y < 9 || y >= height - 9;
                pixels[y * width + x] = edge ? border : (innerEdge ? border * 0.35f : plate);
            }
        }

        string text = "GHX-01";
        int scale = 9;
        int textWidth = text.Length * 6 * scale - scale;
        int startX = Mathf.Max(10, (width - textWidth) / 2);
        int startY = (height - 7 * scale) / 2;

        for (int i = 0; i < text.Length; i++)
        {
            DrawGlyph(pixels, width, height, text[i], startX + i * 6 * scale, startY, scale, ink);
        }

        // 右下角小三角标记。
        for (int i = 0; i < 12; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                int x = width - 22 - j;
                int y = height - 18 - (11 - i);
                if (x >= 0 && x < width && y >= 0 && y < height) pixels[y * width + x] = ink;
            }
        }

        return pixels;
    }

    private static Color[] BuildCloudPixels(int width, int height, int seed)
    {
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)width;
                float ny = y / (float)height;

                float fbm = 0f;
                float amplitude = 0.55f;
                float frequency = 3.5f;
                for (int octave = 0; octave < 5; octave++)
                {
                    fbm += amplitude * Mathf.PerlinNoise(nx * frequency + octave * 7.3f, ny * frequency + octave * 3.1f);
                    amplitude *= 0.5f;
                    frequency *= 2.1f;
                }

                float alpha = Mathf.Clamp01((fbm - 0.42f) * 2.2f);
                alpha *= alpha * (3f - 2f * alpha); // smoothstep 柔化边缘
                float shade = Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(fbm));
                pixels[y * width + x] = new Color(shade, shade, shade * 0.98f, alpha * 0.9f);
            }
        }
        return pixels;
    }

    // ---------------- 5x7 位图字体 ----------------

    private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
    {
        { 'G', new[] { "01111", "10000", "10000", "10011", "10001", "10001", "01110" } },
        { 'H', new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" } },
        { 'X', new[] { "10001", "10001", "01010", "00100", "01010", "10001", "10001" } },
        { '0', new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" } },
        { '1', new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" } },
        { '2', new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" } },
        { '3', new[] { "11111", "00010", "00100", "00010", "00001", "10001", "01110" } },
        { '-', new[] { "00000", "00000", "00000", "11111", "00000", "00000", "00000" } },
        { '★', new[] { "00100", "00100", "11111", "01110", "01110", "01010", "00000" } }
    };

    private static void DrawGlyph(Color[] pixels, int width, int height, char glyph, int startX, int startY, int scale, Color color)
    {
        if (!Glyphs.TryGetValue(glyph, out string[] rows)) return;

        for (int row = 0; row < rows.Length; row++)
        {
            string line = rows[row];
            for (int col = 0; col < line.Length; col++)
            {
                if (line[col] != '1') continue;
                for (int py = 0; py < scale; py++)
                {
                    for (int px = 0; px < scale; px++)
                    {
                        int x = startX + col * scale + px;
                        int y = startY + (6 - row) * scale + py;
                        if (x >= 0 && x < width && y >= 0 && y < height) pixels[y * width + x] = color;
                    }
                }
            }
        }
    }

    /// <summary>火箭箭体面板线法线贴图（程序化，无外部资源）。</summary>
    public static Texture2D GetOrCreatePanelNormal()
    {
        EnsureFolder(TextureFolder);
        const string path = TextureFolder + "/PanelLineNormal.asset";
        bool existed = AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null;
        Texture2D texture = GetOrCreateTexture(path, 512, 512, BuildPanelLineNormalPixels);
        if (!existed && texture != null)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }
        return texture;
    }

    private static Color[] BuildPanelLineNormalPixels(int width, int height, int seed)
    {
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = 0.5f;
                float ny = 0.5f;

                int sx = x % 64;
                int sy = y % 64;
                if (sx == 0 || sx == 1) nx = 0.36f;
                else if (sx == 62 || sx == 63) nx = 0.64f;
                if (sy == 0 || sy == 1) ny = 0.36f;
                else if (sy == 62 || sy == 63) ny = 0.64f;

                // 铆钉点：每个 64px 格中心做一个小凸起。
                float rx = (x % 64) - 32f;
                float ry = (y % 64) - 32f;
                float dist = Mathf.Sqrt(rx * rx + ry * ry);
                if (dist < 3.2f)
                {
                    nx = 0.5f + rx * 0.035f;
                    ny = 0.5f + ry * 0.035f;
                }

                pixels[y * width + x] = new Color(nx, ny, 1f, 1f);
            }
        }
        return pixels;
    }

    // ---------------- 资源保存 ----------------

    private static Texture2D GetOrCreateTexture(string path, int width, int height, System.Func<int, int, int, Color[]> generator)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null || texture.width != width || texture.height != height)
        {
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = System.IO.Path.GetFileNameWithoutExtension(path);
            texture.SetPixels(generator(width, height, 0));
            texture.Apply(false, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(texture, path);
        }
        return texture;
    }

    private static Material GetOrCreateMaterial(string name, string shaderName, Color color, Texture2D texture)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Shader shader = Shader.Find(shaderName);
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        if (shader == null) return null;

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null || material.shader != shader)
        {
            if (material != null) AssetDatabase.DeleteAsset(path);
            material = new Material(shader);
            material.name = name;
            AssetDatabase.CreateAsset(material, path);
        }

        if (texture != null && material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        else if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", color);
        material.renderQueue = 3000;
        EditorUtility.SetDirty(material);
        return material;
    }

    // ---------------- UI 渐变 ----------------

    /// <summary>
    /// 生成水平/垂直渐变 sprite（用于入口页左侧压暗、底部电影黑边渐变等）。
    /// 纹理与 sprite 均保存为 .asset，重复调用会复用。
    /// </summary>
    public static Sprite GetOrCreateGradientSprite(string name, Color start, Color end, bool vertical = false)
    {
        EnsureFolder(TextureFolder);
        string texturePath = TextureFolder + "/" + name + ".asset";
        string spritePath = TextureFolder + "/" + name + "Sprite.asset";

        int width = vertical ? 1 : 256;
        int height = vertical ? 256 : 1;

        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null)
        {
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = name;

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float t = vertical ? (height <= 1 ? 0f : y / (float)(height - 1)) : (width <= 1 ? 0f : x / (float)(width - 1));
                    pixels[y * width + x] = Color.Lerp(start, end, t);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            AssetDatabase.CreateAsset(texture, texturePath);
        }

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null)
        {
            sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            sprite.name = name + "Sprite";
            AssetDatabase.CreateAsset(sprite, spritePath);
        }

        return sprite;
    }

    /// <summary>
    /// 生成“保持一段不透明、后半段衰减”的压暗 sprite：
    /// 用于入口页左侧电影感压暗（前 48% 接近全黑，向右快速过渡）。
    /// </summary>
    public static Sprite GetOrCreateScrimSprite(string name, Color color, float hold, float power)
    {
        EnsureFolder(TextureFolder);
        string texturePath = TextureFolder + "/" + name + ".asset";
        string spritePath = TextureFolder + "/" + name + "Sprite.asset";

        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null)
        {
            const int width = 512;
            texture = new Texture2D(width, 1, TextureFormat.RGBA32, false);
            texture.name = name;

            Color[] pixels = new Color[width];
            for (int i = 0; i < width; i++)
            {
                float t = i / (float)(width - 1);
                float alpha = 1f;
                if (t > hold)
                {
                    float k = (t - hold) / Mathf.Max(0.0001f, 1f - hold);
                    alpha = 1f - Mathf.Pow(Mathf.Clamp01(k), power);
                }
                Color pixel = color;
                pixel.a = color.a * alpha;
                pixels[i] = pixel;
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            AssetDatabase.CreateAsset(texture, texturePath);
        }

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null)
        {
            sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            sprite.name = name + "Sprite";
            AssetDatabase.CreateAsset(sprite, spritePath);
        }

        return sprite;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}

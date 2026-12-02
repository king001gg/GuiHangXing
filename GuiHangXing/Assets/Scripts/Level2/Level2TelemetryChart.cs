using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 结算页飞行遥测曲线：用 UI Graphic 直接绘制两条折线（高度 / 水平速度），
/// 不依赖第三方图表库，也不产生每帧对象分配（仅 SetData 时重绘）。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class Level2TelemetryChart : MaskableGraphic
{
    [SerializeField] private Color altitudeColor = new Color(0.655f, 0.839f, 0.796f, 1f);
    [SerializeField] private Color speedColor = new Color(0.843f, 0.718f, 0.478f, 1f);
    [SerializeField] private Color gridColor = new Color(1f, 1f, 1f, 0.10f);
    [SerializeField] private float lineThickness = 2.2f;

    private readonly List<float> altitudes = new List<float>(512);
    private readonly List<float> speeds = new List<float>(512);
    private float maxAltitude = 70000f;
    private float maxSpeed = 2000f;
    private bool hasData;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    public void SetData(List<float> altitudeSamples, List<float> speedSamples)
    {
        altitudes.Clear();
        speeds.Clear();
        hasData = altitudeSamples != null && altitudeSamples.Count > 1;

        if (hasData)
        {
            float maxAlt = 1f;
            float maxSpd = 1f;
            for (int i = 0; i < altitudeSamples.Count; i++)
            {
                altitudes.Add(altitudeSamples[i]);
                if (altitudeSamples[i] > maxAlt) maxAlt = altitudeSamples[i];
            }
            for (int i = 0; i < speedSamples.Count; i++)
            {
                speeds.Add(speedSamples[i]);
                if (speedSamples[i] > maxSpd) maxSpd = speedSamples[i];
            }

            maxAltitude = Mathf.Max(5000f, maxAlt * 1.10f);
            maxSpeed = Mathf.Max(500f, maxSpd * 1.10f);
        }

        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = rectTransform.rect;
        if (rect.width < 4f || rect.height < 4f) return;

        // 网格：4 条横线 + 4 条竖线
        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float y = Mathf.Lerp(rect.yMin, rect.yMax, t);
            float x = Mathf.Lerp(rect.xMin, rect.xMax, t);
            AddLine(vh, new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), 1f, gridColor);
            AddLine(vh, new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), 1f, gridColor);
        }

        if (!hasData) return;

        DrawSeries(vh, altitudes, maxAltitude, altitudeColor, rect);
        DrawSeries(vh, speeds, maxSpeed, speedColor, rect);

        // 目标线：70 km / 2000 m/s（只在一屏内时绘制）
        if (maxAltitude >= 70000f)
        {
            float targetAltY = rect.yMin + rect.height * (70000f / maxAltitude);
            AddLine(vh, new Vector2(rect.xMin, targetAltY), new Vector2(rect.xMax, targetAltY), 1f,
                new Color(0.35f, 0.95f, 0.9f, 0.18f));
        }
        if (maxSpeed >= 2000f)
        {
            float targetSpdY = rect.yMin + rect.height * (2000f / maxSpeed);
            AddLine(vh, new Vector2(rect.xMin, targetSpdY), new Vector2(rect.xMax, targetSpdY), 1f,
                new Color(1f, 0.77f, 0.3f, 0.18f));
        }
    }

    private void DrawSeries(VertexHelper vh, List<float> samples, float normalizeMax, Color color, Rect rect)
    {
        if (samples == null || samples.Count < 2) return;

        int count = samples.Count;
        Vector2 previous = Vector2.zero;

        for (int i = 0; i < count; i++)
        {
            float x = rect.xMin + rect.width * (i / (float)(count - 1));
            float value = Mathf.Clamp01(samples[i] / Mathf.Max(0.001f, normalizeMax));
            Vector2 point = new Vector2(x, rect.yMin + rect.height * value);

            if (i > 0)
            {
                AddLine(vh, previous, point, lineThickness * 3.2f, new Color(color.r, color.g, color.b, 0.12f));
                AddLine(vh, previous, point, lineThickness, color);
            }
            previous = point;
        }
    }

    private static void AddDashedLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color color, float dash, float gap)
    {
        Vector2 direction = b - a;
        float length = direction.magnitude;
        if (length < 0.001f) return;
        Vector2 unit = direction / length;
        float cursor = 0f;
        while (cursor < length)
        {
            float end = Mathf.Min(cursor + dash, length);
            AddLine(vh, a + unit * cursor, a + unit * end, thickness, color);
            cursor += dash + gap;
        }
    }

    private static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color color)
    {
        Vector2 direction = b - a;
        if (direction.sqrMagnitude < 0.000001f) return;

        direction.Normalize();
        Vector2 normal = new Vector2(-direction.y, direction.x) * (thickness * 0.5f);

        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;

        int start = vh.currentVertCount;
        vertex.position = a - normal; vh.AddVert(vertex);
        vertex.position = a + normal; vh.AddVert(vertex);
        vertex.position = b + normal; vh.AddVert(vertex);
        vertex.position = b - normal; vh.AddVert(vertex);

        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }
}

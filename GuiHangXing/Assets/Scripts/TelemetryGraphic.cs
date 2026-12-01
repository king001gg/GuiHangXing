using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 轻量飞行遥测曲线：记录高度和水平速度，在结算界面用线段绘制。
/// 使用固定长度数组，采样时没有托管分配；只在结算时重建一次网格。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class TelemetryGraphic : MaskableGraphic
{
    private const int MaxSamples = 512;

    private readonly float[] altitudeSamples = new float[MaxSamples];
    private readonly float[] horizontalSamples = new float[MaxSamples];
    private int sampleCount;
    private float maxAltitude = 1f;
    private float maxHorizontal = 1f;

    private static readonly Color32 GridColor = new Color32(70, 105, 130, 70);
    private static readonly Color32 BorderColor = new Color32(120, 185, 205, 110);
    private static readonly Color32 AltitudeColor = new Color32(90, 255, 220, 255);
    private static readonly Color32 SpeedColor = new Color32(255, 190, 70, 255);

    private void Awake()
    {
        raycastTarget = false;
    }

    public void Clear()
    {
        sampleCount = 0;
        maxAltitude = 1f;
        maxHorizontal = 1f;
        SetVerticesDirty();
    }

    /// <summary>飞行中按固定间隔调用；只写数组，不重建 UI。</summary>
    public void AddSample(float altitude, float horizontalVelocity)
    {
        if (sampleCount >= MaxSamples) return;

        altitudeSamples[sampleCount] = Mathf.Max(0f, altitude);
        horizontalSamples[sampleCount] = Mathf.Max(0f, horizontalVelocity);
        if (altitudeSamples[sampleCount] > maxAltitude) maxAltitude = altitudeSamples[sampleCount];
        if (horizontalSamples[sampleCount] > maxHorizontal) maxHorizontal = horizontalSamples[sampleCount];
        sampleCount++;
    }

    /// <summary>结算时调用一次，生成曲线网格。</summary>
    public void Commit()
    {
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = rectTransform.rect;
        float width = rect.width;
        float height = rect.height;
        if (width <= 1f || height <= 1f) return;

        float left = rect.xMin + 3f;
        float right = rect.xMax - 3f;
        float bottom = rect.yMin + 3f;
        float top = rect.yMax - 3f;

        // 网格。
        for (int i = 0; i <= 4; i++)
        {
            float y = Mathf.Lerp(bottom, top, i / 4f);
            AddLine(vh, new Vector2(left, y), new Vector2(right, y), 1f, GridColor);
        }
        for (int i = 0; i <= 6; i++)
        {
            float x = Mathf.Lerp(left, right, i / 6f);
            AddLine(vh, new Vector2(x, bottom), new Vector2(x, top), 1f, GridColor);
        }

        // 边框。
        AddLine(vh, new Vector2(left, bottom), new Vector2(right, bottom), 1.5f, BorderColor);
        AddLine(vh, new Vector2(left, top), new Vector2(right, top), 1.5f, BorderColor);
        AddLine(vh, new Vector2(left, bottom), new Vector2(left, top), 1.5f, BorderColor);
        AddLine(vh, new Vector2(right, bottom), new Vector2(right, top), 1.5f, BorderColor);

        if (sampleCount < 2) return;

        DrawSeries(vh, altitudeSamples, maxAltitude, left, right, bottom, top, AltitudeColor);
        DrawSeries(vh, horizontalSamples, maxHorizontal, left, right, bottom, top, SpeedColor);
    }

    private void DrawSeries(
        VertexHelper vh,
        float[] samples,
        float maxValue,
        float left,
        float right,
        float bottom,
        float top,
        Color32 color)
    {
        if (maxValue <= 0.0001f) maxValue = 1f;

        float width = right - left;
        float height = top - bottom;
        Vector2 previous = Vector2.zero;

        for (int i = 0; i < sampleCount; i++)
        {
            float x = left + width * (sampleCount == 1 ? 0f : (i / (float)(sampleCount - 1)));
            float normalized = Mathf.Clamp01(samples[i] / maxValue);
            float y = bottom + height * normalized;
            Vector2 current = new Vector2(x, y);

            if (i > 0)
            {
                AddLine(vh, previous, current, 2.2f, color);
            }

            previous = current;
        }
    }

    private static void AddLine(VertexHelper vh, Vector2 start, Vector2 end, float thickness, Color32 color)
    {
        Vector2 delta = end - start;
        if (delta.sqrMagnitude < 0.000001f) return;

        Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (thickness * 0.5f);
        int index = vh.currentVertCount;

        vh.AddVert(start - normal, color, Vector2.zero);
        vh.AddVert(start + normal, color, Vector2.zero);
        vh.AddVert(end + normal, color, Vector2.zero);
        vh.AddVert(end - normal, color, Vector2.zero);

        vh.AddTriangle(index, index + 1, index + 2);
        vh.AddTriangle(index, index + 2, index + 3);
    }
}

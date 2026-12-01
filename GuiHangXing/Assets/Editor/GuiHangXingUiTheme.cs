using UnityEngine;

/// <summary>
/// 新版 UI 设计系统（U1）：颜色 / 字阶 / 线宽的单一来源。
/// 所有入口、HUD、结算 builder 从这里取色，避免各页面各写一套。
/// </summary>
public static class GuiHangXingUiTheme
{
    public static readonly Color Bg = Hex(0x04, 0x06, 0x0A);
    public static readonly Color BgPanel = Hex(0x0A, 0x12, 0x1C);
    public static readonly Color Ink = Hex(0xEA, 0xF1, 0xF6);
    public static readonly Color InkDim = Hex(0x9F, 0xB3, 0xC4);
    public static readonly Color InkFaint = Hex(0x5F, 0x7A, 0x8E);
    public static readonly Color Gold = Hex(0xF0, 0xB8, 0x60);
    public static readonly Color Ice = Hex(0x8F, 0xE9, 0xDE);
    public static readonly Color Amber = Hex(0xFF, 0x9E, 0x4A);
    public static readonly Color Red = Hex(0xFF, 0x5C, 0x4C);
    public static readonly Color Green = Hex(0x6E, 0xE7, 0xA8);

    public static readonly Color Panel = new Color(0.016f, 0.035f, 0.055f, 0.93f);
    public static readonly Color PanelDeep = new Color(0.010f, 0.020f, 0.033f, 0.97f);
    public static readonly Color GhostButtonFill = new Color(0.024f, 0.055f, 0.078f, 0.35f);

    public static Color Hair(float alpha)
    {
        return new Color(Ink.r, Ink.g, Ink.b, Mathf.Clamp01(alpha));
    }

    public static Color WithAlpha(Color color, float alpha)
    {
        color.a = Mathf.Clamp01(alpha);
        return color;
    }

    private static Color Hex(int r, int g, int b)
    {
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }
}

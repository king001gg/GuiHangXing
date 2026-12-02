using UnityEngine;

/// <summary>
/// 新版 UI 设计系统（U1）：颜色 / 字阶 / 线宽的单一来源。
/// 所有入口、HUD、结算 builder 从这里取色，避免各页面各写一套。
/// </summary>
public static class GuiHangXingUiTheme
{
    public static readonly Color Bg = Hex(0x0D, 0x12, 0x16);
    public static readonly Color BgPanel = Hex(0x19, 0x1F, 0x23);
    public static readonly Color Ink = Hex(0xF3, 0xEF, 0xE5);
    public static readonly Color InkDim = Hex(0xD1, 0xD0, 0xC8);
    public static readonly Color InkFaint = Hex(0xA7, 0xAE, 0xA9);
    public static readonly Color Gold = Hex(0xD7, 0xB7, 0x7A);
    public static readonly Color Ice = Hex(0xA7, 0xD6, 0xCB);
    public static readonly Color Amber = Hex(0xFF, 0x9E, 0x4A);
    public static readonly Color Red = Hex(0xFF, 0x5C, 0x4C);
    public static readonly Color Green = Hex(0x6E, 0xE7, 0xA8);

    public static readonly Color Panel = new Color(0.075f, 0.090f, 0.100f, 0.97f);
    public static readonly Color PanelDeep = new Color(0.045f, 0.060f, 0.070f, 0.98f);
    public static readonly Color GhostButtonFill = new Color(0.12f, 0.13f, 0.13f, 0.62f);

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

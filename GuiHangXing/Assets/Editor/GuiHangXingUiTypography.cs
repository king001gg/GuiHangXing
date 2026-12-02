using TMPro;
using UnityEditor;
using UnityEngine;

public enum GuiHangXingUiTextRole { Body, Heading, Numeric, Caption, Keycap }

/// <summary>字体由创建处的语义角色决定，不从对象名猜测。</summary>
public static class GuiHangXingUiTypography
{
    private static TMP_FontAsset display;
    private static TMP_FontAsset mono;

    public static void Apply(TMP_Text text, GuiHangXingUiTextRole role)
    {
        if (text == null) return;
        GuiHangXingFontBuilder.EnsureFonts(out TMP_FontAsset regular, out TMP_FontAsset semibold);
        TMP_FontAsset target = role == GuiHangXingUiTextRole.Heading ? semibold : regular;
        if (role == GuiHangXingUiTextRole.Numeric || role == GuiHangXingUiTextRole.Keycap ||
            (role == GuiHangXingUiTextRole.Caption && IsLatin(text.text)))
        {
            if (display == null || mono == null) GuiHangXingExternalFontBuilder.EnsureFonts(out display, out mono);
            target = role == GuiHangXingUiTextRole.Caption ? display : mono;
            if (target != null && target.fallbackFontAssetTable == null)
                target.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
            if (target != null && regular != null && !target.fallbackFontAssetTable.Contains(regular))
            {
                target.fallbackFontAssetTable.Add(regular);
                EditorUtility.SetDirty(target);
            }
        }
        if (target == null) target = regular;
        if (target == null) return;
        text.font = target;
        text.fontSharedMaterial = target.material;
        text.fontStyle &= ~FontStyles.Bold;
        text.fontWeight = FontWeight.Regular;
        if (!string.IsNullOrEmpty(text.text)) target.TryAddCharacters(text.text, out string _);
        SerializedObject data = new SerializedObject(text);
        data.FindProperty("m_fontAsset").objectReferenceValue = target;
        data.FindProperty("m_sharedMaterial").objectReferenceValue = target.material;
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(text);
        EditorUtility.SetDirty(target);
        if (target.atlasTextures != null)
            foreach (Texture2D atlas in target.atlasTextures)
                if (atlas != null) EditorUtility.SetDirty(atlas);
    }

    public static void PrewarmAndSave(Transform root)
    {
        if (root == null) return;
        GuiHangXingFontBuilder.EnsureFonts(out TMP_FontAsset regular, out TMP_FontAsset semibold);
        const string dynamicText = "发射入轨成功失败任务结束最高高度最大速度水平垂直油门燃料用时电池剩余动压峰值返回菜单重新发射重试等待倒计时点火上升级间分离助推器整流罩芯一级已抛载荷级姿态锁定手动顺行逆行地平线自动重力转弯安全警告超限结构解体耗尽撞地推重比不足未达目标按住松开0123456789.-:%/℃Δv°−→← ·，。！？：；（）";
        regular.TryAddCharacters(dynamicText, out string _);
        semibold.TryAddCharacters(dynamicText, out string _);
        var fonts = new System.Collections.Generic.HashSet<TMP_FontAsset> { regular, semibold };
        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.font == null) Apply(text, GuiHangXingUiTextRole.Body);
            if (text.font == null) continue;
            if (!string.IsNullOrEmpty(text.text)) text.font.TryAddCharacters(text.text, out string _);
            fonts.Add(text.font);
        }
        foreach (TMP_FontAsset font in fonts)
        {
            if (font == null) continue;
            foreach (Texture2D atlas in font.atlasTextures)
            {
                if (atlas == null) continue;
                if (!AssetDatabase.Contains(atlas)) AssetDatabase.AddObjectToAsset(atlas, font);
                EditorUtility.SetDirty(atlas);
            }
            EditorUtility.SetDirty(font.material);
            EditorUtility.SetDirty(font);
        }
        AssetDatabase.SaveAssets();
    }

    private static bool IsLatin(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        for (int i = 0; i < value.Length; i++) if (value[i] > 127) return false;
        return true;
    }
}

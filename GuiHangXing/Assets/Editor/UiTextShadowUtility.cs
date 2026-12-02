using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>只为直接叠在场景上的小字加轻微投影，面板/按钮内保持干净字形。</summary>
public static class UiTextShadowUtility
{
    public static void ApplySmallTextShadows(Transform root, float maxSize = 18f)
    {
        if (root == null) return;
        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null || text.fontSize > maxSize || text.transform.parent != root) continue;
            if (text.GetComponent<Shadow>() != null) continue;
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.28f);
            shadow.effectDistance = new Vector2(0f, -1f);
            shadow.useGraphicAlpha = true;
        }
    }
}

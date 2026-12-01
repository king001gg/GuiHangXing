using UnityEngine;

/// <summary>
/// 根据组装方案显示/隐藏侧助推器。助推器本身已经在一级下生成，
/// 运行时只切换 GameObject，避免在任务开始时实例化新模型。
/// </summary>
[DisallowMultipleComponent]
public sealed class RocketBoosterVisuals : MonoBehaviour
{
    [SerializeField] private GameObject[] boosters;

    public void SetBoosterCount(int count)
    {
        if (boosters == null) return;

        if (count < 0) count = 0;
        for (int i = 0; i < boosters.Length; i++)
        {
            if (boosters[i] != null) boosters[i].SetActive(i < count);
        }
    }
}

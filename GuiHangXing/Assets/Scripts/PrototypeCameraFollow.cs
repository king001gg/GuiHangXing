using UnityEngine;

/// <summary>
/// 原型阶段的简易相机跟随，避免相机脚本和 Cinemachine 空接口混在一起。
/// 只跟随目标的纵向位移，使用指数平滑，不产生托管分配。
/// 正式版本可替换为 Cinemachine Virtual Camera。
/// </summary>
[DisallowMultipleComponent]
public sealed class PrototypeCameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;

    [Tooltip("相对目标的固定偏移。z 为负表示相机在火箭后方。")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 0f, -12f);

    [Tooltip("跟随平滑速度，越大越紧。")]
    [SerializeField, Min(0.01f)] private float followSmoothing = 5f;

    [SerializeField] private bool snapOnStart = true;

    private bool initialized;

    private void Start()
    {
        if (snapOnStart && target != null)
        {
            transform.position = target.position + offset;
            initialized = true;
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desiredPosition = target.position + offset;

        if (!initialized)
        {
            transform.position = desiredPosition;
            initialized = true;
            return;
        }

        // 指数平滑与帧率无关，30 / 60 Hz 下的跟随手感一致。
        float t = 1f - Mathf.Exp(-followSmoothing * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, t);
    }
}

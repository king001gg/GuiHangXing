using UnityEngine;

/// <summary>
/// 云层缓慢漂移：让云板绕 Y 轴极慢旋转，并轻微上下浮动，打破静态天空。
/// </summary>
[DisallowMultipleComponent]
public sealed class CloudDrift : MonoBehaviour
{
    [SerializeField] private float rotationSpeed = 0.45f;
    [SerializeField] private float bobAmplitude = 0.06f;
    [SerializeField] private float bobSpeed = 0.08f;

    private Vector3 basePosition;

    private void Awake()
    {
        basePosition = transform.localPosition;
    }

    private void Update()
    {
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f, Space.World);
        transform.localPosition = basePosition + new Vector3(0f, Mathf.Sin(Time.time * bobSpeed) * bobAmplitude, 0f);
    }
}

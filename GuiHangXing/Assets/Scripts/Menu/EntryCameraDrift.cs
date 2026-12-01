using UnityEngine;

/// <summary>
/// 入口页相机缓慢漂移：让标题界面背后的发射场有轻微视差，
/// 不依赖 Cinemachine，运行时只有少量三角函数计算，不产生托管分配。
/// </summary>
[DisallowMultipleComponent]
public sealed class EntryCameraDrift : MonoBehaviour
{
    [Header("位置漂移")]
    [SerializeField] private float swayAmplitude = 1.8f;
    [SerializeField] private float swaySpeed = 0.12f;
    [SerializeField] private float bobAmplitude = 0.5f;
    [SerializeField] private float bobSpeed = 0.09f;

    [Header("视角漂移")]
    [SerializeField] private float yawAmplitudeDegrees = 2.2f;
    [SerializeField] private float yawSpeed = 0.08f;

    private Vector3 basePosition;
    private Quaternion baseRotation;
    private float elapsed;

    private void Awake()
    {
        basePosition = transform.position;
        baseRotation = transform.rotation;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;

        float sway = Mathf.Sin(elapsed * swaySpeed) * swayAmplitude;
        float bob = Mathf.Sin(elapsed * bobSpeed) * bobAmplitude;
        float yaw = Mathf.Sin(elapsed * yawSpeed) * yawAmplitudeDegrees;

        transform.position = basePosition + new Vector3(sway, bob, 0f);
        transform.rotation = baseRotation * Quaternion.Euler(0f, yaw, 0f);
    }
}

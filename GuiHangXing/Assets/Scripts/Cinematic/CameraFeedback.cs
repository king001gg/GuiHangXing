using UnityEngine;

/// <summary>
/// 相机反馈：点火/分离/爆炸时的镜头抖动，以及速度/FOV 冲击。
///
/// 相机被放在 “Camera Rig” 下（跟随/漂移脚本挂在 rig 上），
/// 本组件只修改相机自身的 localPosition/localRotation，
/// 因此不会和跟随、漂移逻辑互相覆盖。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(300)]
public sealed class CameraFeedback : MonoBehaviour
{
    public static CameraFeedback Instance { get; private set; }

    [Header("抖动")]
    [SerializeField] private float shakeFrequency = 14f;
    [SerializeField] private float maxShakeOffset = 0.45f;
    [SerializeField] private float maxShakeRoll = 0.8f;

    [Header("FOV 冲击")]
    [SerializeField] private float fovReturnSpeed = 4f;

    private Camera targetCamera;
    private Vector3 baseLocalPosition;
    private Quaternion baseLocalRotation;
    private float baseFieldOfView;

    private float shakeAmplitude;
    private float shakeUntil;
    private float shakeSeed;
    private float fovKick;
    private float fovKickDecay;

    private void Awake()
    {
        Instance = this;
        targetCamera = GetComponent<Camera>();
        baseLocalPosition = transform.localPosition;
        baseLocalRotation = transform.localRotation;
        if (targetCamera != null) baseFieldOfView = targetCamera.fieldOfView;
        shakeSeed = Random.value * 100f;
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>触发一次镜头抖动。amplitude 建议 0.1~1，duration 秒。</summary>
    public void Shake(float amplitude, float duration)
    {
        shakeAmplitude = Mathf.Max(shakeAmplitude, Mathf.Clamp01(amplitude));
        shakeUntil = Mathf.Max(shakeUntil, Time.time + Mathf.Max(0.05f, duration));
    }

    /// <summary>FOV 冲击（正值 = 视野变宽，带来“加速/爆炸”感）。</summary>
    public void PunchFov(float degrees, float duration)
    {
        fovKick = Mathf.Max(fovKick, degrees);
        fovKickDecay = 1f / Mathf.Max(0.05f, duration);
    }

    /// <summary>设置相机基准 FOV（用于随速度缓慢拉远）。</summary>
    public void SetBaseFieldOfView(float fov)
    {
        baseFieldOfView = fov;
    }

    public float BaseFieldOfView
    {
        get { return baseFieldOfView; }
    }

    private void LateUpdate()
    {
        float now = Time.time;
        float offsetScale = 1f;

        if (now < shakeUntil)
        {
            float remaining = shakeUntil - now;
            offsetScale = Mathf.Clamp01(remaining * 3f) * shakeAmplitude;
        }
        else
        {
            shakeAmplitude = Mathf.Lerp(shakeAmplitude, 0f, Time.deltaTime * 8f);
            if (shakeAmplitude < 0.001f) shakeAmplitude = 0f;
            offsetScale = 0f;
        }

        Vector3 localOffset = Vector3.zero;
        float roll = 0f;

        if (offsetScale > 0.0001f)
        {
            float t = now * shakeFrequency;
            float nx = (Mathf.PerlinNoise(shakeSeed + t, shakeSeed) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(shakeSeed, shakeSeed + t) - 0.5f) * 2f;
            float nRoll = (Mathf.PerlinNoise(shakeSeed + t * 0.7f, shakeSeed + 13.7f) - 0.5f) * 2f;

            localOffset = new Vector3(nx, ny, 0f) * (maxShakeOffset * offsetScale);
            roll = nRoll * maxShakeRoll * offsetScale;
        }

        transform.localPosition = baseLocalPosition + localOffset;
        transform.localRotation = baseLocalRotation * Quaternion.Euler(0f, 0f, roll);

        if (targetCamera == null) return;

        fovKick = Mathf.MoveTowards(fovKick, 0f, Mathf.Max(0.01f, fovKickDecay * fovKick) * Time.deltaTime + Time.deltaTime * 2f);
        targetCamera.fieldOfView = Mathf.Lerp(
            targetCamera.fieldOfView,
            baseFieldOfView + fovKick,
            Time.deltaTime * fovReturnSpeed);
    }
}

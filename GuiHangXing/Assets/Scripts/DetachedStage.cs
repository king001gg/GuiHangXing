using UnityEngine;

/// <summary>
/// 分离后的一级箭体：脱离火箭、按简化弹道下坠并翻滚，随后隐藏。
/// 全程只修改 Transform，不使用 Rigidbody/物理引擎，也不 Instantiate/Destroy。
/// </summary>
[DisallowMultipleComponent]
public sealed class DetachedStage : MonoBehaviour
{
    [SerializeField] private float gravity = 9.8f;
    [SerializeField] private float initialDownwardSpeed = 3f;
    [SerializeField] private float tumbleSpeed = 30f;
    [SerializeField] private float hideAfterSeconds = 6f;

    private bool detached;
    private float elapsed;
    private Vector3 velocity;

    public void Detach()
    {
        if (detached) return;

        detached = true;
        transform.SetParent(null, true);

        velocity = new Vector3(
            Random.Range(-1.6f, 1.6f),
            -initialDownwardSpeed,
            Random.Range(-0.8f, 0.8f));
    }

    private void Update()
    {
        if (!detached) return;

        float dt = Time.deltaTime;
        velocity.y -= gravity * dt;
        transform.position += velocity * dt;
        transform.Rotate(0f, 0f, tumbleSpeed * dt, Space.World);

        elapsed += dt;
        if (elapsed >= hideAfterSeconds)
        {
            gameObject.SetActive(false);
        }
    }
}

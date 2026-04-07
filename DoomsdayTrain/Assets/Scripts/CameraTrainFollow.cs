using UnityEngine;
using DG.Tweening;

public class CameraTrainFollow : MonoBehaviour
{
    [Header("镜头微晃")]
    public float shakeAmount = 0.04f;
    public float rotShakeAmount = 0.1f;
    public float noiseSpeed = 2f;

    public Vector3 BasePosition { get; set; }
    public Vector3 BaseRotation { get; set; }
    public float ShakeDampen { get; set; } = 1f;

    private float noiseOffsetX, noiseOffsetY, noiseOffsetRZ;

    void Start()
    {
        BasePosition = transform.localPosition;
        BaseRotation = transform.localEulerAngles;

        noiseOffsetX = Random.Range(0f, 100f);
        noiseOffsetY = Random.Range(0f, 100f);
        noiseOffsetRZ = Random.Range(0f, 100f);
    }

    void LateUpdate()
    {
        float d = ShakeDampen;
        if (d <= 0f)
        {
            transform.localPosition = BasePosition;
            transform.localEulerAngles = BaseRotation;
            return;
        }

        float t = Time.time * noiseSpeed;
        float nx = (Mathf.PerlinNoise(t, noiseOffsetX) - 0.5f) * 2f;
        float ny = (Mathf.PerlinNoise(t * 1.1f, noiseOffsetY) - 0.5f) * 2f;
        float nrz = (Mathf.PerlinNoise(t * 0.8f, noiseOffsetRZ) - 0.5f) * 2f;

        transform.localPosition = BasePosition + new Vector3(
            nx * shakeAmount * 0.5f * d,
            ny * shakeAmount * d,
            0f);

        transform.localEulerAngles = BaseRotation + new Vector3(
            nx * rotShakeAmount * d,
            0f,
            nrz * rotShakeAmount * 0.5f * d);
    }

    public void MoveTo(Vector3 newBasePos, float duration)
    {
        DOTween.Kill(this);
        DOTween.To(() => BasePosition, x => BasePosition = x, newBasePos, duration)
            .SetEase(Ease.InOutQuad)
            .SetTarget(this);
    }

    void OnDestroy()
    {
        DOTween.Kill(this);
    }
}

using UnityEngine;

public static class PerlinShake
{
    public static Vector3 Sample3(float time, Vector3 offsets, float speed = 1f)
    {
        float t = time * speed;
        float nx = (Mathf.PerlinNoise(t, offsets.x) - 0.5f) * 2f;
        float ny = (Mathf.PerlinNoise(t * 1.1f, offsets.y) - 0.5f) * 2f;
        float nz = (Mathf.PerlinNoise(t * 0.9f, offsets.z) - 0.5f) * 2f;
        return new Vector3(nx, ny, nz);
    }

    public static Vector3 RandomOffsets()
    {
        return new Vector3(
            Random.Range(0f, 1000f),
            Random.Range(0f, 1000f),
            Random.Range(0f, 1000f));
    }
}

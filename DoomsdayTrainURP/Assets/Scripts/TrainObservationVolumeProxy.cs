using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class TrainObservationVolumeProxy : MonoBehaviour
{
    [SerializeField] private float observationMultiplier = 1f;

    public float ObservationMultiplier => observationMultiplier;

    public void SetObservationMultiplier(float multiplier)
    {
        observationMultiplier = Mathf.Clamp01(multiplier);
    }
}

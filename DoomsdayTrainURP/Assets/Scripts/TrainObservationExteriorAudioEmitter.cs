using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class TrainObservationExteriorAudioEmitter : MonoBehaviour
{
    [SerializeField] private float baseVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float observedVolumeMultiplier = 0f;
    [SerializeField] private float observedLowPassCutoff = 900f;

    public float BaseVolume => baseVolume;
    public float ObservedVolumeMultiplier => observedVolumeMultiplier;
    public float ObservedLowPassCutoff => observedLowPassCutoff;

    private void OnValidate()
    {
        baseVolume = Mathf.Max(0f, baseVolume);
        observedVolumeMultiplier = Mathf.Clamp01(observedVolumeMultiplier);
        observedLowPassCutoff = Mathf.Max(10f, observedLowPassCutoff);
    }

    public void Configure(float sourceBaseVolume, float volumeMultiplier, float lowPassCutoff)
    {
        baseVolume = Mathf.Max(0f, sourceBaseVolume);
        observedVolumeMultiplier = Mathf.Clamp01(volumeMultiplier);
        observedLowPassCutoff = Mathf.Max(10f, lowPassCutoff);
    }
}

using UnityEngine;

[DisallowMultipleComponent]
public sealed class TrainObservationCompanionAudioSource : MonoBehaviour
{
    [SerializeField] private AudioSource primarySource;

    public AudioSource PrimarySource => primarySource;

    public void Bind(AudioSource source)
    {
        primarySource = source;
    }
}

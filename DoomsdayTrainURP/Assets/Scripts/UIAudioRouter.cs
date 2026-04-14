using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

public enum UISfxCue
{
    PanelToggle,
    DefaultAction
}

[RequireComponent(typeof(AudioSource))]
public class UIAudioRouter : MonoBehaviour
{
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip panelClip;
    [SerializeField] private AudioClip buttonClip;

    private readonly HashSet<int> registeredButtonIds = new HashSet<int>();

    void Awake()
    {
        CacheReferences();
        ConfigureAudioSource();
    }

    void Reset()
    {
        CacheReferences();
        ConfigureAudioSource();
        AssignDefaultClips();
    }

    void OnValidate()
    {
        CacheReferences();
        ConfigureAudioSource();
        AssignDefaultClips();
    }

    public void RegisterButton(Button button, UISfxCue cue)
    {
        if (button == null)
            return;

        int buttonId = button.GetInstanceID();
        if (!registeredButtonIds.Add(buttonId))
            return;

        button.onClick.AddListener(() => Play(cue));
    }

    public void Play(UISfxCue cue)
    {
        if (uiAudioSource == null)
            return;

        AudioClip clip = cue == UISfxCue.PanelToggle ? panelClip : buttonClip;
        if (clip == null)
            return;

        uiAudioSource.PlayOneShot(clip);
    }

    public void PlayPanel()
    {
        Play(UISfxCue.PanelToggle);
    }

    public void PlayDefault()
    {
        Play(UISfxCue.DefaultAction);
    }

    void CacheReferences()
    {
        if (uiAudioSource == null)
            uiAudioSource = GetComponent<AudioSource>();
    }

    void ConfigureAudioSource()
    {
        if (uiAudioSource == null)
            return;

        uiAudioSource.playOnAwake = false;
        uiAudioSource.loop = false;
        uiAudioSource.spatialBlend = 0f;
    }

    void AssignDefaultClips()
    {
#if UNITY_EDITOR
        if (panelClip == null)
            panelClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UIPop1_N.mp3");

        if (buttonClip == null)
            buttonClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UIPop2_N.mp3");
#endif
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

public enum UISfxCue
{
    // Kept for existing panel callers, but routed to the normal click sound.
    PanelToggle,
    DefaultAction,
    CollectionBubble,
    ResourcePop
}

[RequireComponent(typeof(AudioSource))]
public class UIAudioRouter : MonoBehaviour
{
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip panelClip;
    [SerializeField] private AudioClip buttonClip;
    [SerializeField] private AudioClip bubbleClickClip;
    [SerializeField] private AudioClip resourcePopClip;

    private readonly HashSet<int> registeredButtonIds = new HashSet<int>();

    public static UIAudioRouter Active { get; private set; }

    void Awake()
    {
        Active = this;
        CacheReferences();
        ConfigureAudioSource();
    }

    void OnDestroy()
    {
        if (Active == this)
            Active = null;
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

    public void RegisterAllButtons(Transform root, UISfxCue cue = UISfxCue.DefaultAction)
    {
        if (root == null)
            return;

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
            RegisterButton(buttons[i], cue);
    }

    public void Play(UISfxCue cue)
    {
        if (uiAudioSource == null)
            return;

        AudioClip clip = ResolveClip(cue);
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

    public void PlayCollectionBubble()
    {
        Play(UISfxCue.CollectionBubble);
    }

    public void PlayResourcePop()
    {
        Play(UISfxCue.ResourcePop);
    }

    AudioClip ResolveClip(UISfxCue cue)
    {
        switch (cue)
        {
            case UISfxCue.PanelToggle:
            case UISfxCue.DefaultAction:
                return buttonClip != null ? buttonClip : panelClip;
            case UISfxCue.CollectionBubble:
                return bubbleClickClip != null ? bubbleClickClip : buttonClip;
            case UISfxCue.ResourcePop:
                return resourcePopClip != null ? resourcePopClip : buttonClip;
            default:
                return buttonClip != null ? buttonClip : panelClip;
        }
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
            panelClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UIPopClick.mp3");

        if (buttonClip == null)
            buttonClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UIPopClick.mp3");

        if (bubbleClickClip == null)
            bubbleClickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UIClickBubble.mp3");

        if (resourcePopClip == null)
            resourcePopClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/UIPop1_N.mp3");
#endif
    }
}

using UnityEngine;
using DG.Tweening;
using System.Collections.Generic;

public class CharacterSelection : MonoBehaviour
{
    [SerializeField] private Material outlineMaterial;
    [SerializeField] private CharacterProfileData profileData;
    [SerializeField] private Vector3 cameraFocusOffset = new Vector3(0f, 1.45f, 0f);

    private static CharacterSelection currentSelected;

    private Renderer[] childRenderers;
    private Material[][] originalMaterials;
    private Tween scaleTween;
    private Vector3 baseScale;

    public static CharacterSelection CurrentSelected => currentSelected;
    public Transform FocusTarget => transform;
    public CharacterProfileData ProfileData => profileData;
    public Vector3 CameraFocusOffset => cameraFocusOffset;
    public bool IsSelected => currentSelected == this;

    void Awake()
    {
        baseScale = transform.localScale;

        Transform meshChild = transform.Find("Mesh");
        Renderer[] sourceRenderers = meshChild != null
            ? meshChild.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);

        List<Renderer> validRenderers = new List<Renderer>(sourceRenderers.Length);
        foreach (Renderer renderer in sourceRenderers)
        {
            if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                validRenderers.Add(renderer);
        }

        childRenderers = validRenderers.ToArray();

        originalMaterials = new Material[childRenderers.Length][];
        for (int i = 0; i < childRenderers.Length; i++)
            originalMaterials[i] = (Material[])childRenderers[i].sharedMaterials.Clone();
    }

    public static bool Select(CharacterSelection target)
    {
        if (target == null)
            return false;

        if (currentSelected == target)
            return false;

        if (currentSelected != null)
            currentSelected.SetSelected(false);

        currentSelected = target;
        target.SetSelected(true);
        return true;
    }

    public static void DeselectCurrent()
    {
        if (currentSelected != null)
        {
            currentSelected.SetSelected(false);
            currentSelected = null;
        }
    }

    void SetSelected(bool selected)
    {
        if (selected)
        {
            AddOutline();
            PlayBounce();
        }
        else
        {
            scaleTween?.Kill();
            transform.localScale = baseScale;
            RemoveOutline();
        }
    }

    void AddOutline()
    {
        if (outlineMaterial == null)
            return;

        for (int i = 0; i < childRenderers.Length; i++)
        {
            Material[] current = originalMaterials[i];
            Material[] expanded = new Material[current.Length + 1];
            current.CopyTo(expanded, 0);
            expanded[current.Length] = outlineMaterial;
            childRenderers[i].sharedMaterials = expanded;
        }
    }

    void RemoveOutline()
    {
        for (int i = 0; i < childRenderers.Length; i++)
            childRenderers[i].sharedMaterials = (Material[])originalMaterials[i].Clone();
    }

    void PlayBounce()
    {
        scaleTween?.Kill();
        transform.localScale = baseScale;
        scaleTween = transform.DOPunchScale(baseScale * 0.15f, 0.35f, 6)
            .SetEase(Ease.OutBack);
    }

    void OnDestroy()
    {
        scaleTween?.Kill();
        transform.localScale = baseScale;
        if (currentSelected == this)
            currentSelected = null;
    }

    public static void ResetStaticState()
    {
        currentSelected = null;
    }
}

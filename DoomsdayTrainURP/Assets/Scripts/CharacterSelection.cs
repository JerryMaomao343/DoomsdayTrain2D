using UnityEngine;
using DG.Tweening;

public class CharacterSelection : MonoBehaviour
{
    [SerializeField] private Material outlineMaterial;

    private static CharacterSelection currentSelected;

    private Renderer[] childRenderers;
    private Material[][] originalMaterials;
    private Tween scaleTween;
    private Vector3 baseScale;

    void Awake()
    {
        baseScale = transform.localScale;

        Transform meshChild = transform.Find("Mesh");
        if (meshChild != null)
            childRenderers = meshChild.GetComponentsInChildren<MeshRenderer>();
        else
            childRenderers = GetComponentsInChildren<MeshRenderer>();

        originalMaterials = new Material[childRenderers.Length][];
        for (int i = 0; i < childRenderers.Length; i++)
            originalMaterials[i] = childRenderers[i].sharedMaterials;
    }

    public static void Select(CharacterSelection target)
    {
        if (target == null)
            return;

        if (currentSelected == target)
            return;

        if (currentSelected != null)
            currentSelected.SetSelected(false);

        currentSelected = target;
        target.SetSelected(true);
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
            Material[] current = childRenderers[i].sharedMaterials;
            Material[] expanded = new Material[current.Length + 1];
            current.CopyTo(expanded, 0);
            expanded[current.Length] = outlineMaterial;
            childRenderers[i].materials = expanded;
        }
    }

    void RemoveOutline()
    {
        for (int i = 0; i < childRenderers.Length; i++)
            childRenderers[i].materials = originalMaterials[i];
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
}

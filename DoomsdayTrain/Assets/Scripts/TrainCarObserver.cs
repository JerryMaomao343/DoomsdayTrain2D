using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class TrainCarObserver : MonoBehaviour
{
    private static readonly string[] faceNames = { "top", "left", "front" };
    private const float TRANSPARENT_ALPHA = 0f;
    private const float FADE_DURATION = 0.25f;

    private List<Renderer> faceRenderers = new List<Renderer>();
    private List<Material> instanceMats = new List<Material>();
    private List<bool> wasActiveOriginal = new List<bool>();
    private bool isTransparent;
    public bool IsTransparent => isTransparent;

    void Awake()
    {
        foreach (string faceName in faceNames)
        {
            Transform child = transform.Find(faceName);
            if (child == null) continue;

            wasActiveOriginal.Add(child.gameObject.activeSelf);
            child.gameObject.SetActive(true);

            Renderer rend = child.GetComponent<Renderer>();
            if (rend == null) continue;

            // 创建材质实例
            Material inst = new Material(rend.sharedMaterial);
            rend.material = inst;
            faceRenderers.Add(rend);
            instanceMats.Add(inst);
        }
    }

    public void ToggleTransparency()
    {
        if (isTransparent)
            SetOpaque();
        else
            SetTransparent();
    }

    public void SetTransparent()
    {
        if (isTransparent) return;
        isTransparent = true;
        for (int i = 0; i < instanceMats.Count; i++)
        {
            Material mat = instanceMats[i];
            SetFadeMode(mat);
            Color c = mat.color;
            DOTween.Kill(mat);
            DOTween.To(() => mat.color.a, a => { c = mat.color; c.a = a; mat.color = c; },
                TRANSPARENT_ALPHA, FADE_DURATION)
                .SetEase(Ease.InOutSine)
                .SetTarget(mat);
        }
    }

    public void SetOpaque()
    {
        if (!isTransparent) return;
        isTransparent = false;
        for (int i = 0; i < instanceMats.Count; i++)
        {
            Material mat = instanceMats[i];
            Color c = mat.color;
            DOTween.Kill(mat);
            DOTween.To(() => mat.color.a, a => { c = mat.color; c.a = a; mat.color = c; },
                1f, FADE_DURATION)
                .SetEase(Ease.InOutSine)
                .SetTarget(mat)
                .OnComplete(() => SetOpaqueMode(mat));
        }
    }

    void SetFadeMode(Material mat)
    {
        mat.SetFloat("_Mode", 2);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
    }

    void SetOpaqueMode(Material mat)
    {
        mat.SetFloat("_Mode", 0);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        mat.SetInt("_ZWrite", 1);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = -1;
    }

    void OnDestroy()
    {
        for (int i = 0; i < instanceMats.Count; i++)
        {
            DOTween.Kill(instanceMats[i]);
            Destroy(instanceMats[i]);
        }
    }
}

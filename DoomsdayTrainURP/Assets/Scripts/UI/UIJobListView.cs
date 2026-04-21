using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UIJobListView : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform content;
    [SerializeField] private GameObject itemPrefab;

    private readonly List<UIJobItemView> activeItems = new List<UIJobItemView>();

    public IReadOnlyList<UIJobItemView> ActiveItems => activeItems;

    void Reset() { AutoBind(); }
    void OnValidate() { AutoBind(); }
    void Awake() { AutoBind(); }

    void AutoBind()
    {
        if (scrollRect == null) scrollRect = GetComponentInChildren<ScrollRect>(true);
        if (content == null && scrollRect != null) content = scrollRect.content;
    }

    public void PopulateJobs(IReadOnlyList<JobDefinition> jobs, Action<JobDefinition, UIJobItemView> onExecute, Func<JobDefinition, bool> isAvailable = null)
    {
        Clear();

        if (jobs == null || jobs.Count == 0 || itemPrefab == null || content == null)
            return;

        for (int i = 0; i < jobs.Count; i++)
        {
            JobDefinition def = jobs[i];
            UIJobItemView view = InstantiateItem();
            if (view == null) continue;

            JobDefinition captured = def;
            UIJobItemView capturedView = view;
            view.BindJob(def, () => onExecute?.Invoke(captured, capturedView));

            if (isAvailable != null && !isAvailable(def))
                view.SetOccupied();
        }

        ResetScroll();
    }

    public void PopulateRuntimeJobs(IReadOnlyList<CharacterJobOption> jobs, Action<CharacterJobOption, UIJobItemView> onExecute, Func<CharacterJobOption, bool> isAvailable = null)
    {
        Clear();

        if (jobs == null || jobs.Count == 0 || itemPrefab == null || content == null)
            return;

        for (int i = 0; i < jobs.Count; i++)
        {
            CharacterJobOption option = jobs[i];
            UIJobItemView view = InstantiateItem();
            if (view == null)
                continue;

            CharacterJobOption captured = option;
            UIJobItemView capturedView = view;
            view.BindRuntimeJob(option, () => onExecute?.Invoke(captured, capturedView));

            if (isAvailable != null && !isAvailable(option))
                view.SetOccupied();
        }

        ResetScroll();
    }

    public void PopulateSkills(IReadOnlyList<SkillDefinition> skills)
    {
        Clear();

        if (skills == null || skills.Count == 0 || itemPrefab == null || content == null)
            return;

        for (int i = 0; i < skills.Count; i++)
        {
            UIJobItemView view = InstantiateItem();
            if (view == null) continue;
            view.BindSkill(skills[i]);
        }

        ResetScroll();
    }

    public void Clear()
    {
        for (int i = activeItems.Count - 1; i >= 0; i--)
        {
            if (activeItems[i] != null)
                Destroy(activeItems[i].gameObject);
        }
        activeItems.Clear();

        if (content == null)
            return;

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            Transform child = content.GetChild(i);
            if (child != null)
                Destroy(child.gameObject);
        }
    }

    UIJobItemView InstantiateItem()
    {
        GameObject go = Instantiate(itemPrefab, content, false);
        RectTransform rect = go.transform as RectTransform;
        if (rect != null)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.localScale = Vector3.one;
            rect.sizeDelta = new Vector2(0f, Mathf.Abs(rect.sizeDelta.y) > 1f ? Mathf.Abs(rect.sizeDelta.y) : 140f);
            rect.anchoredPosition3D = Vector3.zero;
        }

        go.transform.SetAsLastSibling();

        UIJobItemView view = go.GetComponent<UIJobItemView>();
        if (view == null) view = go.AddComponent<UIJobItemView>();
        activeItems.Add(view);
        return view;
    }

    void ResetScroll()
    {
        if (content != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }
}

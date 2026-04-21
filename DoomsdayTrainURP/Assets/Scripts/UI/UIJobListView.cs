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

    public void PopulateJobs(IReadOnlyList<JobDefinition> jobs, Action<JobDefinition, UIJobItemView> onExecute)
    {
        if (jobs == null || jobs.Count == 0 || itemPrefab == null || content == null)
            return;

        Clear();

        for (int i = 0; i < jobs.Count; i++)
        {
            JobDefinition def = jobs[i];
            UIJobItemView view = InstantiateItem();
            if (view == null) continue;

            JobDefinition captured = def;
            UIJobItemView capturedView = view;
            view.BindJob(def, () => onExecute?.Invoke(captured, capturedView));
        }

        ResetScroll();
    }

    public void PopulateSkills(IReadOnlyList<SkillDefinition> skills)
    {
        if (skills == null || skills.Count == 0 || itemPrefab == null || content == null)
            return;

        Clear();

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
    }

    UIJobItemView InstantiateItem()
    {
        GameObject go = Instantiate(itemPrefab, content, false);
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

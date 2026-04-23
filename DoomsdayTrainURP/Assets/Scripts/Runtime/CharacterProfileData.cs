using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "CharacterProfileData", menuName = "Doomsday Train/Characters/Profile Data")]
public class CharacterProfileData : ScriptableObject
{
    [Serializable]
    public class CharacterNeedData
    {
        public string label;
        public bool completed;
    }

    [Header("Identity")]
    [SerializeField] private string displayName = "未命名";
    [SerializeField] private string career = "未配置";

    [Header("Progression")]
    [SerializeField] private int level = 1;
    [SerializeField] private int currentExp;
    [SerializeField] private int expToNextLevel = 100;

    [Header("Attributes")]
    [SerializeField] private int attack;
    [SerializeField] private int engineering;
    [SerializeField] private int wisdom;

    [Header("Status")]
    [SerializeField] private int currentEnergy = 100;
    [SerializeField] private int maxEnergy = 100;
    [SerializeField] private int currentHunger = 100;
    [SerializeField] private int maxHunger = 100;
    [SerializeField] private string moodName = "平静";
    [SerializeField] private Sprite moodIcon;

    [Header("Needs")]
    [SerializeField] private List<CharacterNeedData> needs = new();

    [Header("Behavior")]
    [SerializeField] private CharacterBehaviorQueueDefinition defaultBehaviorQueue;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "未命名" : displayName;
    public string Career => string.IsNullOrWhiteSpace(career) ? "未配置" : career;
    public int Level => Mathf.Max(0, level);
    public int CurrentExp => Mathf.Max(0, currentExp);
    public int ExpToNextLevel => Mathf.Max(0, expToNextLevel);
    public int Attack => attack;
    public int Engineering => engineering;
    public int Wisdom => wisdom;
    public int CurrentEnergy => Mathf.Max(0, currentEnergy);
    public int MaxEnergy => Mathf.Max(0, maxEnergy);
    public int CurrentHunger => Mathf.Max(0, currentHunger);
    public int MaxHunger => Mathf.Max(0, maxHunger);
    public string MoodName => string.IsNullOrWhiteSpace(moodName) ? "平静" : moodName;
    public Sprite MoodIcon => moodIcon;
    public IReadOnlyList<CharacterNeedData> Needs => needs;
    public CharacterBehaviorQueueDefinition DefaultBehaviorQueue => defaultBehaviorQueue;

    public float ExperienceRatio => CalculateRatio(CurrentExp, ExpToNextLevel);
    public float EnergyRatio => CalculateRatio(CurrentEnergy, MaxEnergy);
    public float HungerRatio => CalculateRatio(CurrentHunger, MaxHunger);

    static float CalculateRatio(int current, int max)
    {
        if (max <= 0)
            return 0f;

        return Mathf.Clamp01(current / (float)max);
    }
}

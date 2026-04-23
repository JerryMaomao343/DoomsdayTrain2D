using UnityEngine;

public enum CharacterBehaviorActionType
{
    Idle,
    Patrol,
    Situps,
    Conversation
}

[CreateAssetMenu(menuName = "DoomsdayTrain/Character Behavior Action", fileName = "CharacterBehaviorAction")]
public class CharacterBehaviorActionDefinition : ScriptableObject
{
    [SerializeField] private CharacterBehaviorActionType actionType = CharacterBehaviorActionType.Idle;
    [SerializeField] private float duration = 3f;

    public CharacterBehaviorActionType ActionType => actionType;
    public float Duration => Mathf.Max(0.1f, duration);
}

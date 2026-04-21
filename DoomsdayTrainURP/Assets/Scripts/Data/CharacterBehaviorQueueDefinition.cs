using UnityEngine;

[CreateAssetMenu(menuName = "DoomsdayTrain/Character Behavior Queue", fileName = "CharacterBehaviorQueue")]
public class CharacterBehaviorQueueDefinition : ScriptableObject
{
    [SerializeField] private CharacterBehaviorActionDefinition[] actions;
    [SerializeField] private bool loop = true;

    public CharacterBehaviorActionDefinition[] Actions => actions;
    public bool Loop => loop;
}

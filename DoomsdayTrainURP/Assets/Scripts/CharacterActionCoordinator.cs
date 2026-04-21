using UnityEngine;

public enum CharacterActionKind
{
    Idle,
    AutoCycle,
    Conversation,
    Work
}

public static class CharacterActionCoordinator
{
    public static void InterruptForAction(Transform actor, CharacterActionKind nextAction)
    {
        CharacterActionController actionController = actor != null ? actor.GetComponent<CharacterActionController>() : null;
        if (actionController != null)
            actionController.CancelCurrentAction(CharacterActionCancelReason.ReplaceAction);

        CharacterConversationDirector conversation = Object.FindObjectOfType<CharacterConversationDirector>(true);
        if (conversation != null && conversation.IsConversationActive)
            conversation.EndConversationForInterruption();

        DialogueBubbleSystem bubbles = DialogueBubbleSystem.TryGetExisting();
        if (bubbles != null)
            bubbles.HideCurrent();
    }
}

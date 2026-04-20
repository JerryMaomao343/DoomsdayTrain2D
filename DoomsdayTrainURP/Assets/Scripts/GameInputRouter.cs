using UnityEngine;

[DisallowMultipleComponent]
public sealed class GameInputRouter : MonoBehaviour
{
    [Header("Kira Debug States")]
    [SerializeField] private KeyCode kiraWalkKey = KeyCode.F1;
    [SerializeField] private KeyCode kiraSitupsKey = KeyCode.F2;
    [SerializeField] private KeyCode kiraIdleKey = KeyCode.F3;
    [SerializeField] private KeyCode kiraSitKey = KeyCode.F4;

    [Header("Debug Toggles")]
    [SerializeField] private KeyCode conversationToggleKey = KeyCode.F5;
    [SerializeField] private KeyCode biomeDebugOverlayToggleKey = KeyCode.F6;
    [SerializeField] private KeyCode debugEncounterWindowToggleKey = KeyCode.BackQuote;

    [Header("UI")]
    [SerializeField] private KeyCode mapClosePrimaryKey = KeyCode.Escape;
    [SerializeField] private KeyCode mapCloseSecondaryKey = KeyCode.Backspace;

    public bool WasKiraDebugStatePressed(KiraCharacterState state)
    {
        switch (state)
        {
            case KiraCharacterState.Walk:
                return Input.GetKeyDown(kiraWalkKey);
            case KiraCharacterState.Situps:
                return Input.GetKeyDown(kiraSitupsKey);
            case KiraCharacterState.Idle:
                return Input.GetKeyDown(kiraIdleKey);
            case KiraCharacterState.Sit:
                return Input.GetKeyDown(kiraSitKey);
            default:
                return false;
        }
    }

    public bool WasConversationTogglePressed()
    {
        return Input.GetKeyDown(conversationToggleKey);
    }

    public bool WasBiomeDebugOverlayTogglePressed()
    {
        return Input.GetKeyDown(biomeDebugOverlayToggleKey);
    }

    public bool WasDebugEncounterWindowTogglePressed()
    {
        return Input.GetKeyDown(debugEncounterWindowToggleKey);
    }

    public bool WasMapClosePressed()
    {
        return Input.GetKeyDown(mapClosePrimaryKey) || Input.GetKeyDown(mapCloseSecondaryKey);
    }
}

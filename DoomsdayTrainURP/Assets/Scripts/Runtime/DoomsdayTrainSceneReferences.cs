using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DoomsdayTrainSceneReferences : MonoBehaviour
{
    [Header("Core")]
    [SerializeField] private TrainController trainController;
    [SerializeField] private GroundScroller groundScroller;
    [SerializeField] private CameraTrainFollow cameraFollow;
    [SerializeField] private Canvas mainCanvas;
    [SerializeField] private UIManager uiManager;
    [SerializeField] private GroundBiomeTravelController biomeTravelController;
    [SerializeField] private EnemyDirector enemyDirector;
    [SerializeField] private DangerAtmosphereController dangerAtmosphereController;
    [SerializeField] private CharacterConversationDirector conversationDirector;
    [SerializeField] private DialogueBubbleSystem dialogueBubbleSystem;
    [SerializeField] private GameInputRouter inputRouter;

    [Header("Camera Anchors")]
    [SerializeField] private Transform characterCameraAnchor;

    [Header("Character Anchors")]
    [SerializeField] private Renderer trainFloorRenderer;
    [SerializeField] private Transform sitPoint;
    [SerializeField] private Transform situpsPoint;
    [SerializeField] private Transform talkPoint;
    [SerializeField] private CharacterSelection[] characters = Array.Empty<CharacterSelection>();

    public static DoomsdayTrainSceneReferences Active { get; private set; }

    public TrainController TrainController => trainController;
    public GroundScroller GroundScroller => groundScroller;
    public CameraTrainFollow CameraFollow => cameraFollow;
    public Canvas MainCanvas => mainCanvas;
    public UIManager UIManager => uiManager;
    public GroundBiomeTravelController BiomeTravelController => biomeTravelController;
    public EnemyDirector EnemyDirector => enemyDirector;
    public DangerAtmosphereController DangerAtmosphereController => dangerAtmosphereController;
    public CharacterConversationDirector ConversationDirector => conversationDirector;
    public DialogueBubbleSystem DialogueBubbleSystem => dialogueBubbleSystem;
    public Transform CharacterCameraAnchor => characterCameraAnchor;
    public Renderer TrainFloorRenderer => trainFloorRenderer;
    public Transform SitPoint => sitPoint;
    public Transform SitupsPoint => situpsPoint;
    public Transform TalkPoint => talkPoint;
    public GameInputRouter InputRouter => inputRouter;
    public CharacterSelection[] Characters => characters;

    private void Awake()
    {
        if (Active != null && Active != this)
            Debug.LogWarning("Multiple DoomsdayTrainSceneReferences instances are active. Using the latest instance.", this);

        Active = this;
    }

    private void OnDestroy()
    {
        if (Active == this)
            Active = null;
    }

    public static T Resolve<T>(T existing, System.Func<DoomsdayTrainSceneReferences, T> selector) where T : UnityEngine.Object
    {
        if (existing != null)
            return existing;

        DoomsdayTrainSceneReferences active = Active;
        if (active != null && selector != null)
        {
            T fromRefs = selector(active);
            if (fromRefs != null)
                return fromRefs;
        }

        return FindObjectOfType<T>();
    }

    public bool TryGetCharacterRoot(string objectName, out Transform root)
    {
        root = null;
        if (string.IsNullOrWhiteSpace(objectName) || characters == null)
            return false;

        for (int i = 0; i < characters.Length; i++)
        {
            CharacterSelection character = characters[i];
            if (character == null)
                continue;

            if (character.name == objectName)
            {
                root = character.transform;
                return true;
            }
        }

        return false;
    }

    public static void ResetStaticState()
    {
        Active = null;
    }
}

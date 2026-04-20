using UnityEngine;

[DisallowMultipleComponent]
public sealed class GroundBiomeDebugOverlay : MonoBehaviour
{
    [SerializeField] private bool visible;
    [SerializeField] private Rect windowRect = new Rect(24f, 128f, 360f, 220f);
    [SerializeField] private GroundBiomeTravelController biomeTravelController;
    [SerializeField] private GroundScroller groundScroller;
    [SerializeField] private DangerAtmosphereController dangerAtmosphereController;
    [SerializeField] private GameInputRouter inputRouter;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Update()
    {
        if (inputRouter != null && inputRouter.WasBiomeDebugOverlayTogglePressed())
            visible = !visible;

        ResolveReferences();
    }

    private void OnGUI()
    {
        if (!visible)
            return;

        windowRect = GUI.Window(GetInstanceID(), windowRect, DrawWindow, "Biome Debug");
    }

    private void DrawWindow(int windowId)
    {
        GUILayout.BeginVertical();

        if (biomeTravelController == null)
        {
            GUILayout.Label("BiomeTravelController: missing");
        }
        else
        {
            GUILayout.Label("ArrivedBiome: " + biomeTravelController.ArrivedBiome);
            GUILayout.Label("PendingDestination: " + biomeTravelController.PendingDestination);
            GUILayout.Label("HasPendingDestination: " + biomeTravelController.HasPendingDestination);
            GUILayout.Label("QueuedChunkCount: " + biomeTravelController.QueuedChunkCount);
            GUILayout.Label("TransitionActive: " + biomeTravelController.IsTravelTransitionActive);
            GUILayout.Label("LastRecycledChunkBiome: " + biomeTravelController.LastRecycledChunkBiome);
            GUILayout.Label("MiddleVisibleBiome: " + biomeTravelController.MiddleVisibleBiome);
            GUILayout.Label("FrontQueuedBiome: " + biomeTravelController.FrontQueuedBiome);
        }

        GUILayout.Space(8f);

        if (groundScroller == null)
        {
            GUILayout.Label("GroundScroller: missing");
        }
        else
        {
            GUILayout.Label("ScrollerSpeed: " + groundScroller.scrollSpeed.ToString("0.00"));
            GUILayout.Label("LastChunk: " + GetChunkLabel(groundScroller.LastChunk));
            GUILayout.Label("MiddleChunk: " + GetChunkLabel(groundScroller.MiddleChunk));
            GUILayout.Label("FrontChunk: " + GetChunkLabel(groundScroller.FrontChunk));
        }

        GUILayout.Space(8f);
        GUILayout.Label("DangerAtmosphereActive: " + (dangerAtmosphereController != null && dangerAtmosphereController.IsPostFxActive));

        GUILayout.EndVertical();
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
    }

    private static string GetChunkLabel(Transform chunk)
    {
        if (chunk == null)
            return "null";

        return chunk.name + " z=" + chunk.position.z.ToString("0.00");
    }

    private void ResolveReferences()
    {
        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references == null)
            return;

        if (biomeTravelController == null)
            biomeTravelController = references.BiomeTravelController;

        if (groundScroller == null)
            groundScroller = references.GroundScroller;

        if (dangerAtmosphereController == null)
            dangerAtmosphereController = references.DangerAtmosphereController;

        if (inputRouter == null)
            inputRouter = references.InputRouter;
    }
}

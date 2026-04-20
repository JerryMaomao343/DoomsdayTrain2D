using UnityEngine;

[DisallowMultipleComponent]
public sealed class GroundBiomeAtmosphereController : MonoBehaviour
{
    [SerializeField] private GroundBiomeTravelController biomeTravelController;
    [SerializeField] private DangerAtmosphereController dangerAtmosphereController;
    [SerializeField] private GroundBiome triggerBiome = GroundBiome.Break;
    [SerializeField] private bool playPromptOnEnter = false;
    [SerializeField] private string sourceId = "biome.break";

    private bool isActive;

    private void Reset()
    {
        AutoResolveReferences();
    }

    private void OnValidate()
    {
        AutoResolveReferences();
    }

    private void OnEnable()
    {
        AutoResolveReferences();

        if (biomeTravelController != null)
            biomeTravelController.OnTravelStateChanged += HandleTravelStateChanged;

        RefreshState(true);
    }

    private void OnDisable()
    {
        if (biomeTravelController != null)
            biomeTravelController.OnTravelStateChanged -= HandleTravelStateChanged;

        if (dangerAtmosphereController != null)
            dangerAtmosphereController.SetSourceActive(sourceId, false);

        isActive = false;
    }

    private void HandleTravelStateChanged()
    {
        RefreshState(false);
    }

    private void Update()
    {
        RefreshState(false);
    }

    private void RefreshState(bool force)
    {
        bool shouldBeActive = biomeTravelController != null
            && biomeTravelController.CurrentBiome == triggerBiome;

        if (!force && isActive == shouldBeActive)
            return;

        bool wasActive = isActive;
        isActive = shouldBeActive;

        if (dangerAtmosphereController == null)
            return;

        if (!wasActive && isActive && playPromptOnEnter)
            dangerAtmosphereController.PlayPrompt();

        dangerAtmosphereController.SetSourceActive(sourceId, isActive);
    }

    private void AutoResolveReferences()
    {
        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null)
        {
            if (biomeTravelController == null)
                biomeTravelController = references.BiomeTravelController;

            if (dangerAtmosphereController == null)
                dangerAtmosphereController = references.DangerAtmosphereController;
        }

        if (biomeTravelController == null)
            biomeTravelController = GetComponent<GroundBiomeTravelController>();

        if (biomeTravelController == null)
            biomeTravelController = FindObjectOfType<GroundBiomeTravelController>();

        if (dangerAtmosphereController == null)
            dangerAtmosphereController = FindObjectOfType<DangerAtmosphereController>();
    }
}

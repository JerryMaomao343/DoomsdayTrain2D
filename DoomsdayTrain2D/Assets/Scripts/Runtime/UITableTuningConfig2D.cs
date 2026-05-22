using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [CreateAssetMenu(menuName = "Doomsday Train/UITable Tuning Config 2D", fileName = "UITableTuningConfig2D")]
    public sealed class UITableTuningConfig2D : ScriptableObject
    {
        [Header("Board")]
        [Min(0.1f)] public float itemScale = 1f;
        public Vector2 itemGap = new(64f, 64f);
        public Vector2 pieceOffset = new(0f, 42f);
        [Min(0f)] public Vector2 boardPadding = new(260f, 260f);
        [Min(0f)] public float horizontalEdgePadding = 24f;
        [Min(0.01f)] public float stepMoveDuration = 0.22f;
        [Min(0.01f)] public float stepLiftDuration = 0.075f;
        [Min(0f)] public float liftDistance = 24f;
        [Min(0f)] public float followStepDuration = 0.16f;
        [Min(0.01f)] public float boardTravelScrollSpeed = 10f;
        public Vector3 landingPunchScale = new(0.12f, 0.12f, 0f);
        [Min(0f)] public float landedFlashDuration = 0.18f;
        public Color landedFlashColor = new(1f, 0.96f, 0.72f, 1f);

        [Header("Slot")]
        public int minValue = 0;
        public int maxValue = 3;
        public float firstReelDuration = 0.48f;
        public float resultStepInterval = 1f;
        public float textRollTickInterval = 0.055f;
        public float textRollOffset = 42f;
        public float panelPopDuration = 0.16f;
        [Range(0.1f, 0.9f)] public float reelCueIntervalRatio = 0.5f;
        public Vector3 panelPopScale = new(0.08f, 0.08f, 0f);
        public Vector3 reelCuePunchScale = new(0.12f, 0.12f, 0f);
        public Vector3 reelSwayRotation = new(0f, 0f, 16f);
        public Vector3 multiplierPulseScale = new(0.25f, 0.25f, 0f);
        public Vector3 stopPunchScale = new(0.35f, 0.35f, 0f);
        public Vector2 multiplierBubbleHorizontalRange = new(70f, 150f);
        public Vector2 multiplierBubbleVerticalRange = new(-36f, 58f);
        [Min(0f)] public float multiplierBubbleLifeExtension = 0.3f;
        [Min(0f)] public float multiplierApplyDelay = 0.3f;
        public Color duplicateMultiplierBubbleColor = new(1f, 0.85f, 0.35f, 0.98f);
        public Color tripleMultiplierBubbleColor = new(1f, 0.65f, 0.25f, 0.98f);
    }
}

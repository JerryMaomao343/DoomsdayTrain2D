using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [CreateAssetMenu(menuName = "Doomsday Train/Turret Muzzle Profile 2D", fileName = "TurretMuzzleProfile2D")]
    public sealed class TurretMuzzleProfile2D : ScriptableObject
    {
        [System.Serializable]
        public struct Frame
        {
            public Sprite sprite;
            public float angle;
            public Vector2 muzzleLocalPosition;
            public float fireAngle;
        }

#if UNITY_EDITOR
        [SerializeField] private Vector2 spritePreviewLocalPosition;
        [SerializeField] private Vector2 spritePreviewScale = Vector2.one;
#endif
        [SerializeField] private Frame[] frames = new Frame[36];

        public int FrameCount => frames?.Length ?? 0;

        public Frame GetFrame(int index)
        {
            if (frames == null || frames.Length == 0)
            {
                return default;
            }

            return frames[Mathf.Clamp(index, 0, frames.Length - 1)];
        }

        public int GetNearestFrameIndex(Vector2 direction)
        {
            if (frames == null || frames.Length == 0 || direction.sqrMagnitude < 0.0001f)
            {
                return 0;
            }

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            if (angle < 0f)
            {
                angle += 360f;
            }

            int nearestIndex = 0;
            float nearestDelta = float.PositiveInfinity;
            for (int i = 0; i < frames.Length; i++)
            {
                float delta = Mathf.Abs(Mathf.DeltaAngle(angle, frames[i].angle));
                if (delta < nearestDelta)
                {
                    nearestDelta = delta;
                    nearestIndex = i;
                }
            }

            return nearestIndex;
        }

        public Vector2 GetFireDirection(int index)
        {
            Frame frame = GetFrame(index);
            float radians = frame.fireAngle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)).normalized;
        }

#if UNITY_EDITOR
        public void SetFrame(int index, Frame frame)
        {
            if (frames == null || index < 0 || index >= frames.Length)
            {
                return;
            }

            frames[index] = frame;
        }
#endif
    }
}

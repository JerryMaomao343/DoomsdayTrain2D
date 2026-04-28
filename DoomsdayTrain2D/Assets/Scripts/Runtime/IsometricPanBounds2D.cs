using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public sealed class IsometricPanBounds2D
    {
        private static readonly Vector2 DefaultAxisA = new(0.8944272f, 0.4472136f);
        private static readonly Vector2 DefaultAxisB = new(-0.8944272f, 0.4472136f);

        private readonly Vector3 originWorld;
        private readonly Vector2 axisA;
        private readonly Vector2 axisB;
        private readonly Vector2 localCenter;
        private readonly Vector2 localSize;

        public bool IsValid { get; }

        private Vector2 LocalMin => localCenter - (localSize * 0.5f);
        private Vector2 LocalMax => localCenter + (localSize * 0.5f);

        private IsometricPanBounds2D(Vector3 originWorld, Vector2 axisA, Vector2 axisB, Vector2 localCenter, Vector2 localSize)
        {
            this.originWorld = originWorld;
            this.axisA = NormalizeAxis(axisA, DefaultAxisA);
            this.axisB = NormalizeAxis(axisB, DefaultAxisB);
            this.localCenter = localCenter;
            this.localSize = localSize;
            IsValid = localSize.x > 0.001f && localSize.y > 0.001f;
        }

        public Vector3 Clamp(Vector3 worldPosition)
        {
            if (!IsValid)
            {
                return worldPosition;
            }

            Vector2 basisPoint = WorldToBasis(worldPosition);
            Vector2 min = LocalMin;
            Vector2 max = LocalMax;
            basisPoint.x = Mathf.Clamp(basisPoint.x, min.x, max.x);
            basisPoint.y = Mathf.Clamp(basisPoint.y, min.y, max.y);
            Vector2 clamped = BasisToWorld(basisPoint);
            worldPosition.x = clamped.x;
            worldPosition.y = clamped.y;
            return worldPosition;
        }

        public Vector3 ApplyRubberBand(Vector3 dragStartWorld, Vector3 targetWorld, float rubberStrength, float referenceSize)
        {
            if (!IsValid)
            {
                return targetWorld;
            }

            Vector2 targetBasis = WorldToBasis(targetWorld);
            if (IsInside(targetBasis))
            {
                return targetWorld;
            }

            Vector2 startBasis = WorldToBasis(dragStartWorld);
            if (!IsInside(startBasis))
            {
                startBasis = ClampBasis(startBasis);
            }

            Vector2 anchorBasis = GetRectIntersectionPoint(startBasis, targetBasis);
            Vector3 anchorWorld = BasisPoint(anchorBasis);
            Vector3 overshoot = targetWorld - anchorWorld;
            float overshootDistance = overshoot.magnitude;
            if (overshootDistance <= Mathf.Epsilon)
            {
                return anchorWorld;
            }

            float compressedDistance = RubberDelta(overshootDistance, rubberStrength, referenceSize);
            Vector3 displayPosition = anchorWorld + (overshoot / overshootDistance) * compressedDistance;
            displayPosition.z = targetWorld.z;
            return displayPosition;
        }

        public Vector3[] GetGizmoCorners()
        {
            if (!IsValid)
            {
                return System.Array.Empty<Vector3>();
            }

            Vector2 min = LocalMin;
            Vector2 max = LocalMax;
            return new[]
            {
                BasisPoint(new Vector2(min.x, min.y)),
                BasisPoint(new Vector2(min.x, max.y)),
                BasisPoint(new Vector2(max.x, max.y)),
                BasisPoint(new Vector2(max.x, min.y))
            };
        }

        public static bool TryCreateOverview(
            Renderer[] renderers,
            Vector3 originWorld,
            Vector2 axisA,
            Vector2 axisB,
            float width,
            float lengthPadding,
            out IsometricPanBounds2D bounds)
        {
            bounds = null;
            if (!TryProjectRendererBounds(renderers, originWorld, axisA, axisB, out float minX, out float maxX, out float minY, out float maxY))
            {
                return false;
            }

            Vector2 localCenter = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            Vector2 localSize = new(
                Mathf.Max(0.1f, (maxX - minX) + Mathf.Max(0f, lengthPadding)),
                Mathf.Max(0.1f, width));

            bounds = new IsometricPanBounds2D(originWorld, axisA, axisB, localCenter, localSize);
            return bounds.IsValid;
        }

        public static bool TryCreateObservation(
            Renderer[] renderers,
            Vector2 axisA,
            Vector2 axisB,
            float width,
            float lengthPadding,
            out IsometricPanBounds2D bounds)
        {
            bounds = null;
            if (renderers == null || renderers.Length == 0)
            {
                return false;
            }

            Bounds combinedBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer != null)
                {
                    combinedBounds.Encapsulate(renderer.bounds);
                }
            }

            Vector3 originWorld = combinedBounds.center;
            if (!TryProjectRendererBounds(renderers, originWorld, axisA, axisB, out float minX, out float maxX, out _, out _))
            {
                return false;
            }

            Vector2 localSize = new(
                Mathf.Max(0.1f, (maxX - minX) + Mathf.Max(0f, lengthPadding)),
                Mathf.Max(0.1f, width));

            bounds = new IsometricPanBounds2D(originWorld, axisA, axisB, Vector2.zero, localSize);
            return bounds.IsValid;
        }

        private Vector2 WorldToBasis(Vector3 worldPoint)
        {
            Vector2 relative = new(worldPoint.x - originWorld.x, worldPoint.y - originWorld.y);
            float determinant = (axisA.x * axisB.y) - (axisA.y * axisB.x);
            if (Mathf.Abs(determinant) < 0.0001f)
            {
                return Vector2.zero;
            }

            float inverseDeterminant = 1f / determinant;
            float axisAValue = ((relative.x * axisB.y) - (relative.y * axisB.x)) * inverseDeterminant;
            float axisBValue = ((axisA.x * relative.y) - (axisA.y * relative.x)) * inverseDeterminant;
            return new Vector2(axisAValue, axisBValue);
        }

        private Vector2 BasisToWorld(Vector2 basisPoint)
        {
            return new Vector2(originWorld.x, originWorld.y)
                + (axisA * basisPoint.x)
                + (axisB * basisPoint.y);
        }

        private Vector2 ClampBasis(Vector2 basisPoint)
        {
            Vector2 min = LocalMin;
            Vector2 max = LocalMax;
            basisPoint.x = Mathf.Clamp(basisPoint.x, min.x, max.x);
            basisPoint.y = Mathf.Clamp(basisPoint.y, min.y, max.y);
            return basisPoint;
        }

        private bool IsInside(Vector2 basisPoint)
        {
            Vector2 min = LocalMin;
            Vector2 max = LocalMax;
            return basisPoint.x >= min.x && basisPoint.x <= max.x
                && basisPoint.y >= min.y && basisPoint.y <= max.y;
        }

        private Vector2 GetRectIntersectionPoint(Vector2 start, Vector2 target)
        {
            Vector2 delta = target - start;
            Vector2 min = LocalMin;
            Vector2 max = LocalMax;
            float intersectionT = 1f;

            if (Mathf.Abs(delta.x) > Mathf.Epsilon)
            {
                if (target.x < min.x)
                {
                    intersectionT = Mathf.Min(intersectionT, (min.x - start.x) / delta.x);
                }
                else if (target.x > max.x)
                {
                    intersectionT = Mathf.Min(intersectionT, (max.x - start.x) / delta.x);
                }
            }

            if (Mathf.Abs(delta.y) > Mathf.Epsilon)
            {
                if (target.y < min.y)
                {
                    intersectionT = Mathf.Min(intersectionT, (min.y - start.y) / delta.y);
                }
                else if (target.y > max.y)
                {
                    intersectionT = Mathf.Min(intersectionT, (max.y - start.y) / delta.y);
                }
            }

            return start + (delta * Mathf.Clamp01(intersectionT));
        }

        private Vector3 BasisPoint(Vector2 basisPoint)
        {
            Vector2 worldPoint = BasisToWorld(basisPoint);
            return new Vector3(worldPoint.x, worldPoint.y, originWorld.z);
        }

        private static float RubberDelta(float overStretching, float rubberStrength, float referenceSize)
        {
            float safeReference = Mathf.Max(0.1f, referenceSize);
            float stretch = Mathf.Abs(overStretching);
            return (1f - (1f / ((stretch * Mathf.Max(0.01f, rubberStrength) / safeReference) + 1f))) * safeReference;
        }

        private static bool TryProjectRendererBounds(
            Renderer[] renderers,
            Vector3 originWorld,
            Vector2 axisA,
            Vector2 axisB,
            out float minX,
            out float maxX,
            out float minY,
            out float maxY)
        {
            minX = 0f;
            maxX = 0f;
            minY = 0f;
            maxY = 0f;
            if (renderers == null || renderers.Length == 0)
            {
                return false;
            }

            Vector2 normalizedAxisA = NormalizeAxis(axisA, DefaultAxisA);
            Vector2 normalizedAxisB = NormalizeAxis(axisB, DefaultAxisB);
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                Bounds worldBounds = renderer.bounds;
                Vector3 extents = worldBounds.extents;
                Vector3 center = worldBounds.center;
                Vector3[] corners =
                {
                    center + new Vector3(-extents.x, -extents.y, -extents.z),
                    center + new Vector3(-extents.x, -extents.y, extents.z),
                    center + new Vector3(-extents.x, extents.y, -extents.z),
                    center + new Vector3(-extents.x, extents.y, extents.z),
                    center + new Vector3(extents.x, -extents.y, -extents.z),
                    center + new Vector3(extents.x, -extents.y, extents.z),
                    center + new Vector3(extents.x, extents.y, -extents.z),
                    center + new Vector3(extents.x, extents.y, extents.z)
                };

                for (int cornerIndex = 0; cornerIndex < corners.Length; cornerIndex++)
                {
                    Vector2 localPoint = WorldToBasis(corners[cornerIndex], originWorld, normalizedAxisA, normalizedAxisB);
                    if (!hasBounds)
                    {
                        minX = maxX = localPoint.x;
                        minY = maxY = localPoint.y;
                        hasBounds = true;
                        continue;
                    }

                    minX = Mathf.Min(minX, localPoint.x);
                    maxX = Mathf.Max(maxX, localPoint.x);
                    minY = Mathf.Min(minY, localPoint.y);
                    maxY = Mathf.Max(maxY, localPoint.y);
                }
            }

            return hasBounds;
        }

        private static Vector2 WorldToBasis(Vector3 worldPoint, Vector3 originWorld, Vector2 axisA, Vector2 axisB)
        {
            Vector2 relative = new(worldPoint.x - originWorld.x, worldPoint.y - originWorld.y);
            float determinant = (axisA.x * axisB.y) - (axisA.y * axisB.x);
            if (Mathf.Abs(determinant) < 0.0001f)
            {
                return Vector2.zero;
            }

            float inverseDeterminant = 1f / determinant;
            float axisAValue = ((relative.x * axisB.y) - (relative.y * axisB.x)) * inverseDeterminant;
            float axisBValue = ((axisA.x * relative.y) - (axisA.y * relative.x)) * inverseDeterminant;
            return new Vector2(axisAValue, axisBValue);
        }

        private static Vector2 NormalizeAxis(Vector2 axis, Vector2 fallback)
        {
            return axis.sqrMagnitude > 0.0001f ? axis.normalized : fallback;
        }
    }
}

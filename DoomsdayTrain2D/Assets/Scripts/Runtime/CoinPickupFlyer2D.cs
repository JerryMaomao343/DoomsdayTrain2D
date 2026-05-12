using System.Collections;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [RequireComponent(typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class CoinPickupFlyer2D : MonoBehaviour, IPooledRuntimeObject2D
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite[] spinSprites;
        [SerializeField, Min(1f)] private float framesPerSecond = 18f;
        [SerializeField, Min(0.01f)] private float popDuration = 0.22f;
        [SerializeField, Min(0f)] private float popHeight = 0.55f;
        [SerializeField, Min(0f)] private float popSideDistance = 0.22f;
        [SerializeField, Min(0.01f)] private float flyDuration = 0.55f;
        [SerializeField] private AnimationCurve flyCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private TrailRenderer trailRenderer;
        [SerializeField] private string sortingLayerName = "TrainExterior";
        [SerializeField] private int sortingOrder = 32000;
        [SerializeField] private int trailSortingOrderOffset = -10;

        private EconomyWallet2D wallet;
        private Camera targetCamera;
        private RectTransform uiTarget;
        private int currentFrame;
        private float nextFrameTime;
        private bool initialized;
        private Coroutine flyRoutine;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
            ApplySorting();
        }

        private void OnValidate()
        {
            AutoBind();
            ApplySorting();
        }

        private void Update()
        {
            if (initialized)
            {
                UpdateSpin();
            }
        }

        public void Initialize(
            Vector3 startWorldPosition,
            RectTransform targetRectTransform,
            Sprite[] sprites,
            EconomyWallet2D targetWallet,
            Camera worldCamera)
        {
            AutoBind();
            ApplySorting();
            transform.position = startWorldPosition;
            uiTarget = targetRectTransform;
            spinSprites = sprites;
            wallet = targetWallet != null ? targetWallet : EconomyWallet2D.Instance;
            if (worldCamera != null)
            {
                targetCamera = worldCamera;
            }
            else
            {
                RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                targetCamera = refs != null ? refs.MainCamera : null;
            }
            initialized = true;
            currentFrame = 0;
            nextFrameTime = 0f;
            UpdateSpin(force: true);

            if (trailRenderer != null)
            {
                trailRenderer.Clear();
            }

            StopFlyRoutine();
            flyRoutine = StartCoroutine(FlyRoutine(startWorldPosition));
        }

        private IEnumerator FlyRoutine(Vector3 startPosition)
        {
            Vector2 randomSide = Random.insideUnitCircle.normalized * popSideDistance;
            if (randomSide.sqrMagnitude < 0.0001f)
            {
                randomSide = Vector2.right * popSideDistance;
            }

            Vector3 popLand = startPosition + new Vector3(randomSide.x, randomSide.y * 0.35f, 0f);
            float elapsed = 0f;
            while (elapsed < popDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / popDuration);
                Vector3 position = Vector3.Lerp(startPosition, popLand, t);
                position.y += Mathf.Sin(t * Mathf.PI) * popHeight;
                transform.position = position;
                yield return null;
            }

            transform.position = popLand;
            elapsed = 0f;
            while (elapsed < flyDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / flyDuration);
                float eased = flyCurve != null ? flyCurve.Evaluate(t) : t;
                Vector3 targetPosition = ResolveTargetWorldPosition();
                transform.position = Vector3.Lerp(popLand, targetPosition, eased);
                yield return null;
            }

            wallet?.AddCoins(1);
            flyRoutine = null;
            if (!RuntimeObjectPool2D.Release(this))
            {
                Destroy(gameObject);
            }
        }

        public void OnBeforeReturnToPool()
        {
            initialized = false;
            StopFlyRoutine();
            if (trailRenderer != null)
            {
                trailRenderer.Clear();
            }
        }

        public void OnAfterTakeFromPool()
        {
            initialized = false;
            StopFlyRoutine();
            AutoBind();
            ApplySorting();
            if (trailRenderer != null)
            {
                trailRenderer.Clear();
            }
        }

        private Vector3 ResolveTargetWorldPosition()
        {
            if (targetCamera == null)
            {
                RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                targetCamera = refs != null ? refs.MainCamera : null;
            }

            if (uiTarget == null || targetCamera == null)
            {
                return transform.position;
            }

            Camera uiCamera = null;
            Canvas canvas = uiTarget.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                uiCamera = canvas.worldCamera;
            }

            Vector3 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, uiTarget.position);
            float distance = Mathf.Abs(targetCamera.transform.position.z - transform.position.z);
            screenPoint.z = distance;
            Vector3 worldPosition = targetCamera.ScreenToWorldPoint(screenPoint);
            worldPosition.z = transform.position.z;
            return worldPosition;
        }

        private void UpdateSpin(bool force = false)
        {
            if (spinSprites == null || spinSprites.Length == 0 || spriteRenderer == null)
            {
                return;
            }

            if (!force && Time.time < nextFrameTime)
            {
                return;
            }

            currentFrame = force ? 0 : (currentFrame + 1) % spinSprites.Length;
            spriteRenderer.sprite = spinSprites[currentFrame];
            nextFrameTime = Time.time + 1f / Mathf.Max(1f, framesPerSecond);
        }

        private void AutoBind()
        {
            spriteRenderer ??= GetComponent<SpriteRenderer>();
            trailRenderer ??= GetComponent<TrailRenderer>();
        }

        private void ApplySorting()
        {
            if (spriteRenderer != null)
            {
                if (!string.IsNullOrWhiteSpace(sortingLayerName))
                {
                    spriteRenderer.sortingLayerName = sortingLayerName;
                }

                spriteRenderer.sortingOrder = sortingOrder;
            }

            if (trailRenderer != null)
            {
                if (!string.IsNullOrWhiteSpace(sortingLayerName))
                {
                    trailRenderer.sortingLayerName = sortingLayerName;
                }

                trailRenderer.sortingOrder = sortingOrder + trailSortingOrderOffset;
            }
        }

        private void StopFlyRoutine()
        {
            if (flyRoutine == null)
            {
                return;
            }

            StopCoroutine(flyRoutine);
            flyRoutine = null;
        }
    }
}

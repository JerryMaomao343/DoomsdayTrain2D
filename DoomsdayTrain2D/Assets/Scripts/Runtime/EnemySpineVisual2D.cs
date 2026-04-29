using Spine.Unity;
using System.Collections;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemySpineVisual2D : MonoBehaviour
    {
        [SerializeField] private EnemyMover2D enemyMover;
        [SerializeField] private SkeletonAnimation skeletonAnimation;
        [SerializeField] private string runAnimationName = "run";
        [SerializeField] private string deathAnimationName = "dead_3";
        [SerializeField, Min(0.01f)] private float deathFallbackDuration = 1.5f;
        [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.08f;
        [SerializeField] private Color hitFlashColor = Color.white;
        [SerializeField] private Shader hitFlashShader;
        [SerializeField] private bool invertFacing;
        [SerializeField, Min(0f)] private float flipDeadZone = 0.01f;

        private int facingSign = 1;
        private Transform visualTransform;
        private Vector3 baseLocalScale = Vector3.one;
        private bool isDead;
        private Coroutine deathFallbackCoroutine;
        private Coroutine hitFlashCoroutine;
        private Spine.TrackEntry deathTrackEntry;
        private MeshRenderer skeletonRenderer;
        private Material[] normalMaterials;
        private Material[] flashMaterials;
        private Color normalSkeletonColor = Color.white;

        private void Reset()
        {
            enemyMover = GetComponent<EnemyMover2D>();
            skeletonAnimation = GetComponentInChildren<SkeletonAnimation>(true);
        }

        private void Awake()
        {
            ResolveReferences();
            CacheVisualTransform();
            CacheRendererMaterials();
            PlayRunAnimation();
            ApplyFacing();
        }

        private void OnEnable()
        {
            isDead = false;
            ResolveReferences();
            CacheVisualTransform();
            CacheRendererMaterials();
            RestoreNormalMaterials();
            PlayRunAnimation();
            ApplyFacing();
        }

        private void OnDisable()
        {
            UnsubscribeDeathComplete();
            RestoreNormalMaterials();
        }

        private void OnDestroy()
        {
            DestroyFlashMaterials();
        }

        private void LateUpdate()
        {
            if (isDead)
            {
                enemyMover?.ApplyGroundMotionOnly();
                return;
            }

            if (enemyMover == null || visualTransform == null)
            {
                return;
            }

            float velocityX = enemyMover.CurrentVelocity.x;
            if (velocityX > flipDeadZone)
            {
                facingSign = 1;
            }
            else if (velocityX < -flipDeadZone)
            {
                facingSign = -1;
            }

            ApplyFacing();
        }

        public void PlayHitFlash()
        {
            if (isDead || skeletonRenderer == null)
            {
                return;
            }

            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
            }

            hitFlashCoroutine = StartCoroutine(PlayHitFlashRoutine());
        }

        public void PlayDeathAndDestroy()
        {
            if (isDead)
            {
                return;
            }

            isDead = true;
            StopHitFlash();
            StopEnemyMotionAndCollision();
            PlayDeathAnimation();
        }

        private void ResolveReferences()
        {
            if (enemyMover == null)
            {
                enemyMover = GetComponent<EnemyMover2D>();
            }

            if (skeletonAnimation == null)
            {
                skeletonAnimation = GetComponentInChildren<SkeletonAnimation>(true);
            }
        }

        private void CacheVisualTransform()
        {
            if (skeletonAnimation == null)
            {
                visualTransform = null;
                return;
            }

            Transform nextVisualTransform = skeletonAnimation.transform;
            if (visualTransform == nextVisualTransform)
            {
                return;
            }

            visualTransform = nextVisualTransform;
            baseLocalScale = visualTransform.localScale;
        }

        private void CacheRendererMaterials()
        {
            if (skeletonAnimation == null)
            {
                skeletonRenderer = null;
                normalMaterials = null;
                flashMaterials = null;
                return;
            }

            MeshRenderer nextRenderer = skeletonAnimation.GetComponent<MeshRenderer>();
            if (skeletonRenderer == nextRenderer && normalMaterials != null)
            {
                return;
            }

            skeletonRenderer = nextRenderer;
            normalMaterials = skeletonRenderer != null ? skeletonRenderer.sharedMaterials : null;
            flashMaterials = CreateFlashMaterials(normalMaterials);

            if (skeletonAnimation.Skeleton != null)
            {
                Spine.Skeleton skeleton = skeletonAnimation.Skeleton;
                normalSkeletonColor = new Color(skeleton.R, skeleton.G, skeleton.B, skeleton.A);
            }
        }

        private void PlayRunAnimation()
        {
            if (isDead || skeletonAnimation == null || string.IsNullOrEmpty(runAnimationName))
            {
                return;
            }

            if (!skeletonAnimation.valid)
            {
                skeletonAnimation.Initialize(false);
            }

            skeletonAnimation.loop = true;
            skeletonAnimation.AnimationName = runAnimationName;

            if (skeletonAnimation.AnimationState != null)
            {
                Spine.TrackEntry current = skeletonAnimation.AnimationState.GetCurrent(0);
                if (current == null || current.Animation == null || current.Animation.Name != runAnimationName)
                {
                    skeletonAnimation.AnimationState.SetAnimation(0, runAnimationName, true);
                }
            }
        }

        private void PlayDeathAnimation()
        {
            if (skeletonAnimation == null || string.IsNullOrEmpty(deathAnimationName))
            {
                Destroy(gameObject);
                return;
            }

            if (!skeletonAnimation.valid)
            {
                skeletonAnimation.Initialize(false);
            }

            if (skeletonAnimation.AnimationState == null)
            {
                Destroy(gameObject);
                return;
            }

            UnsubscribeDeathComplete();
            skeletonAnimation.loop = false;
            skeletonAnimation.AnimationName = deathAnimationName;
            deathTrackEntry = skeletonAnimation.AnimationState.SetAnimation(0, deathAnimationName, false);
            deathTrackEntry.Complete += HandleDeathAnimationComplete;

            deathFallbackCoroutine = StartCoroutine(DestroyAfterDeathFallback());
        }

        private void StopEnemyMotionAndCollision()
        {
            if (enemyMover != null)
            {
                enemyMover.enabled = false;
            }

            Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }

            Rigidbody2D body = GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.velocity = Vector2.zero;
                body.angularVelocity = 0f;
                body.simulated = false;
            }
        }

        private System.Collections.IEnumerator PlayHitFlashRoutine()
        {
            ApplyFlashMaterials();
            yield return new WaitForSeconds(hitFlashDuration);
            RestoreNormalMaterials();
            hitFlashCoroutine = null;
        }

        private System.Collections.IEnumerator DestroyAfterDeathFallback()
        {
            yield return new WaitForSeconds(deathFallbackDuration);
            Destroy(gameObject);
        }

        private void HandleDeathAnimationComplete(Spine.TrackEntry trackEntry)
        {
            if (trackEntry != deathTrackEntry)
            {
                return;
            }

            if (deathFallbackCoroutine != null)
            {
                StopCoroutine(deathFallbackCoroutine);
                deathFallbackCoroutine = null;
            }

            Destroy(gameObject);
        }

        private void UnsubscribeDeathComplete()
        {
            if (deathTrackEntry != null)
            {
                deathTrackEntry.Complete -= HandleDeathAnimationComplete;
                deathTrackEntry = null;
            }
        }

        private void StopHitFlash()
        {
            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
                hitFlashCoroutine = null;
            }

            RestoreNormalMaterials();
        }

        private void ApplyFlashMaterials()
        {
            SetSpineMaterialOverrides(enabled: true);

            if (skeletonRenderer != null && flashMaterials != null && flashMaterials.Length > 0)
            {
                skeletonRenderer.sharedMaterials = flashMaterials;
            }

            ApplySkeletonColor(hitFlashColor);
            ForceSkeletonMeshRefresh();
        }

        private void RestoreNormalMaterials()
        {
            SetSpineMaterialOverrides(enabled: false);

            if (skeletonRenderer != null && normalMaterials != null && normalMaterials.Length > 0)
            {
                skeletonRenderer.sharedMaterials = normalMaterials;
            }

            ApplySkeletonColor(normalSkeletonColor);
            ForceSkeletonMeshRefresh();
        }

        private void SetSpineMaterialOverrides(bool enabled)
        {
            if (skeletonAnimation == null || normalMaterials == null)
            {
                return;
            }

            var property = skeletonAnimation.GetType().GetProperty("CustomMaterialOverride");
            if (property == null || property.GetValue(skeletonAnimation) is not IDictionary overrides)
            {
                return;
            }

            overrides.Clear();
            if (!enabled || flashMaterials == null)
            {
                return;
            }

            int count = Mathf.Min(normalMaterials.Length, flashMaterials.Length);
            for (int i = 0; i < count; i++)
            {
                Material normalMaterial = normalMaterials[i];
                Material flashMaterial = flashMaterials[i];
                if (normalMaterial == null || flashMaterial == null)
                {
                    continue;
                }

                overrides[normalMaterial] = flashMaterial;
            }
        }

        private Material[] CreateFlashMaterials(Material[] sourceMaterials)
        {
            if (sourceMaterials == null || sourceMaterials.Length == 0)
            {
                return null;
            }

            Shader fillShader = hitFlashShader != null ? hitFlashShader : Shader.Find("Spine/Skeleton Fill");
            if (fillShader == null)
            {
                return null;
            }

            Material[] materials = new Material[sourceMaterials.Length];
            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                Material sourceMaterial = sourceMaterials[i];
                if (sourceMaterial == null)
                {
                    continue;
                }

                Material material = new(sourceMaterial)
                {
                    shader = fillShader,
                    name = sourceMaterial.name + "_HitFlash"
                };
                material.SetColor("_FillColor", hitFlashColor);
                material.SetFloat("_FillPhase", 1f);
                materials[i] = material;
            }

            return materials;
        }

        private void ApplySkeletonColor(Color color)
        {
            if (skeletonAnimation == null)
            {
                return;
            }

            if (!skeletonAnimation.valid)
            {
                skeletonAnimation.Initialize(false);
            }

            skeletonAnimation.Skeleton?.SetColor(color);
        }

        private void ForceSkeletonMeshRefresh()
        {
            if (skeletonAnimation == null || !skeletonAnimation.valid)
            {
                return;
            }

            skeletonAnimation.LateUpdate();
        }

        private void DestroyFlashMaterials()
        {
            if (flashMaterials == null)
            {
                return;
            }

            for (int i = 0; i < flashMaterials.Length; i++)
            {
                Material material = flashMaterials[i];
                if (material != null)
                {
                    Destroy(material);
                }
            }

            flashMaterials = null;
        }

        private void ApplyFacing()
        {
            if (visualTransform == null)
            {
                return;
            }

            int resolvedSign = invertFacing ? -facingSign : facingSign;
            visualTransform.localScale = new Vector3(
                Mathf.Abs(baseLocalScale.x) * resolvedSign,
                baseLocalScale.y,
                baseLocalScale.z);
        }
    }
}

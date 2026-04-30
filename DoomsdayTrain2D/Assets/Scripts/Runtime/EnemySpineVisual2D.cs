using System.Collections;
using Spine.Unity;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemySpineVisual2D : MonoBehaviour
    {
        [SerializeField] private EnemyMover2D enemyMover;
        [SerializeField] private SkeletonAnimation skeletonAnimation;
        [SerializeField] private string runAnimationName = "run";
        [SerializeField] private string idleAnimationName = "idle";
        [SerializeField] private string deathAnimationName = "dead_3";
        [SerializeField, Min(0.05f)] private float deathFallbackDuration = 1.5f;
        [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.08f;
        [SerializeField] private bool invertFacing;
        [SerializeField, Min(0f)] private float flipDeadZone = 0.01f;
        [SerializeField, Min(0f)] private float idleSpeedThreshold = 0.05f;

        private Transform visualTransform;
        private Vector3 baseScale = Vector3.one;
        private int facingSign = 1;
        private string currentAnimationName;
        private bool currentAnimationLoop;
        private bool dead;
        private Coroutine flashRoutine;
        private Coroutine deathRoutine;
        private MeshRenderer skeletonRenderer;
        private Material[] normalMaterials;
        private Material[] flashMaterials;

        private void Reset()
        {
            enemyMover = GetComponent<EnemyMover2D>();
            skeletonAnimation = GetComponentInChildren<SkeletonAnimation>(true);
        }

        private void Awake()
        {
            ResolveReferences();
            CacheVisualTransform();
        }

        private void OnEnable()
        {
            dead = false;
            ResolveReferences();
            CacheVisualTransform();
            CacheFlashMaterials();
            RestoreNormalMaterials();
            SetSkeletonColor(Color.white);
            PlayAnimation(idleAnimationName, true);
            ApplyFacing();
        }

        private void OnDisable()
        {
            RestoreNormalMaterials();
            SetSkeletonColor(Color.white);
        }

        private void OnDestroy()
        {
            DestroyFlashMaterials();
        }

        private void LateUpdate()
        {
            if (dead)
            {
                enemyMover?.ApplyGroundMotionOnly();
                return;
            }

            if (enemyMover == null)
            {
                return;
            }

            Vector2 velocity = enemyMover.CurrentVelocity;
            if (velocity.sqrMagnitude <= idleSpeedThreshold * idleSpeedThreshold)
            {
                PlayAnimation(idleAnimationName, true);
                ApplyFacing();
                return;
            }

            PlayAnimation(runAnimationName, true);
            if (velocity.x > flipDeadZone)
            {
                facingSign = 1;
            }
            else if (velocity.x < -flipDeadZone)
            {
                facingSign = -1;
            }

            ApplyFacing();
        }

        public void PlayHitFlash()
        {
            if (dead || skeletonAnimation == null)
            {
                return;
            }

            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
            }

            flashRoutine = StartCoroutine(HitFlashRoutine());
        }

        public void PlayDeathAndDestroy()
        {
            if (dead)
            {
                return;
            }

            dead = true;
            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
                flashRoutine = null;
            }

            RestoreNormalMaterials();
            SetSkeletonColor(Color.white);
            DisableHitAndMove();
            PlayAnimation(deathAnimationName, false);

            if (deathRoutine != null)
            {
                StopCoroutine(deathRoutine);
            }

            deathRoutine = StartCoroutine(DestroyAfterDelay());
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

            visualTransform = skeletonAnimation.transform;
            baseScale = visualTransform.localScale;
        }

        private void CacheFlashMaterials()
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

            DestroyFlashMaterials();
            skeletonRenderer = nextRenderer;
            normalMaterials = skeletonRenderer != null ? skeletonRenderer.sharedMaterials : null;
            flashMaterials = CreateFlashMaterials(normalMaterials);
        }

        private void PlayAnimation(string animationName, bool loop)
        {
            if (skeletonAnimation == null || string.IsNullOrEmpty(animationName))
            {
                return;
            }

            if (currentAnimationName == animationName && currentAnimationLoop == loop)
            {
                return;
            }

            skeletonAnimation.Initialize(false);
            skeletonAnimation.loop = loop;
            skeletonAnimation.AnimationName = animationName;
            currentAnimationName = animationName;
            currentAnimationLoop = loop;

            if (skeletonAnimation.AnimationState != null)
            {
                skeletonAnimation.AnimationState.SetAnimation(0, animationName, loop);
            }
        }

        private IEnumerator HitFlashRoutine()
        {
            ApplyFlashMaterials();
            yield return new WaitForSeconds(hitFlashDuration);
            RestoreNormalMaterials();
            flashRoutine = null;
        }

        private IEnumerator DestroyAfterDelay()
        {
            yield return new WaitForSeconds(deathFallbackDuration);
            Destroy(gameObject);
        }

        private void DisableHitAndMove()
        {
            if (enemyMover != null)
            {
                enemyMover.enabled = false;
            }

            foreach (Collider2D collider2d in GetComponentsInChildren<Collider2D>())
            {
                collider2d.enabled = false;
            }

            if (TryGetComponent(out Rigidbody2D body))
            {
                body.velocity = Vector2.zero;
                body.angularVelocity = 0f;
                body.simulated = false;
            }
        }

        private void SetSkeletonColor(Color color)
        {
            if (skeletonAnimation == null)
            {
                return;
            }

            skeletonAnimation.Initialize(false);
            skeletonAnimation.Skeleton?.SetColor(color);
        }

        private void ApplyFlashMaterials()
        {
            CacheFlashMaterials();

            if (skeletonRenderer != null && flashMaterials != null && flashMaterials.Length > 0)
            {
                skeletonRenderer.sharedMaterials = flashMaterials;
            }
        }

        private void RestoreNormalMaterials()
        {
            if (skeletonRenderer != null && normalMaterials != null && normalMaterials.Length > 0)
            {
                skeletonRenderer.sharedMaterials = normalMaterials;
            }
        }

        private Material[] CreateFlashMaterials(Material[] sourceMaterials)
        {
            if (sourceMaterials == null || sourceMaterials.Length == 0)
            {
                return null;
            }

            Shader flashShader = Shader.Find("DoomsdayTrain2D/Spine Hit Flash White");
            if (flashShader == null)
            {
                return null;
            }

            Material[] materials = new Material[sourceMaterials.Length];
            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                Material source = sourceMaterials[i];
                if (source == null)
                {
                    continue;
                }

                Material material = new(source)
                {
                    shader = flashShader,
                    name = source.name + "_RuntimeWhiteFlash"
                };
                materials[i] = material;
            }

            return materials;
        }

        private void DestroyFlashMaterials()
        {
            if (flashMaterials == null)
            {
                return;
            }

            for (int i = 0; i < flashMaterials.Length; i++)
            {
                if (flashMaterials[i] != null)
                {
                    Destroy(flashMaterials[i]);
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

            int sign = invertFacing ? facingSign : -facingSign;
            visualTransform.localScale = new Vector3(Mathf.Abs(baseScale.x) * sign, baseScale.y, baseScale.z);
        }
    }
}

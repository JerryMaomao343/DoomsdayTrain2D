using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class SceneYSortBootstrap2D : MonoBehaviour
    {
        private static SceneYSortBootstrap2D instance;

        [SerializeField] private bool bootstrapOnStart = true;
        [SerializeField] private int enemyOrderOffset = 0;
        [SerializeField] private int trainOrderOffset = 0;
        [SerializeField] private int worldObjectOrderOffset = 0;
        [SerializeField] private string ySortSortingLayer = "TrainExterior";
        [SerializeField] private bool configureWorldObjects = true;
        [SerializeField, Range(0f, 1f)] private float trainAnchorYNormalized = 0.5f;

        public static SceneYSortBootstrap2D Existing => instance;

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void Start()
        {
            if (bootstrapOnStart)
            {
                ApplyToScene();
            }
        }

        [ContextMenu("Apply To Scene")]
        public void ApplyToScene()
        {
            EnemyMover2D[] enemies = FindObjectsOfType<EnemyMover2D>(true);
            for (int i = 0; i < enemies.Length; i++)
            {
                ConfigureEnemy(enemies[i], enemyOrderOffset, ySortSortingLayer);
            }

            TrainCarHealth2D[] trainCars = FindObjectsOfType<TrainCarHealth2D>(true);
            for (int i = 0; i < trainCars.Length; i++)
            {
                ConfigureTrainCar(trainCars[i], trainOrderOffset, ySortSortingLayer, trainAnchorYNormalized);
            }

            if (configureWorldObjects)
            {
                ConfigureWorldObjects();
            }
        }

        public static void ConfigureEnemy(EnemyMover2D enemy, int orderOffset = 0, string sortingLayerName = "TrainExterior")
        {
            if (enemy == null)
            {
                return;
            }

            ConfigureTarget(enemy.transform, ResolveAnchorFromCollider(enemy.transform), orderOffset, dynamicSort: true, sortingLayerName);
        }

        public static void ConfigureTrainCar(TrainCarHealth2D car, int orderOffset = 0, string sortingLayerName = "TrainExterior", float anchorYNormalized = 0.5f)
        {
            if (car == null)
            {
                return;
            }

            ConfigureTarget(car.transform, ResolveAnchorFromCollider(car.transform, Mathf.Clamp01(anchorYNormalized)), orderOffset, dynamicSort: true, sortingLayerName);
        }

        public static void ConfigureWorldObject(Transform root, int orderOffset = 0, string sortingLayerName = "TrainExterior")
        {
            if (root == null)
            {
                return;
            }

            ConfigureTarget(root, ResolveAnchorFromRenderers(root), orderOffset, dynamicSort: true, sortingLayerName);
        }

        private static void ConfigureTarget(Transform target, Transform anchor, int orderOffset, bool dynamicSort, string sortingLayerName)
        {
            if (target == null || target.GetComponentInParent<Canvas>() != null)
            {
                return;
            }

            if (target.GetComponentInParent<SceneYSortIgnore2D>() != null)
            {
                return;
            }

            YSort2D ySort = target.GetComponent<YSort2D>();
            if (ySort == null)
            {
                ySort = target.gameObject.AddComponent<YSort2D>();
            }

            ySort.Configure(anchor != null ? anchor : target, orderOffset, dynamicSort, sortingLayerName);
        }

        private void ConfigureWorldObjects()
        {
            SpriteRenderer[] renderers = FindObjectsOfType<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer renderer = renderers[i];
                if (renderer == null
                    || renderer.GetComponentInParent<Canvas>() != null
                    || renderer.GetComponentInParent<YSort2D>() != null
                    || renderer.GetComponentInParent<TrainCarHealth2D>() != null
                    || renderer.GetComponentInParent<EnemyMover2D>() != null
                    || IsShadow(renderer.gameObject.name))
                {
                    continue;
                }

                Transform root = ResolveRenderableRoot(renderer.transform);
                if (root == null || root.GetComponentInParent<SceneYSortIgnore2D>() != null)
                {
                    continue;
                }

                ConfigureWorldObject(root, worldObjectOrderOffset, ySortSortingLayer);
            }
        }

        private static Transform ResolveRenderableRoot(Transform source)
        {
            SceneYSortObject2D explicitRoot = source.GetComponentInParent<SceneYSortObject2D>();
            if (explicitRoot != null)
            {
                return explicitRoot.transform;
            }

            return null;
        }

        private static Transform ResolveAnchorFromCollider(Transform root)
        {
            return ResolveAnchorFromCollider(root, 0f);
        }

        private static Transform ResolveAnchorFromCollider(Transform root, float anchorYNormalized)
        {
            Collider2D[] colliders = root.GetComponentsInChildren<Collider2D>(true);
            if (colliders.Length == 0)
            {
                return root;
            }

            Bounds bounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    bounds.Encapsulate(colliders[i].bounds);
                }
            }

            GameObject anchor = ResolveOrCreateAnchor(root, "YSortAnchor");
            float anchorY = Mathf.Lerp(bounds.min.y, bounds.max.y, Mathf.Clamp01(anchorYNormalized));
            anchor.transform.position = new Vector3(bounds.center.x, anchorY, root.position.z);
            return anchor.transform;
        }

        private static Transform ResolveAnchorFromRenderers(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return root;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            GameObject anchor = ResolveOrCreateAnchor(root, "YSortAnchor");
            anchor.transform.position = new Vector3(bounds.center.x, bounds.min.y, root.position.z);
            return anchor.transform;
        }

        private static GameObject ResolveOrCreateAnchor(Transform root, string anchorName)
        {
            Transform existing = root.Find(anchorName);
            if (existing != null)
            {
                return existing.gameObject;
            }

            GameObject anchor = new(anchorName);
            anchor.transform.SetParent(root, worldPositionStays: true);
            return anchor;
        }

        private static bool IsShadow(string objectName)
        {
            return objectName.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}

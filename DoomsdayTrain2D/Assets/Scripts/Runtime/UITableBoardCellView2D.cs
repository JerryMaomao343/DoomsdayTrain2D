using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UITableBoardCellView2D : MonoBehaviour
    {
        private const string IconResourceFolder = "Sprites/Icon";
        private const string FoilResourceFolder = "Foils";
        private static readonly Dictionary<string, Sprite> iconCache = new();
        private static readonly Dictionary<string, FoilDefinition2D> foilCache = new();

        [SerializeField] private RectTransform root;
        [SerializeField] private TMPro.TMP_Text locationText;
        [SerializeField] private Image iconImage;
        [SerializeField] private UIGridFoilHost2D foilHost;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnValidate()
        {
            ResolveReferences();
        }

        public void Apply(MapCellDefinition definition)
        {
            ResolveReferences();
            if (definition == null)
            {
                ApplyEmpty();
                return;
            }

            if (locationText != null)
            {
                locationText.text = definition.Name ?? string.Empty;
            }

            if (iconImage != null)
            {
                ApplyIcon(LoadIcon(definition.IconName));
            }

            if (foilHost != null)
            {
                ApplyFoils(LoadFoils(definition.FoilIds));
            }
        }

        public void ApplyIcon(Sprite sprite)
        {
            ResolveReferences();
            if (iconImage == null)
            {
                return;
            }

            iconImage.sprite = sprite;
            iconImage.enabled = sprite != null;
        }

        public void ApplyFoils(IReadOnlyList<FoilDefinition2D> foils)
        {
            ResolveReferences();
            if (foilHost == null)
            {
                return;
            }

            foilHost.Apply(foils);
        }

        public void ApplyEmpty()
        {
            ResolveReferences();
            if (locationText != null)
            {
                locationText.text = string.Empty;
            }

            if (iconImage != null)
            {
                iconImage.sprite = null;
                iconImage.enabled = false;
            }

            foilHost?.Clear();
        }

        public RectTransform Root => root != null ? root : transform as RectTransform;

        private static Sprite LoadIcon(string iconName)
        {
            if (string.IsNullOrWhiteSpace(iconName)) return null;
            if (iconCache.TryGetValue(iconName, out Sprite cached)) return cached;
            Sprite sprite = Resources.Load<Sprite>($"{IconResourceFolder}/{iconName}");
            iconCache[iconName] = sprite;
            return sprite;
        }

        private static List<FoilDefinition2D> LoadFoils(string[] foilIds)
        {
            List<FoilDefinition2D> foils = new();
            if (foilIds == null || foilIds.Length == 0)
            {
                return foils;
            }

            for (int i = 0; i < foilIds.Length; i++)
            {
                FoilDefinition2D foil = LoadFoil(foilIds[i]);
                if (foil != null)
                {
                    foils.Add(foil);
                }
            }

            return foils;
        }

        private static FoilDefinition2D LoadFoil(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            if (foilCache.TryGetValue(id, out FoilDefinition2D cached)) return cached;
            FoilDefinition2D foil = Resources.Load<FoilDefinition2D>($"{FoilResourceFolder}/{id}");
            foilCache[id] = foil;
            return foil;
        }

        private void ResolveReferences()
        {
            if (root == null)
            {
                root = transform as RectTransform;
            }

            if (locationText == null)
            {
                Transform child = transform.Find("LocationText");
                if (child == null)
                {
                    child = FindDeepChild(transform, "LocationText");
                }
                locationText = child != null ? child.GetComponent<TMPro.TMP_Text>() : null;
            }

            if (iconImage == null)
            {
                Transform child = transform.Find("Icon");
                if (child == null)
                {
                    child = FindDeepChild(transform, "Icon");
                }
                iconImage = child != null ? child.GetComponent<Image>() : null;
            }

            if (foilHost == null)
            {
                foilHost = GetComponent<UIGridFoilHost2D>();
            }
        }

        private static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == targetName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                Transform found = FindDeepChild(child, targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}

using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class GroundChunkTravelBanner2D : MonoBehaviour
    {
        public enum TriggerKind
        {
            Enter,
            Exit
        }

        [SerializeField] private string destinationName;
        [SerializeField] private string enterMessageFormat = "\u8fdb\u5165\uff1a{0}";
        [SerializeField] private string exitMessageFormat = "\u79bb\u5f00\uff1a{0}";

        private UIOverlayPresenter2D overlayPresenter;
        private bool enterShown;
        private bool exitShown;

        public static void ConfigureContent(GameObject contentRoot, string destinationDisplayName)
        {
            if (contentRoot == null || string.IsNullOrWhiteSpace(destinationDisplayName))
            {
                return;
            }

            GroundChunkTravelBanner2D announcer = contentRoot.GetComponent<GroundChunkTravelBanner2D>();
            if (announcer == null)
            {
                announcer = contentRoot.AddComponent<GroundChunkTravelBanner2D>();
            }

            announcer.destinationName = destinationDisplayName.Trim();
            announcer.enterShown = false;
            announcer.exitShown = false;
            announcer.ConfigureTriggers();
        }

        public void Show(TriggerKind kind)
        {
            if (string.IsNullOrWhiteSpace(destinationName))
            {
                return;
            }

            if (kind == TriggerKind.Enter)
            {
                if (enterShown)
                {
                    return;
                }

                enterShown = true;
                ResolveBanner()?.ShowMessage(string.Format(enterMessageFormat, destinationName));
                return;
            }

            if (exitShown)
            {
                return;
            }

            exitShown = true;
            ResolveBanner()?.ShowMessage(string.Format(exitMessageFormat, destinationName));
        }

        private void ConfigureTriggers()
        {
            Transform triggersRoot = transform.Find("Triggers");
            if (triggersRoot == null)
            {
                return;
            }

            Collider[] triggerColliders3D = triggersRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < triggerColliders3D.Length; i++)
            {
                Configure3DTrigger(triggerColliders3D[i]);
            }

            Collider2D[] triggerColliders2D = triggersRoot.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < triggerColliders2D.Length; i++)
            {
                Configure2DTrigger(triggerColliders2D[i], ResolveTriggerKind(triggerColliders2D[i].name));
            }
        }

        private void Configure3DTrigger(Collider triggerCollider)
        {
            if (triggerCollider == null)
            {
                return;
            }

            triggerCollider.isTrigger = true;
            Rigidbody body = triggerCollider.GetComponent<Rigidbody>();
            if (body == null)
            {
                body = triggerCollider.gameObject.AddComponent<Rigidbody>();
            }

            body.isKinematic = true;
            body.useGravity = false;

            if (triggerCollider is BoxCollider boxCollider)
            {
                ConfigureGenerated2DTrigger(boxCollider, ResolveTriggerKind(triggerCollider.name));
            }
        }

        private void Configure2DTrigger(Collider2D triggerCollider, TriggerKind triggerKind)
        {
            if (triggerCollider == null)
            {
                return;
            }

            triggerCollider.isTrigger = true;
            Rigidbody2D body = triggerCollider.GetComponent<Rigidbody2D>();
            if (body == null)
            {
                body = triggerCollider.gameObject.AddComponent<Rigidbody2D>();
            }

            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.simulated = true;

            GroundChunkTravelBannerTrigger2D trigger = triggerCollider.GetComponent<GroundChunkTravelBannerTrigger2D>();
            if (trigger == null)
            {
                trigger = triggerCollider.gameObject.AddComponent<GroundChunkTravelBannerTrigger2D>();
            }

            trigger.Configure(this, triggerKind);
        }

        private void ConfigureGenerated2DTrigger(BoxCollider sourceCollider, TriggerKind triggerKind)
        {
            Transform sourceTransform = sourceCollider.transform;
            const string generatedName = "__TravelBanner2DTrigger";
            Transform generated = sourceTransform.Find(generatedName);
            if (generated == null)
            {
                GameObject generatedObject = new(generatedName);
                generated = generatedObject.transform;
                generated.SetParent(sourceTransform, false);
            }

            generated.localPosition = Vector3.zero;
            generated.localRotation = Quaternion.identity;
            generated.localScale = Vector3.one;

            BoxCollider2D boxCollider2D = generated.GetComponent<BoxCollider2D>();
            if (boxCollider2D == null)
            {
                boxCollider2D = generated.gameObject.AddComponent<BoxCollider2D>();
            }

            boxCollider2D.isTrigger = true;
            boxCollider2D.offset = new Vector2(sourceCollider.center.x, sourceCollider.center.y);
            boxCollider2D.size = new Vector2(Mathf.Abs(sourceCollider.size.x), Mathf.Abs(sourceCollider.size.y));
            Configure2DTrigger(boxCollider2D, triggerKind);
        }

        private UIInformationBanner2D ResolveBanner()
        {
            if (overlayPresenter == null)
            {
                UIRoot2D root = UIRoot2D.Instance;
                overlayPresenter = root != null ? root.GetComponentInChildren<UIOverlayPresenter2D>(true) : null;
            }

            return overlayPresenter != null ? overlayPresenter.InformationBanner : null;
        }

        private static TriggerKind ResolveTriggerKind(string triggerName)
        {
            if (string.IsNullOrWhiteSpace(triggerName))
            {
                return TriggerKind.Enter;
            }

            return triggerName.IndexOf("exit", StringComparison.OrdinalIgnoreCase) >= 0
                || triggerName.IndexOf("leave", StringComparison.OrdinalIgnoreCase) >= 0
                || triggerName.IndexOf("out", StringComparison.OrdinalIgnoreCase) >= 0
                || triggerName.Contains("\u51fa")
                || triggerName.Contains("\u79bb")
                    ? TriggerKind.Exit
                    : TriggerKind.Enter;
        }
    }
}

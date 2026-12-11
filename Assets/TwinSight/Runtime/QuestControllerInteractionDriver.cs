using UnityEngine;
using UnityEngine.XR;

namespace TwinSight
{
    // Lets Touch controllers operate the same controls as tracked hands: put the
    // controller tip on a control, then hold the trigger or grip to press or grab it.
    public sealed class QuestControllerInteractionDriver : MonoBehaviour
    {
        public Transform xrOrigin;
        public QuestHandInteractionDriver hands;
        public float reachRadius = .1f;
        public float tipOffset = .06f;

        readonly Collider[] overlap = new Collider[32];
        Side left;
        Side right;

        sealed class Side
        {
            public XRNode node;
            public bool isLeft;
            public InputDevice device;
            public HandInteractionBridge active;
            public bool pressed;
            public Vector3 lastPoint;
            public Transform visual;
        }

        void Start()
        {
            left = CreateSide(XRNode.LeftHand, true, new Color(.1f, .7f, 1f));
            right = CreateSide(XRNode.RightHand, false, new Color(1f, .55f, .08f));
        }

        void Update()
        {
            UpdateSide(left);
            UpdateSide(right);
        }

        void OnDisable()
        {
            if (left != null) Release(left);
            if (right != null) Release(right);
        }

        void UpdateSide(Side side)
        {
            if (!side.device.isValid) side.device = InputDevices.GetDeviceAtXRNode(side.node);

            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            bool isTracked;
            // Tracked hands take priority so one action is never sent twice.
            bool tracked = side.device.isValid
                && !(hands && hands.IsHandTracked(side.isLeft))
                && side.device.TryGetFeatureValue(CommonUsages.isTracked, out isTracked) && isTracked
                && side.device.TryGetFeatureValue(CommonUsages.devicePosition, out position)
                && side.device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);

            if (side.visual.gameObject.activeSelf != tracked) side.visual.gameObject.SetActive(tracked);
            if (!tracked)
            {
                Release(side);
                side.pressed = false;
                return;
            }

            side.visual.position = xrOrigin ? xrOrigin.TransformPoint(position) : position;
            side.visual.rotation = xrOrigin ? xrOrigin.rotation * rotation : rotation;
            side.lastPoint = side.visual.position + side.visual.forward * tipOffset;

            bool trigger, grip;
            side.device.TryGetFeatureValue(CommonUsages.triggerButton, out trigger);
            side.device.TryGetFeatureValue(CommonUsages.gripButton, out grip);
            bool pressed = trigger || grip;

            if (pressed && !side.pressed)
            {
                side.active = HandInteractionBridge.FindNearest(side.lastPoint, reachRadius, overlap, null);
                if (side.active)
                {
                    side.active.BeginHandInteraction(side.lastPoint);
                    side.device.SendHapticImpulse(0, .35f, .05f);
                }
            }
            else if (!pressed) Release(side);
            else if (side.active) side.active.UpdateHandInteraction(side.lastPoint);
            side.pressed = pressed;
        }

        static void Release(Side side)
        {
            if (side.active) side.active.EndHandInteraction(side.lastPoint);
            side.active = null;
        }

        Side CreateSide(XRNode node, bool isLeft, Color color)
        {
            var root = new GameObject(isLeft ? "Left Controller" : "Right Controller").transform;
            AddShape(root, PrimitiveType.Cube, new Vector3(0f, 0f, -.02f), new Vector3(.03f, .03f, .11f), new Color(.12f, .14f, .16f));
            AddShape(root, PrimitiveType.Sphere, new Vector3(0f, 0f, tipOffset), Vector3.one * .02f, color);
            root.gameObject.SetActive(false);
            return new Side { node = node, isLeft = isLeft, visual = root };
        }

        static void AddShape(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
        {
            var shape = GameObject.CreatePrimitive(type);
            var collider = shape.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().material.color = color;
        }
    }
}

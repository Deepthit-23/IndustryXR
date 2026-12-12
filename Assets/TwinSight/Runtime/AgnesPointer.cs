using UnityEngine;
using UnityEngine.UI;

namespace TwinSight
{
    // A bobbing arrow with a label that floats above the part Agnes or the step guide is
    // talking about, so the trainee can find it in the headset. Creates itself on first use.
    public sealed class AgnesPointer : MonoBehaviour
    {
        public float hoverHeight = .16f;
        public float bobAmount = .03f;
        public float showSeconds = 20f;

        static AgnesPointer instance;

        Transform target;
        Transform arrow;
        Transform ring;
        RectTransform labelRoot;
        Text label;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        float hideAt;

        public static AgnesPointer Instance
        {
            get
            {
                if (!instance) instance = new GameObject("Agnes Pointer").AddComponent<AgnesPointer>();
                return instance;
            }
        }

        public Transform Target => target;

        void Awake()
        {
            instance = this;
            block = new MaterialPropertyBlock();
            arrow = Shape(PrimitiveType.Cylinder, "Arrow Shaft", new Vector3(.018f, .045f, .018f), new Vector3(0f, .07f, 0f));
            var head = Shape(PrimitiveType.Cube, "Arrow Head", new Vector3(.055f, .055f, .055f), new Vector3(0f, .012f, 0f));
            head.localRotation = Quaternion.Euler(45f, 0f, 45f);
            head.SetParent(arrow, true);
            ring = Shape(PrimitiveType.Cylinder, "Ring", new Vector3(.12f, .002f, .12f), Vector3.zero);
            renderers = GetComponentsInChildren<Renderer>(true);
            BuildLabel();
            gameObject.SetActive(false);
        }

        Transform Shape(PrimitiveType type, string name, Vector3 scale, Vector3 position)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = scale;
            go.transform.localPosition = position;
            var shapeRenderer = go.GetComponent<Renderer>();
            shapeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shapeRenderer.receiveShadows = false;
            return go.transform;
        }

        void BuildLabel()
        {
            var canvasObject = new GameObject("Pointer Label", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            labelRoot = canvasObject.GetComponent<RectTransform>();
            labelRoot.SetParent(transform, false);
            labelRoot.sizeDelta = new Vector2(420f, 70f);
            labelRoot.localPosition = new Vector3(0f, .16f, 0f);
            labelRoot.localScale = Vector3.one * .0011f;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            // Draw the text at 4x resolution so it stays sharp in the headset.
            canvasObject.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;

            var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
            var backgroundRect = background.GetComponent<RectTransform>();
            backgroundRect.SetParent(labelRoot, false);
            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
            background.GetComponent<Image>().color = new Color(.03f, .05f, .08f, .88f);

            label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(labelRoot, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(12f, 4f);
            label.rectTransform.offsetMax = new Vector2(-12f, -4f);
            label.font = FindLabelFont();
            label.fontSize = 30;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(1f, .86f, .3f);
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = 30;
        }

        static Font FindLabelFont()
        {
            var experience = FindAnyObjectByType<DesktopExperience>();
            if (experience && experience.stateText && experience.stateText.font) return experience.stateText.font;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // Points at target with a short caption. A null target hides the pointer.
        public void PointAt(Transform newTarget, string caption, float seconds = -1f)
        {
            target = newTarget;
            if (!target) { Hide(); return; }
            label.text = caption ?? "";
            labelRoot.gameObject.SetActive(!string.IsNullOrEmpty(caption));
            hideAt = Time.time + (seconds > 0f ? seconds : showSeconds);
            gameObject.SetActive(true);
            LateUpdate();
        }

        public void Hide()
        {
            target = null;
            gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!target || !target.gameObject.activeInHierarchy || Time.time > hideAt) { Hide(); return; }
            Bounds bounds = BoundsOf(target);
            float bob = Mathf.Sin(Time.time * 4f) * bobAmount;
            transform.position = new Vector3(bounds.center.x, bounds.max.y + hoverHeight + bob, bounds.center.z);
            ring.position = new Vector3(bounds.center.x, bounds.max.y + .01f, bounds.center.z);
            ring.localScale = new Vector3(.12f, .002f, .12f) * (1f + .25f * Mathf.Sin(Time.time * 5f));

            var view = Camera.main;
            if (view)
            {
                Vector3 away = labelRoot.position - view.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > .0001f) labelRoot.rotation = Quaternion.LookRotation(away);
            }

            Color color = Color.Lerp(new Color(1f, .62f, .05f), new Color(1f, .92f, .35f), .5f + .5f * Mathf.Sin(Time.time * 6f));
            foreach (var shapeRenderer in renderers)
            {
                if (!shapeRenderer) continue;
                block.Clear();
                block.SetColor("_Color", color);
                block.SetColor("_BaseColor", color);
                block.SetColor("_EmissionColor", color * .6f);
                shapeRenderer.SetPropertyBlock(block);
            }
        }

        static Bounds BoundsOf(Transform root)
        {
            var found = root.GetComponentsInChildren<Renderer>();
            Bounds bounds = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (var part in found)
            {
                if (!part.enabled || (instance && part.transform.IsChildOf(instance.transform))) continue;
                if (!any) { bounds = part.bounds; any = true; }
                else bounds.Encapsulate(part.bounds);
            }
            return bounds;
        }

        // Component ids must match COMPONENTS in server/agnes-proxy/src/index.js.
        public static Transform FindPart(string component, MachineSimulation machine)
        {
            if (!machine || string.IsNullOrEmpty(component)) return null;
            var faults = machine.faults;
            Component found = null;
            switch (component)
            {
                case "motor": found = machine.motorPivot; break;
                case "rollers": found = machine.rollerPivots != null && machine.rollerPivots.Length > 0 ? machine.rollerPivots[0] : null; break;
                case "belt": found = faults ? faults.beltVisual : null; break;
                case "cable": found = !faults ? null : faults.CableConnected ? faults.connectedCable : faults.replacementCable; break;
                case "jammed_sheet": found = faults ? faults.jammedSheetRepair : null; break;
                case "cabinet_door": found = FindAnyObjectByType<CabinetDoor>(); break;
                case "grip_handwheel": found = machine.handwheelPivot; break;
                case "rpm_knob": found = FindAnyObjectByType<RpmControlKnob>(); break;
                case "power_lever": found = FindAnyObjectByType<PowerLever>(); break;
                case "start_stop_button": found = FindAnyObjectByType<PhysicalMachineButton>(); break;
                case "material_selector": found = FindAnyObjectByType<MaterialSelector>(); break;
            }
            return found ? found.transform : null;
        }

        public static string PartLabel(string component)
        {
            switch (component)
            {
                case "motor": return "Motor";
                case "rollers": return "Rollers";
                case "belt": return "Drive belt";
                case "cable": return "Control cable";
                case "jammed_sheet": return "Jammed sheet";
                case "cabinet_door": return "Electrical cabinet";
                case "grip_handwheel": return "Yellow grip wheel";
                case "rpm_knob": return "Speed knob";
                case "power_lever": return "Yellow power lever";
                case "start_stop_button": return "Red START / STOP button";
                case "material_selector": return "Blue MATERIAL button";
                default: return "";
            }
        }
    }
}

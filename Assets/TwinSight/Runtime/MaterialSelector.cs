using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TwinSight
{
    // Physical button that loads the next sheet material. Builds itself below the
    // RPM knob at scene load, so the generated lab scene does not need to be rebuilt.
    public sealed class MaterialSelector : MachineInteractable
    {
        const float PlateDrop = .30f;

        MachineSimulation machine;
        SheetMaterialProfile[] profiles;
        TextMesh label;
        Renderer labelRenderer;
        SheetMaterialProfile shown;
        Vector3 home;
        float releaseAt;
        int lastActivationFrame = -1;

        public override bool IsPokeButton => true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var simulation = FindAnyObjectByType<MachineSimulation>();
            var knob = FindAnyObjectByType<RpmControlKnob>();
            if (!simulation || !knob || FindAnyObjectByType<MaterialSelector>()) return;
            var catalog = Resources.Load<SheetMaterialCatalog>(SheetMaterialCatalog.ResourceName);
            if (!catalog || catalog.profiles == null || catalog.profiles.Length == 0)
            {
                Debug.LogWarning("TwinSight: no sheet material catalog was found, so materials cannot be changed.");
                return;
            }
            Build(simulation, knob.transform.position + Vector3.down * PlateDrop, catalog.profiles);
        }

        static void Build(MachineSimulation simulation, Vector3 position, SheetMaterialProfile[] profiles)
        {
            var root = new GameObject("Material Selector").transform;
            root.position = position;

            // The operator controls face world +X, so the plate sits behind the button.
            var plate = Primitive(PrimitiveType.Cube, "Material Plate", root, new Vector3(-.05f, 0f, 0f), new Vector3(.035f, .24f, .38f), new Color(.14f, .18f, .2f));
            Destroy(plate.GetComponent<Collider>());

            var button = Primitive(PrimitiveType.Cylinder, "Material Button", root, new Vector3(-.01f, -.045f, 0f), new Vector3(.09f, .03f, .09f), new Color(.1f, .42f, .72f));
            button.transform.rotation = Quaternion.Euler(0f, 0f, 90f);

            var textObject = new GameObject("Material Label", typeof(TextMesh));
            textObject.transform.SetParent(root, false);
            textObject.transform.localPosition = new Vector3(-.029f, .065f, 0f);
            textObject.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            var text = textObject.GetComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            textObject.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 80;
            text.characterSize = .0045f;
            text.color = new Color(.25f, 1f, .68f);

            var selector = button.AddComponent<MaterialSelector>();
            selector.machine = simulation;
            selector.profiles = profiles;
            selector.label = text;
            selector.labelRenderer = textObject.GetComponent<Renderer>();
            selector.home = button.transform.localPosition;
            selector.interactionHint = "CLICK · load the next sheet material";

            var bridge = button.AddComponent<HandInteractionBridge>();
            bridge.machine = simulation;
            bridge.target = selector;

            var part = button.AddComponent<SelectablePart>();
            part.partName = "Sheet material selector";
            part.assembly = "Controls";
            part.description = "Loads the next sheet material. Stop the machine first, then set the grip and RPM again for the new material.";
            part.reading = SelectablePart.Reading.Feed;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material.color = color;
            return go;
        }

        public override void PointerDown(MachineSimulation simulation) { Activate(); }
        public override void HandBegin(MachineSimulation simulation, Vector3 worldPoint) { Activate(); }

        void Activate()
        {
            if (lastActivationFrame == Time.frameCount) return;
            lastActivationFrame = Time.frameCount;
            transform.localPosition = home + Vector3.left * .012f;
            releaseAt = Time.time + .16f;
            int current = Array.IndexOf(profiles, machine.loadedMaterial);
            machine.TryChangeMaterial(profiles[(current + 1) % profiles.Length]);
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame && !DesktopExperience.IsTyping) Activate();
            if (releaseAt > 0f && Time.time >= releaseAt)
            {
                transform.localPosition = home;
                releaseAt = 0f;
            }
            // 3D text draws through other objects, so hide it when viewed from behind.
            var view = Camera.main;
            if (view) labelRenderer.enabled = view.transform.position.x > label.transform.position.x;
            if (shown == machine.loadedMaterial) return;
            shown = machine.loadedMaterial;
            label.text = "MATERIAL\n" + (shown ? shown.displayName.ToUpperInvariant() : "NONE");
        }
    }
}

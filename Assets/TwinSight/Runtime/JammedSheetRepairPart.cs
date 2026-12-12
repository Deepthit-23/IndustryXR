using System.Collections;
using UnityEngine;

namespace TwinSight
{
    public sealed class JammedSheetRepairPart : MachineInteractable
    {
        public MachineFaultController faults;
        public Transform alignmentTarget;
        public GameObject alignmentGuide;
        public Vector3 faultOffsetWorld = new Vector3(.16f, .035f, 0f);
        public float faultYawDegrees = 16f;
        public float snapDistance = .24f;
        public float pointerSnapPixels = 110f;
        public float desktopSensitivity = .0045f;
        public float snapDuration = .18f;
        public SnapZoneVisual snapZone;

        bool dragging;
        bool snapping;
        Vector3 handOffset;

        void Awake()
        {
            if (!faults) faults = FindObjectOfType<MachineFaultController>();
        }

        public void ShowJammed(bool visible)
        {
            if (visible && alignmentTarget)
            {
                transform.position = alignmentTarget.position + faultOffsetWorld;
                transform.rotation = alignmentTarget.rotation * Quaternion.AngleAxis(faultYawDegrees, Vector3.up);
            }
            if (alignmentGuide) alignmentGuide.SetActive(visible);
            snapZone?.SetVisible(visible);
            gameObject.SetActive(visible);
            dragging = false;
            if (!visible) snapping = false;
        }

        public override void PointerDown(MachineSimulation machine)
        {
            dragging = !snapping && faults && faults.SheetJammed;
            if (dragging) machine.SetInteractionMessage("Sheet picked up. Drag it onto the green guide and let go.");
        }

        public override void PointerDrag(MachineSimulation machine, Vector2 screenDelta)
        {
            if (!dragging) return;
            var camera = Camera.main;
            if (!camera) return;
            transform.position += (camera.transform.right * screenDelta.x + camera.transform.up * screenDelta.y) * desktopSensitivity;
        }

        public override void PointerUp(MachineSimulation machine)
        {
            if (dragging) TryAlign(machine, true);
            dragging = false;
        }

        public override void HandBegin(MachineSimulation machine, Vector3 worldPoint)
        {
            dragging = faults && faults.SheetJammed;
            handOffset = transform.position - worldPoint;
            if (dragging) machine.SetInteractionMessage("Move the sheet onto the green guide.");
        }

        public override void HandMove(MachineSimulation machine, Vector3 worldPoint)
        {
            if (dragging) transform.position = worldPoint + handOffset;
        }

        public override void HandEnd(MachineSimulation machine, Vector3 worldPoint)
        {
            if (!dragging) return;
            transform.position = worldPoint + handOffset;
            TryAlign(machine, false);
            dragging = false;
        }

        void TryAlign(MachineSimulation machine, bool allowScreenSnap)
        {
            bool close = alignmentTarget && Vector3.Distance(transform.position, alignmentTarget.position) <= snapDistance;
            var camera = Camera.main;
            if (!close && alignmentTarget && allowScreenSnap && camera)
            {
                Vector3 sheetScreen = camera.WorldToScreenPoint(transform.position);
                Vector3 targetScreen = camera.WorldToScreenPoint(alignmentTarget.position);
                close = sheetScreen.z > 0f && targetScreen.z > 0f && Vector2.Distance(sheetScreen, targetScreen) <= pointerSnapPixels;
            }
            if (!close)
            {
                machine.SetInteractionMessage("The sheet is still crooked. Put it closer to the green guide and let go.");
                return;
            }
            if (!faults || !faults.CheckSafeForRepair()) return;
            StartCoroutine(SnapIntoGuide());
        }

        IEnumerator SnapIntoGuide()
        {
            snapping = true;
            dragging = false;
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            float elapsed = 0f;
            while (elapsed < snapDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(.01f, snapDuration)));
                transform.position = Vector3.Lerp(startPosition, alignmentTarget.position, t);
                transform.rotation = Quaternion.Slerp(startRotation, alignmentTarget.rotation, t);
                yield return null;
            }
            transform.position = alignmentTarget.position;
            transform.rotation = alignmentTarget.rotation;
            snapZone?.SetVisible(false);
            faults.RepairSheetJam();
            snapping = false;
        }
    }
}

using System.Collections;
using UnityEngine;

namespace TwinSight
{
    public sealed class BeltRepairPart : MachineInteractable
    {
        public MachineFaultController faults;
        public Transform seatingTarget;
        public float handSnapDistance = .24f;
        public float pointerSnapPixels = 95f;
        public float desktopSensitivity = .0045f;
        public float snapDuration = .2f;
        public SnapZoneVisual snapZone;

        Vector3 handOffset;
        bool snapping;

        public bool IsBeingHandled { get; private set; }

        void Awake()
        {
            if (!faults) faults = FindObjectOfType<MachineFaultController>();
        }

        public void ResetForFault()
        {
            StopAllCoroutines();
            IsBeingHandled = false;
            snapping = false;
            if (seatingTarget)
            {
                transform.position = seatingTarget.position;
                transform.rotation = seatingTarget.rotation;
            }
        }

        public void SetFaultActive(bool active) { snapZone?.SetVisible(active); }

        public override void PointerDown(MachineSimulation machine)
        {
            IsBeingHandled = !snapping && faults && faults.BeltSlipping;
            if (IsBeingHandled)
                machine.SetInteractionMessage("Belt picked up. Move it back onto the two pulleys, then let go.");
            else
                machine.SetInteractionMessage("The belt is fine and does not need moving.");
        }

        public override void PointerDrag(MachineSimulation machine, Vector2 screenDelta)
        {
            if (!IsBeingHandled) return;
            var camera = Camera.main;
            if (!camera) return;
            transform.position += (camera.transform.right * screenDelta.x + camera.transform.up * screenDelta.y) * desktopSensitivity;
        }

        public override void PointerUp(MachineSimulation machine)
        {
            if (IsBeingHandled) TrySeat(machine, true);
            IsBeingHandled = false;
        }

        public override void HandBegin(MachineSimulation machine, Vector3 worldPoint)
        {
            IsBeingHandled = faults && faults.BeltSlipping;
            handOffset = transform.position - worldPoint;
            if (IsBeingHandled)
                machine.SetInteractionMessage("Belt picked up. Put it over both pulleys and let go.");
        }

        public override void HandMove(MachineSimulation machine, Vector3 worldPoint)
        {
            if (IsBeingHandled) transform.position = worldPoint + handOffset;
        }

        public override void HandEnd(MachineSimulation machine, Vector3 worldPoint)
        {
            if (!IsBeingHandled) return;
            transform.position = worldPoint + handOffset;
            TrySeat(machine, false);
            IsBeingHandled = false;
        }

        void TrySeat(MachineSimulation machine, bool allowScreenSnap)
        {
            if (!seatingTarget) return;
            bool close = Vector3.Distance(transform.position, seatingTarget.position) <= handSnapDistance;
            var camera = Camera.main;
            if (!close && allowScreenSnap && camera)
            {
                Vector3 beltScreen = camera.WorldToScreenPoint(transform.position);
                Vector3 targetScreen = camera.WorldToScreenPoint(seatingTarget.position);
                close = beltScreen.z > 0f && targetScreen.z > 0f && Vector2.Distance(beltScreen, targetScreen) <= pointerSnapPixels;
            }

            if (!close)
            {
                machine.SetInteractionMessage("The belt isn't on yet. Put it right over the two pulley grooves and let go.");
                return;
            }
            if (!faults || !faults.CheckSafeForRepair()) return;
            StartCoroutine(SnapOntoPulleys());
        }

        IEnumerator SnapOntoPulleys()
        {
            snapping = true;
            IsBeingHandled = true;
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            float elapsed = 0f;
            while (elapsed < snapDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(.01f, snapDuration)));
                transform.position = Vector3.Lerp(startPosition, seatingTarget.position, t);
                transform.rotation = Quaternion.Slerp(startRotation, seatingTarget.rotation, t);
                yield return null;
            }
            transform.position = seatingTarget.position;
            transform.rotation = seatingTarget.rotation;
            snapZone?.SetVisible(false);
            faults.RepairBeltSlip();
            IsBeingHandled = false;
            snapping = false;
        }
    }
}

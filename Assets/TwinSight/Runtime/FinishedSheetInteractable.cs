using UnityEngine;

namespace TwinSight
{
    public sealed class FinishedSheetInteractable : MachineInteractable
    {
        public float dragSensitivity = .0045f;
        bool moved;
        Rigidbody body;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (!body) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        public override void PointerDown(MachineSimulation machine)
        {
            moved = false;
            Hold();
            machine.SetInteractionMessage("Finished sheet selected. Drag it out of the collection box.");
        }

        public override void PointerDrag(MachineSimulation machine, Vector2 screenDelta)
        {
            if (screenDelta.sqrMagnitude < .01f) return;
            var camera = Camera.main;
            if (!camera) return;
            transform.position += (camera.transform.right * screenDelta.x + camera.transform.up * screenDelta.y) * dragSensitivity;
            moved = true;
            machine.SetInteractionMessage("Removing finished sheet from the collection box.");
        }

        public override void PointerUp(MachineSimulation machine)
        {
            Release(machine);
        }
        public override void HandBegin(MachineSimulation machine, Vector3 worldPoint) { moved = false; Hold(); transform.position = worldPoint; }
        public override void HandMove(MachineSimulation machine, Vector3 worldPoint) { transform.position = worldPoint; moved = true; }
        public override void HandEnd(MachineSimulation machine, Vector3 worldPoint) { transform.position = worldPoint; Release(machine); }

        void Hold()
        {
            if (!body) return;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
            body.useGravity = false;
        }

        void Release(MachineSimulation machine)
        {
            if (!moved) return;
            transform.SetParent(null, true);
            if (body)
            {
                body.isKinematic = false;
                body.useGravity = true;
            }
            machine.SetInteractionMessage("Finished sheet released. Gravity and collisions are active.");
        }
    }
}

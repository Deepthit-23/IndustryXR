using UnityEngine;

namespace TwinSight
{
    // Headset-specific OpenXR/XR Hands code calls this bridge. Core machine
    // interactions remain independent of any one headset package.
    public sealed class HandInteractionBridge : MonoBehaviour
    {
        public MachineSimulation machine;
        public MachineInteractable target;

        void Awake()
        {
            if (!machine) machine = FindObjectOfType<MachineSimulation>();
            if (!target) target = GetComponent<MachineInteractable>();
        }

        // pokeButtons: true finds only poke buttons, false skips them, null finds either.
        public static HandInteractionBridge FindNearest(Vector3 point, float radius, Collider[] buffer, bool? pokeButtons)
        {
            int count = Physics.OverlapSphereNonAlloc(point, radius, buffer, ~0, QueryTriggerInteraction.Collide);
            HandInteractionBridge nearest = null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var bridge = buffer[i].GetComponentInParent<HandInteractionBridge>();
                if (!bridge || !bridge.target) continue;
                if (pokeButtons.HasValue && bridge.target.IsPokeButton != pokeButtons.Value) continue;
                float distance = (buffer[i].ClosestPoint(point) - point).sqrMagnitude;
                if (distance >= nearestDistance) continue;
                nearestDistance = distance;
                nearest = bridge;
            }
            return nearest;
        }

        public void BeginHandInteraction(Vector3 worldPoint) { if (target) target.HandBegin(machine, worldPoint); }
        public void UpdateHandInteraction(Vector3 worldPoint) { if (target) target.HandMove(machine, worldPoint); }
        public void EndHandInteraction(Vector3 worldPoint) { if (target) target.HandEnd(machine, worldPoint); }
    }
}

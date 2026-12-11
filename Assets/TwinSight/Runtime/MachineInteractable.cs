using UnityEngine;

namespace TwinSight
{
    public abstract class MachineInteractable : MonoBehaviour
    {
        [TextArea] public string interactionHint;
        // Poke buttons respond to a fingertip touch in VR; everything else is pinched.
        public virtual bool IsPokeButton => false;
        public virtual void PointerDown(MachineSimulation machine) { }
        public virtual void PointerDrag(MachineSimulation machine, Vector2 screenDelta) { }
        public virtual void PointerUp(MachineSimulation machine) { }
        public virtual void HandBegin(MachineSimulation machine, Vector3 worldPoint) { PointerDown(machine); }
        public virtual void HandMove(MachineSimulation machine, Vector3 worldPoint) { }
        public virtual void HandEnd(MachineSimulation machine, Vector3 worldPoint) { PointerUp(machine); }
    }
}

using UnityEngine;

namespace TwinSight
{
    public sealed class PhysicalMachineButton : MachineInteractable
    {
        public enum ButtonAction { StartStop, Start, Stop }
        public ButtonAction action = ButtonAction.StartStop;
        Vector3 home;
        float releaseAt;
        int lastActivationFrame = -1;
        MachineSimulation boundMachine;

        void Awake()
        {
            home = transform.localPosition;
            boundMachine = GetComponentInParent<MachineSimulation>();
            if (!boundMachine) boundMachine = FindObjectOfType<MachineSimulation>();
        }

        public override bool IsPokeButton => true;

        public override void PointerDown(MachineSimulation machine) { Activate(machine); }
        public override void HandBegin(MachineSimulation machine, Vector3 worldPoint) { Activate(machine); }

        void OnMouseDown()
        {
            if (!boundMachine) boundMachine = FindObjectOfType<MachineSimulation>();
            Activate(boundMachine);
        }

        void Activate(MachineSimulation machine)
        {
            if (!machine || lastActivationFrame == Time.frameCount) return;
            lastActivationFrame = Time.frameCount;
            transform.localPosition = home + Vector3.left * .012f;
            releaseAt = Time.time + .16f;
            if (action == ButtonAction.StartStop) machine.ToggleMachine();
            else if (action == ButtonAction.Start) machine.StartMachine();
            else machine.StopMachine();
        }

        void Update()
        {
            if (releaseAt > 0f && Time.time >= releaseAt)
            {
                transform.localPosition = home;
                releaseAt = 0f;
            }
        }
    }
}

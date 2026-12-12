using UnityEngine;
using UnityEngine.UI;

namespace TwinSight
{
    // Scores each fault scenario from the moment it is triggered until the
    // repaired machine has been run again. Installs itself at scene load, so the
    // generated lab scene does not need to be rebuilt.
    public sealed class TrainingSession : MonoBehaviour
    {
        const string Done = "<color=#73E6BD>[x]</color>  ";
        const string Pending = "<color=#8094A6>[  ]</color>  ";

        public MachineSimulation machine;
        public MachineFaultController faults;
        [Tooltip("Shows, points at and speaks the next step of each exercise.")]
        public bool guideEnabled = true;

        Text headingText, scoreText, stepsText, detailText, guideText;
        string guideStep = "";
        int faultNumber;
        AgnesAssistantController assistant;

        static readonly string[] FaultNames = { "", "control cable disconnection", "sheet jam", "drive belt slip" };

        [System.Serializable]
        sealed class Report
        {
            public string fault;
            public int score;
            public bool passed;
            public int secondsTaken;
            public int targetSeconds;
            public int unsafeRepairAttempts;
            public bool observedSymptomBeforeRepair;
            public int pointsLostForTime;
        }

        public TrainingScore Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var controller = FindAnyObjectByType<MachineFaultController>();
            if (!controller || !controller.machine || FindAnyObjectByType<TrainingSession>()) return;
            var session = new GameObject("Training Session").AddComponent<TrainingSession>();
            session.Initialize(controller, FindAnyObjectByType<DesktopExperience>());
        }

        void Initialize(MachineFaultController controller, DesktopExperience experience)
        {
            faults = controller;
            machine = controller.machine;
            assistant = experience ? experience.assistant : null;
            faults.FaultTriggered += BeginAttempt;
            faults.UnsafeRepairAttempted += RecordUnsafeAttempt;
            faults.FaultRepaired += RecordRepair;
            machine.StartBlockedByFault += ObserveSymptom;
            if (experience && experience.stateText && experience.stateText.canvas)
                BuildPanel(experience.stateText.canvas.rootCanvas.transform, experience.stateText.font);
            Refresh();
        }

        void OnDestroy()
        {
            if (faults)
            {
                faults.FaultTriggered -= BeginAttempt;
                faults.UnsafeRepairAttempted -= RecordUnsafeAttempt;
                faults.FaultRepaired -= RecordRepair;
            }
            if (machine) machine.StartBlockedByFault -= ObserveSymptom;
        }

        void BeginAttempt(int number)
        {
            faultNumber = number;
            Current = new TrainingScore();
            guideStep = "";
            Refresh();
        }

        void ObserveSymptom() { Current?.ObserveSymptom(); }
        void RecordUnsafeAttempt() { Current?.RecordUnsafeAttempt(); }
        void RecordRepair() { Current?.RecordRepair(); }

        void Update()
        {
            if (Current == null || Current.Completed) return;
            if (!Current.Repaired && faults.ActiveFault == MachineFaultController.FaultScenario.None)
            {
                // The instructor cleared the fault, so there is nothing to score.
                Current = null;
                UpdateGuide();
                Refresh();
                return;
            }

            bool slipVisible = faults.BeltSlipping && machine.RunRequested && machine.CurrentRpm > 5f;
            if (faults.SheetJammed || slipVisible) Current.ObserveSymptom();
            Current.Advance(Time.deltaTime, faults.SafeForHands, machine.State == "STRAIGHTENING");
            if (Current.Completed)
            {
                machine.SetInteractionMessage("Fault " + faultNumber + " " + (Current.Passed ? "PASSED" : "NOT PASSED")
                    + " with " + Current.Score + " points. Press an orange FAULT button to try again.");
                if (assistant) assistant.RequestDebrief(BuildReport());
            }
            UpdateGuide();
            Refresh();
        }

        // Works out the next step from the live machine state. The repair hint only appears
        // after the trainee has seen what goes wrong, so they still have to notice the problem.
        string NextStep(out string part)
        {
            part = "";
            if (Current == null || Current.Completed) return "";
            bool moving = machine.RunRequested || machine.CurrentRpm > 1f;
            if (!Current.SymptomObserved)
            {
                if (!machine.MainPowerOn) { part = "power_lever"; return "Open the cabinet and switch the yellow power lever ON."; }
                if (!machine.RunRequested) { part = "start_stop_button"; return "Press the red START button and watch what goes wrong."; }
                return "Watch the machine closely. What looks wrong?";
            }
            if (!Current.Repaired)
            {
                if (moving) { part = "start_stop_button"; return "Something is wrong. Press the red START / STOP button to stop the machine."; }
                if (machine.MainPowerOn) { part = "power_lever"; return "Now switch the yellow power lever OFF so it is safe to touch."; }
                switch (faultNumber)
                {
                    case 1: part = "cable"; return "Plug the loose control cable into the socket in the cabinet.";
                    case 2: part = "jammed_sheet"; return "Drag the crooked sheet onto the green guide.";
                    case 3: part = "belt"; return "Put the drive belt back onto the two pulleys.";
                }
                return "Fix the problem you saw.";
            }
            if (!machine.MainPowerOn) { part = "power_lever"; return "Fixed! Switch the yellow power lever back ON."; }
            if (!machine.RunRequested) { part = "start_stop_button"; return "Press the red START button to test it."; }
            return "Watch it run for a moment to check it works.";
        }

        void UpdateGuide()
        {
            string part = "";
            string step = guideEnabled ? NextStep(out part) : "";
            if (step == guideStep) return;
            guideStep = step;
            if (guideText) guideText.text = step.Length > 0 ? "NEXT:  " + step : "";
            if (step.Length == 0) return;
            Transform target = AgnesPointer.FindPart(part, machine);
            if (target) AgnesPointer.Instance.PointAt(target, AgnesPointer.PartLabel(part), 30f);
            else if (AgnesPointer.Instance.Target) AgnesPointer.Instance.Hide();
            if (assistant && assistant.speechOutput) assistant.speechOutput.Speak(step);
        }

        string BuildReport()
        {
            return JsonUtility.ToJson(new Report
            {
                fault = FaultNames[faultNumber],
                score = Current.Score,
                passed = Current.Passed,
                secondsTaken = Mathf.RoundToInt(Current.ElapsedSeconds),
                targetSeconds = (int)TrainingScore.TargetSeconds,
                unsafeRepairAttempts = Current.UnsafeAttempts,
                observedSymptomBeforeRepair = !Current.RepairedWithoutDiagnosis,
                pointsLostForTime = Current.TimePenalty
            });
        }

        void Refresh()
        {
            if (!headingText) return;
            if (Current == null)
            {
                headingText.text = "TRAINING";
                scoreText.text = "Not started";
                stepsText.text = "Press an orange FAULT button on the grey panel at the left end of the machine to start.";
                detailText.text = "";
                return;
            }

            headingText.text = "TRAINING  ·  FAULT " + faultNumber;
            int seconds = Mathf.FloorToInt(Current.ElapsedSeconds);
            string time = (seconds / 60) + ":" + (seconds % 60).ToString("00");
            scoreText.text = Current.Completed
                ? (Current.Passed ? "<color=#73E6BD>PASSED  " : "<color=#FF8A70>NOT PASSED  ") + Current.Score + "</color>"
                : Current.Score + "  <size=14>/ 100   ·   " + time + "</size>";
            stepsText.text =
                (Current.SymptomObserved ? Done : Pending) + "See what goes wrong\n" +
                (Current.Isolated ? Done : Pending) + "Stop it, power off\n" +
                (Current.Repaired ? Done : Pending) + "Fix the problem\n" +
                (Current.Completed ? Done : Pending) + "Restart and check";

            string detail = Current.Completed ? "Time " + time : "";
            if (Current.UnsafeAttempts > 0) detail = Append(detail, "Touched it while unsafe: " + Current.UnsafeAttempts + " (-" + Current.UnsafeAttempts * TrainingScore.UnsafeAttemptPenalty + ")");
            if (Current.RepairedWithoutDiagnosis) detail = Append(detail, "Fixed before seeing the problem (-" + TrainingScore.UndiagnosedPenalty + ")");
            if (Current.TimePenalty > 0) detail = Append(detail, "Over target time (-" + Current.TimePenalty + ")");
            detailText.text = detail;
        }

        static string Append(string text, string line) { return text.Length == 0 ? line : text + "\n" + line; }

        void BuildPanel(Transform canvas, Font font)
        {
            // Sits directly below the 470-unit Component Inspector on the 1600x900 canvas.
            var panel = Rect("Training Score", canvas, Vector2.one, new Vector2(-24f, -600f), new Vector2(300f, 290f));
            panel.gameObject.AddComponent<Image>().color = new Color(.045f, .067f, .095f, .94f);
            headingText = Label(panel, font, 15, -12f, 22f, new Color(.45f, .78f, .95f));
            scoreText = Label(panel, font, 24, -36f, 34f, new Color(.88f, .92f, .97f));
            stepsText = Label(panel, font, 15, -76f, 80f, new Color(.82f, .88f, .94f));
            detailText = Label(panel, font, 13, -158f, 50f, new Color(1f, .8f, .3f));
            guideText = Label(panel, font, 16, -212f, 70f, new Color(1f, .93f, .55f));
        }

        static RectTransform Rect(string name, Transform parent, Vector2 corner, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        static Text Label(Transform parent, Font font, int size, float top, float height, Color color)
        {
            var label = Rect("Label", parent, new Vector2(0f, 1f), new Vector2(20f, top), new Vector2(264f, height)).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.supportRichText = true;
            label.raycastTarget = false;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }
    }
}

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

        Text headingText, scoreText, stepsText, detailText;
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
                Refresh();
                return;
            }

            bool slipVisible = faults.BeltSlipping && machine.RunRequested && machine.CurrentRpm > 5f;
            if (faults.SheetJammed || slipVisible) Current.ObserveSymptom();
            Current.Advance(Time.deltaTime, faults.SafeForHands, machine.State == "STRAIGHTENING");
            if (Current.Completed)
            {
                machine.SetInteractionMessage("Fault " + faultNumber + " training " + (Current.Passed ? "PASSED" : "NOT PASSED")
                    + " with " + Current.Score + " points. Press a fault button to train again.");
                if (assistant) assistant.RequestDebrief(BuildReport());
            }
            Refresh();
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
                stepsText.text = "Press FAULT 1, 2 or 3 to begin a scored exercise.";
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
                (Current.SymptomObserved ? Done : Pending) + "Run and observe the symptom\n" +
                (Current.Isolated ? Done : Pending) + "Stop and isolate power\n" +
                (Current.Repaired ? Done : Pending) + "Repair the fault\n" +
                (Current.Completed ? Done : Pending) + "Restart and verify";

            string detail = Current.Completed ? "Time " + time : "";
            if (Current.UnsafeAttempts > 0) detail = Append(detail, "Unsafe repair attempts: " + Current.UnsafeAttempts + " (-" + Current.UnsafeAttempts * TrainingScore.UnsafeAttemptPenalty + ")");
            if (Current.RepairedWithoutDiagnosis) detail = Append(detail, "Not diagnosed first (-" + TrainingScore.UndiagnosedPenalty + ")");
            if (Current.TimePenalty > 0) detail = Append(detail, "Over target time (-" + Current.TimePenalty + ")");
            detailText.text = detail;
        }

        static string Append(string text, string line) { return text.Length == 0 ? line : text + "\n" + line; }

        void BuildPanel(Transform canvas, Font font)
        {
            // Sits directly below the 470-unit Component Inspector on the 1600x900 canvas.
            var panel = Rect("Training Score", canvas, Vector2.one, new Vector2(-24f, -600f), new Vector2(300f, 212f));
            panel.gameObject.AddComponent<Image>().color = new Color(.045f, .067f, .095f, .94f);
            headingText = Label(panel, font, 13, -12f, 20f, new Color(.45f, .78f, .95f));
            scoreText = Label(panel, font, 24, -34f, 34f, new Color(.88f, .92f, .97f));
            stepsText = Label(panel, font, 14, -74f, 76f, new Color(.78f, .84f, .9f));
            detailText = Label(panel, font, 12, -152f, 56f, new Color(1f, .8f, .3f));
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

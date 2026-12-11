using System;

namespace TwinSight
{
    // Scoring rules for one fault-recovery attempt. Kept free of Unity types so
    // the rules can be checked without entering Play mode.
    public sealed class TrainingScore
    {
        public const int MaximumScore = 100;
        public const int PassScore = 70;
        public const int UnsafeAttemptPenalty = 20;
        public const int UndiagnosedPenalty = 15;
        public const float TargetSeconds = 120f;
        public const float SecondsPerTimePoint = 10f;
        public const int MaximumTimePenalty = 20;
        public const float VerificationSeconds = 2f;

        float verifiedFor;

        public bool SymptomObserved { get; private set; }
        public bool Isolated { get; private set; }
        public bool Repaired { get; private set; }
        public bool Completed { get; private set; }
        public bool RepairedWithoutDiagnosis { get; private set; }
        public int UnsafeAttempts { get; private set; }
        public float ElapsedSeconds { get; private set; }

        public int TimePenalty => ElapsedSeconds <= TargetSeconds ? 0
            : Math.Min(MaximumTimePenalty, (int)Math.Ceiling((ElapsedSeconds - TargetSeconds) / SecondsPerTimePoint));

        public int Score => Math.Max(0, MaximumScore
            - UnsafeAttempts * UnsafeAttemptPenalty
            - (RepairedWithoutDiagnosis ? UndiagnosedPenalty : 0)
            - TimePenalty);

        public bool Passed => Completed && Score >= PassScore;

        public void ObserveSymptom() { if (!Repaired) SymptomObserved = true; }

        public void RecordUnsafeAttempt() { if (!Repaired) UnsafeAttempts++; }

        public void RecordRepair()
        {
            if (Repaired) return;
            Repaired = true;
            Isolated = true;
            RepairedWithoutDiagnosis = !SymptomObserved;
        }

        // safeForHands: drive stopped and power isolated. runningNormally: the
        // machine is processing material at its requested speed.
        public void Advance(float seconds, bool safeForHands, bool runningNormally)
        {
            if (Completed) return;
            seconds = Math.Max(0f, seconds);
            ElapsedSeconds += seconds;
            // Before the repair this follows the live state, because restoring
            // power makes the machine unsafe again.
            if (!Repaired) Isolated = SymptomObserved && safeForHands;

            verifiedFor = Repaired && runningNormally ? verifiedFor + seconds : 0f;
            if (verifiedFor >= VerificationSeconds) Completed = true;
        }
    }
}

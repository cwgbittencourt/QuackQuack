using System;

namespace QuackQuack.Core.Run
{
    public enum RunPhase { Preparing, Playing, Paused, ChoosingUpgrade, Boss, Won, Lost, Abandoned, Results }

    public sealed class RunState
    {
        public int Seed { get; }
        public RunPhase Phase { get; private set; } = RunPhase.Preparing;
        public RunPhase? Outcome { get; private set; }
        public double ElapsedSeconds { get; private set; }
        public bool IsSimulating => Phase == RunPhase.Playing || Phase == RunPhase.Boss;
        public RunPhase ResumePhase { get; private set; } = RunPhase.Playing;
        private int mutationGuards;
        private bool restoredOfferPending;
        public bool IsRestorePreparing { get; private set; }
        public bool TryResume()
        {
            CheckMutation();
            if(IsRestorePreparing || Outcome.HasValue)return false;
            if(Phase==RunPhase.Paused && restoredOfferPending)
            {
                restoredOfferPending=false; Phase=RunPhase.ChoosingUpgrade; Changed?.Invoke(Phase); return true;
            }
            return (Phase == RunPhase.Paused || Phase == RunPhase.ChoosingUpgrade) && TryTransition(ResumePhase);
        }
        public event Action<RunPhase> Changed;
        public event Action<RunPhase> Ended;
        public event Action ResultsReady;

        public RunState(int seed) { Seed = seed; }

        // Only the registry may publish this staged state after all participants validate.
        public static RunState CreateRestorePaused(RunSessionSnapshot source)
        {
            if(source==null)throw new ArgumentNullException(nameof(source));
            if(!Enum.IsDefined(typeof(RunPhase),source.SourcePhase)||source.SourcePhase==RunPhase.Preparing ||
                (source.ResumePhase!=RunPhase.Playing&&source.ResumePhase!=RunPhase.Boss) ||
                double.IsNaN(source.ElapsedSeconds)||double.IsInfinity(source.ElapsedSeconds)||source.ElapsedSeconds<0 ||
                source.World==null||source.Result==null)throw new ArgumentException("Invalid prepared run state.",nameof(source));
            return new RunState(source.World.Seed) { Phase=RunPhase.Paused,
                ResumePhase=source.SourcePhase==RunPhase.Boss?RunPhase.Boss:source.ResumePhase,
                ElapsedSeconds=source.ElapsedSeconds, Outcome=source.Result.Outcome,
                IsRestorePreparing=true,restoredOfferPending=source.SourcePhase==RunPhase.ChoosingUpgrade ||
                    (source.Progression?.OpenOffer!=null && !source.Progression.OpenOffer.IsClosed) };
        }

        public void CompleteRestorePreparation() { CheckMutation(); IsRestorePreparing=false; }
        public IDisposable PreventMutation() { mutationGuards++;return new MutationGuard(this); }
        private void CheckMutation(){if(mutationGuards!=0)throw new InvalidOperationException("Snapshot callbacks cannot mutate the run clock or phase.");}
        private sealed class MutationGuard : IDisposable
        {
            private RunState owner;
            public MutationGuard(RunState owner){this.owner=owner;}
            public void Dispose(){if(owner==null)return;owner.mutationGuards--;owner=null;}
        }

        public bool TryTransition(RunPhase next)
        {
            CheckMutation();
            if(IsRestorePreparing)return false;
            bool valid;
            switch (Phase)
            {
                case RunPhase.Preparing: valid = next == RunPhase.Playing; break;
                case RunPhase.Playing:
                    valid = next == RunPhase.Paused || next == RunPhase.ChoosingUpgrade || next == RunPhase.Boss || next == RunPhase.Lost || next == RunPhase.Abandoned;
                    break;
                case RunPhase.Paused:
                case RunPhase.ChoosingUpgrade: valid = next == ResumePhase || next == RunPhase.Abandoned; break;
                case RunPhase.Boss: valid = next == RunPhase.Paused || next == RunPhase.ChoosingUpgrade || next == RunPhase.Won || next == RunPhase.Lost || next == RunPhase.Abandoned; break;
                case RunPhase.Won:
                case RunPhase.Lost:
                case RunPhase.Abandoned: valid = next == RunPhase.Results; break;
                default: valid = false; break;
            }
            if (!valid) return false;
            if (IsSimulating && (next == RunPhase.Paused || next == RunPhase.ChoosingUpgrade)) ResumePhase = Phase;
            Phase = next;
            if (next == RunPhase.Won || next == RunPhase.Lost || next == RunPhase.Abandoned)
            {
                Outcome = next;
                Ended?.Invoke(next);
            }
            Changed?.Invoke(next);
            if (next == RunPhase.Results) ResultsReady?.Invoke();
            return true;
        }

        public void Advance(double seconds)
        {
            CheckMutation();
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (IsSimulating) ElapsedSeconds += seconds;
        }
    }
}

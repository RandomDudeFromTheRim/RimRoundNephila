using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Nephila
{
    public class JobDriver_NephilaMilkSelf : JobDriver
    {
        protected float WorkTotal
        {
            get
            {
                return 600f;
            }
        }
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }
        protected override IEnumerable<Toil> MakeNewToils()
        {
            if (!job.targetA.IsValid)
                job.targetA = pawn;

            Toil wait = new Toil();
            wait.tickAction = delegate ()
            {
                Pawn actor = wait.actor;
                CompNephilaMilkableHumanoid comp = actor?.TryGetComp<CompNephilaMilkableHumanoid>();
                if (comp == null || !comp.ActiveAndCanBeMilked)
                {
                    actor?.jobs?.EndCurrentJob(JobCondition.Incompletable, true);
                    return;
                }
                this.gatherProgress += actor.GetStatValue(StatDefOf.AnimalGatherSpeed, true);
                if (this.gatherProgress >= this.WorkTotal)
                {
                    comp.GatherMilkSelf();
                    actor.jobs.EndCurrentJob(JobCondition.Succeeded, true);
                }
            };
            wait.AddEndCondition(delegate
            {
                Pawn actor = wait.actor;
                CompNephilaMilkableHumanoid comp = actor?.TryGetComp<CompNephilaMilkableHumanoid>();
                return (comp == null || !comp.ActiveAndCanBeMilked) ? JobCondition.Incompletable : JobCondition.Ongoing;
            });
            wait.defaultCompleteMode = ToilCompleteMode.Never;
            wait.WithProgressBar(TargetIndex.A, () => this.gatherProgress / this.WorkTotal, false, -0.5f);
            yield return wait;
            yield break;
        }
        private float gatherProgress;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref gatherProgress, "gatherProgress");
        }
    }
}

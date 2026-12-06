using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Nephila
{
    public class JobDriver_MilkHumanoid : JobDriver
    {
        protected float WorkTotal
        {
            get
            {
                return 400f;
            }
        }
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.GetTarget(TargetIndex.A), job, 1, -1, null, errorOnFailed);
        }
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOnDowned(TargetIndex.A);
            this.FailOnNotCasualInterruptible(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            Toil wait = new Toil();
            wait.initAction = delegate ()
            {
                Pawn actor = wait.actor;
                Pawn pawn = (Pawn)wait.actor.CurJob.GetTarget(TargetIndex.A).Thing;
                actor.pather.StopDead();
                PawnUtility.ForceWait(pawn, 15000, null, true);
            };
            wait.tickAction = delegate ()
            {
                Pawn actor = wait.actor;
                actor.skills.Learn(SkillDefOf.Social, 0.142999992f, false);
                this.gatherProgress += actor.GetStatValue(StatDefOf.AnimalGatherSpeed, true);
                bool flag = this.gatherProgress >= this.WorkTotal;
                if (flag)
                {
                    Pawn thing = job.GetTarget(TargetIndex.A).Pawn;
                    thing?.TryGetComp<CompNephilaMilkableHumanoid>()?.GatherMilk(this.pawn);
                    actor.jobs.EndCurrentJob(JobCondition.Succeeded, true);
                }
            };
            wait.AddFinishAction(delegate
            {
                Pawn target = job.GetTarget(TargetIndex.A).Pawn;
                if (target?.jobs?.curJob?.def == JobDefOf.Wait_MaintainPosture)
                    target.jobs.EndCurrentJob(JobCondition.InterruptForced, true);
            });
            wait.FailOnDespawnedOrNull(TargetIndex.A);
            wait.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            wait.AddEndCondition(delegate
            {
                Pawn thing = job.GetTarget(TargetIndex.A).Pawn;
                CompNephilaMilkableHumanoid comp = thing?.TryGetComp<CompNephilaMilkableHumanoid>();
                bool flag = comp == null || !comp.ActiveAndCanBeMilked;
                JobCondition result;
                if (flag)
                {
                    result = JobCondition.Incompletable;
                }
                else
                {
                    result = JobCondition.Ongoing;
                }
                return result;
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

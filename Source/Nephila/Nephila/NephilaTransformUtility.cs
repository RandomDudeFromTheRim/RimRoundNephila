using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Nephila
{
    /// <summary>
    /// Turns a pawn into another kind - a woman into a Nephila, a Nephila into the next
    /// caste. The nanites rebuild the body, so this makes a new pawn of the new race, while
    /// preserving the person: name, age, skills/passions, traits (without duplicating random
    /// ones), backstory, looks, ideoligion, incoming &amp; outgoing relations, policies, bed,
    /// implants/bionics, psylink/abilities, faction/guest status, and weight.
    /// </summary>
    public static class NephilaTransformUtility
    {
        public static Pawn Transform(
            Pawn old,
            PawnKindDef kind,
            RoyalTitleDef title,
            string letterLabelKey,
            string letterTextKey,
            Faction overrideFaction = null)
        {
            if (old == null || kind == null || !old.Spawned)
                return null;
            Map map = old.Map;
            IntVec3 cell = old.Position;
            Faction faction = overrideFaction ?? old.Faction;
            bool wasSelected = Find.Selector.IsSelected(old);
            bool humanlike = kind.RaceProps.Humanlike;
            Building_Bed ownedBed = old.ownership?.OwnedBed;

            var request = new PawnGenerationRequest(
                kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                canGeneratePawnRelations: false, mustBeCapableOfViolence: false, colonistRelationChanceFactor: 0f,
                allowGay: true, allowPregnant: false, allowFood: false, allowAddictions: false,
                fixedBiologicalAge: old.ageTracker.AgeBiologicalYearsFloat,
                fixedChronologicalAge: old.ageTracker.AgeChronologicalYearsFloat,
                fixedGender: old.gender, forceNoGear: true);
            if (humanlike && ModsConfig.BiotechActive)
                request.ForcedXenotype = XenotypeDefOf.Baseliner;
            Pawn fresh = PawnGenerator.GeneratePawn(request);

            if (humanlike)
                CarryOverPerson(old, fresh);
            fresh.Name = old.Name;

            // Release any pawns or things held inside hediffs (e.g. RRVore) and drop carried items & gear.
            ReleaseHeldHediffContainers(old);
            old.carryTracker?.TryDropCarriedThing(cell, ThingPlaceMode.Near, out _);
            old.inventory?.DropAllNearPawn(cell);
            old.equipment?.DropAllEquipment(cell, forbid: false);
            old.apparel?.DropAll(cell, forbid: false);

            float kilos = KilosOf(old);

            MoveRelations(old, fresh);
            if (overrideFaction == null)
            {
                if (old.IsPrisonerOfColony)
                    fresh.guest?.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
                else if (old.IsSlaveOfColony)
                    fresh.guest?.SetGuestStatus(Faction.OfPlayer, GuestStatus.Slave);
            }

            old.Destroy(DestroyMode.Vanish);
            GenSpawn.Spawn(fresh, cell, map, WipeMode.Vanish);

            if (humanlike && ownedBed != null && !ownedBed.Destroyed && fresh.Faction == Faction.OfPlayer)
                fresh.ownership?.ClaimBedIfNonMedical(ownedBed);

            if (kilos > 0f)
            {
                if (fresh.TryGetComp<CompNephilaMass>() is CompNephilaMass mass)
                    mass.SetFlesh(kilos);
                else if (fresh.TryGetComp<RimRound.Comps.FullnessAndDietStats_ThingComp>() != null)
                    RimRound.Utilities.HediffUtility.SetHediffSeverity(RimRound.Defs.HediffDefOf.RimRound_Weight, fresh,
                        RimRound.Utilities.HediffUtility.KilosToSeverityWithBaseWeight(kilos));
            }

            if (title != null && ModsConfig.RoyaltyActive && fresh.royalty != null && NephilaUtility.NephilaFaction is Faction nephila)
                fresh.royalty.SetTitle(nephila, title, grantRewards: true, rewardsOnlyForNewestTitle: false, sendLetter: false);

            if (wasSelected)
                Find.Selector.Select(fresh, playSound: false);
            if (letterLabelKey != null && fresh.Faction == Faction.OfPlayer)
                Find.LetterStack.ReceiveLetter(
                    letterLabelKey.Translate(fresh.LabelShort),
                    letterTextKey.Translate(fresh.Name?.ToStringFull ?? fresh.LabelShort),
                    LetterDefOf.PositiveEvent, new LookTargets(fresh));
            return fresh;
        }

        static void ReleaseHeldHediffContainers(Pawn old)
        {
            List<Hediff> hediffs = old?.health?.hediffSet?.hediffs;
            if (hediffs == null)
                return;
            for (int i = hediffs.Count - 1; i >= 0; i--)
            {
                if (hediffs[i] is IThingHolder)
                    old.health.RemoveHediff(hediffs[i]);
            }
        }

        static float KilosOf(Pawn p)
        {
            if (p.TryGetComp<CompNephilaMass>() is CompNephilaMass mass)
                return mass.Kilos;
            if (RimRound.Utilities.HediffUtility.WeightHediff(p) is Hediff weight)
                return RimRound.Utilities.HediffUtility.SeverityToKilosWithBaseWeight(weight.Severity);
            return 0f;
        }

        static void CarryOverPerson(Pawn old, Pawn fresh)
        {
            if (old.story != null && fresh.story != null)
            {
                fresh.story.Childhood = old.story.Childhood;
                fresh.story.Adulthood = old.story.Adulthood;
                fresh.story.HairColor = old.story.HairColor;
                fresh.story.hairDef = old.story.hairDef;
                fresh.story.SkinColorBase = old.story.SkinColorBase;
                fresh.story.favoriteColor = old.story.favoriteColor;

                if (old.story.traits != null && fresh.story.traits != null)
                {
                    // Clear randomly rolled non-gene traits on the fresh body before transferring old traits.
                    foreach (Trait generated in fresh.story.traits.allTraits.ToList())
                    {
                        if (generated.sourceGene == null)
                            fresh.story.traits.RemoveTrait(generated, true);
                    }

                    foreach (Trait trait in old.story.traits.allTraits.ToList())
                    {
                        if (trait.sourceGene != null || fresh.story.traits.HasTrait(trait.def))
                            continue;
                        if (fresh.story.traits.allTraits.Any(t => t.def.ConflictsWith(trait) || trait.def.ConflictsWith(t)))
                            continue;
                        fresh.story.traits.GainTrait(new Trait(trait.def, trait.Degree, forced: trait.ScenForced));
                    }
                }
            }

            if (old.skills != null && fresh.skills != null)
                foreach (SkillRecord skill in old.skills.skills)
                {
                    SkillRecord to = fresh.skills.GetSkill(skill.def);
                    if (to == null)
                        continue;
                    to.Level = skill.Level;
                    to.xpSinceLastLevel = skill.xpSinceLastLevel;
                    to.passion = skill.passion;
                }

            if (ModsConfig.IdeologyActive && old.Ideo != null && fresh.ideo != null)
                fresh.ideo.SetIdeo(old.Ideo);

            if (old.workSettings != null && fresh.workSettings != null && old.workSettings.EverWork)
            {
                fresh.workSettings.EnableAndInitialize();
                foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                    if (!fresh.WorkTypeIsDisabled(work))
                        fresh.workSettings.SetPriority(work, old.workSettings.GetPriority(work));
            }

            if (old.playerSettings != null && fresh.playerSettings != null)
            {
                fresh.playerSettings.medCare = old.playerSettings.medCare;
                fresh.playerSettings.AreaRestrictionInPawnCurrentMap = old.playerSettings.AreaRestrictionInPawnCurrentMap;
                fresh.playerSettings.hostilityResponse = old.playerSettings.hostilityResponse;
            }

            if (old.outfits != null && fresh.outfits != null)
                fresh.outfits.CurrentApparelPolicy = old.outfits.CurrentApparelPolicy;
            if (old.foodRestriction != null && fresh.foodRestriction != null)
                fresh.foodRestriction.CurrentFoodPolicy = old.foodRestriction.CurrentFoodPolicy;
            if (old.drugs != null && fresh.drugs != null)
                fresh.drugs.CurrentPolicy = old.drugs.CurrentPolicy;
            if (old.reading != null && fresh.reading != null)
                fresh.reading.CurrentPolicy = old.reading.CurrentPolicy;

            CarryOverImplantsAndPsycasts(old, fresh);
        }

        static void CarryOverImplantsAndPsycasts(Pawn old, Pawn fresh)
        {
            if (old.health?.hediffSet == null || fresh.health?.hediffSet == null)
                return;

            // Preserve psylink level, bionics/implants, and Broodmother heart implant.
            foreach (Hediff h in old.health.hediffSet.hediffs.ToList())
            {
                if (h == null || h.def == null)
                    continue;

                if (h is Hediff_Psylink oldLink && ModsConfig.RoyaltyActive)
                {
                    Hediff_Psylink newLink = fresh.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.PsychicAmplifier) as Hediff_Psylink;
                    if (newLink == null)
                    {
                        BodyPartRecord brain = fresh.health.hediffSet.GetBrain();
                        newLink = (Hediff_Psylink)HediffMaker.MakeHediff(HediffDefOf.PsychicAmplifier, fresh, brain);
                        fresh.health.AddHediff(newLink, brain);
                    }
                    if (newLink.level < oldLink.level)
                        newLink.ChangeLevel(oldLink.level - newLink.level, sendLetter: false);
                    continue;
                }

                if (h is Hediff_Implant || h is Hediff_AddedPart)
                {
                    if (fresh.health.hediffSet.HasHediff(h.def))
                        continue;
                    BodyPartRecord targetPart = FindMatchingPart(fresh, h.Part);
                    if (h.Part != null && targetPart == null)
                        continue;
                    Hediff copy = HediffMaker.MakeHediff(h.def, fresh, targetPart);
                    copy.Severity = h.Severity;
                    fresh.health.AddHediff(copy, targetPart);
                }
            }

            if (old.abilities?.abilities != null && fresh.abilities != null)
            {
                foreach (Ability ability in old.abilities.abilities)
                {
                    if (ability?.def != null && fresh.abilities.GetAbility(ability.def) == null)
                        fresh.abilities.GainAbility(ability.def);
                }
            }
        }

        static BodyPartRecord FindMatchingPart(Pawn fresh, BodyPartRecord oldPart)
        {
            if (oldPart == null)
                return null;
            List<BodyPartRecord> candidates = fresh.health.hediffSet.GetNotMissingParts()
                .Where(p => p.def == oldPart.def)
                .ToList();
            if (candidates.Count == 0)
                return null;
            return candidates.FirstOrDefault(p => p.customLabel == oldPart.customLabel) ?? candidates[0];
        }

        static void MoveRelations(Pawn old, Pawn fresh)
        {
            if (old.relations == null || fresh.relations == null)
                return;

            foreach (DirectPawnRelation relation in old.relations.DirectRelations.ToList())
            {
                if (relation.otherPawn == null || relation.otherPawn == fresh)
                    continue;
                old.relations.RemoveDirectRelation(relation);
                if (!fresh.relations.DirectRelationExists(relation.def, relation.otherPawn))
                    fresh.relations.AddDirectRelation(relation.def, relation.otherPawn);
            }

            // Also re-point incoming relations held by other pawns pointing at old -> fresh.
            foreach (Pawn other in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (other == null || other == old || other == fresh || other.relations == null)
                    continue;
                List<DirectPawnRelation> rels = other.relations.DirectRelations;
                for (int i = rels.Count - 1; i >= 0; i--)
                {
                    DirectPawnRelation rel = rels[i];
                    if (rel.otherPawn != old)
                        continue;
                    PawnRelationDef def = rel.def;
                    other.relations.RemoveDirectRelation(rel);
                    if (!other.relations.DirectRelationExists(def, fresh))
                        other.relations.AddDirectRelation(def, fresh);
                }
            }
        }
    }
}

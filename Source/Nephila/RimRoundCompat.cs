using System.Collections.Generic;
using System.Reflection;
using RimRound.Comps;
using RimRound.Hediffs;
using RimRound.Utilities;
using RimWorld;
using UnityEngine;
using Verse;

namespace Nephila
{
    /// <summary>
    /// Tells RimRound how to draw the races it should draw, and wires Gluttonium radiation
    /// into Nephila's own mass/gel system (<see cref="CompNephilaMass"/>).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class RimRoundCompat
    {
        static readonly string[] HumanlikeRaces = { "NephilaHumanEquiv" };

        static RimRoundCompat()
        {
            RegisterGluttoniumSupport();

            var table = RacialBodyTypeInfoUtility.raceToProperDictDictionary;
            FieldInfo field = typeof(RacialBodyTypeInfoUtility).GetField("defaultSet", BindingFlags.NonPublic | BindingFlags.Static);
            if (!(field?.GetValue(null) is Dictionary<Gender, Dictionary<BodyArchetype, Dictionary<BodyTypeDef, BodyTypeInfo>>> defaultSet))
            {
                Log.Warning("[RimRound: Nephila] Couldn't find RimRound's default body set; human-equivalent Nephila pawns won't get RimRound bodies.");
                return;
            }
            foreach (string race in HumanlikeRaces)
                if (!table.ContainsKey(race) && DefDatabase<ThingDef>.GetNamedSilentFail(race) != null)
                    table.Add(race, new Dictionary<Gender, Dictionary<BodyArchetype, Dictionary<BodyTypeDef, BodyTypeInfo>>>(defaultSet));
        }

        static void RegisterGluttoniumSupport()
        {
            Hediff_GluttoniumExposure.CustomWeightSupportCheckers.Add(
                pawn => pawn != null && pawn.TryGetComp<CompNephilaMass>() != null);

            Hediff_GluttoniumExposure.CustomWeightHandlers.Add(HandleNephilaGluttonium);
        }

        static bool HandleNephilaGluttonium(Pawn pawn, float kilosToAdd, float severity)
        {
            CompNephilaMass mass = pawn?.TryGetComp<CompNephilaMass>();
            if (mass == null)
                return false;

            float scale = Mathf.Max(1f, mass.SettledKilos / 100f) * Mathf.Max(0.1f, GlobalSettings.weightGainMultiplier.threshold);
            mass.AddFlesh(kilosToAdd * scale);

            // Gluttonium also stimulates gel/clutch production slightly while exposed.
            CompNephilaMilkableHumanoid clutch = pawn.TryGetComp<CompNephilaMilkableHumanoid>();
            if (clutch != null && clutch.Active && !clutch.CanBeMilked && pawn.needs?.food?.Starving != true)
            {
                clutch.milkProgress = Mathf.Min(clutch.MilkProps.ticksUntilMilking, clutch.milkProgress + Mathf.RoundToInt(125f * severity));
            }

            return true;
        }
    }
}

using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Tunnel_Raids
{
    internal static class WorldDominationRaidCompatibility
    {
        private const string PackageId = "TSA.WorldDominationExperimental";
        private const string UtilityTypeName = "TSA_WorldDomination.WdRaidParmsUtility";
        private const string MethodName = "EnsureFactionCompatibleRaidParms";
        private const string Target = UtilityTypeName + "." + MethodName + "(IncidentParms, PawnsArrivalModeDef)";

        private sealed class Marker { }

        private static readonly ConditionalWeakTable<IncidentParms, Marker> podRaids = new ConditionalWeakTable<IncidentParms, Marker>();

        internal static void Patch(Harmony harmony)
        {
            ModContentPack pack = LoadedModManager.RunningMods.FirstOrDefault(
                mod => string.Equals(mod.PackageIdPlayerFacing, PackageId, StringComparison.OrdinalIgnoreCase));
            if (pack == null)
            {
                return;
            }

            try
            {
                Type utility = pack.assemblies.loadedAssemblies
                    .Select(assembly => assembly.GetType(UtilityTypeName))
                    .FirstOrDefault(type => type != null);
                MethodInfo target = utility?.GetMethod(MethodName,
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.ExactBinding,
                    binder: null, types: new[] { typeof(IncidentParms), typeof(PawnsArrivalModeDef) }, modifiers: null);
                if (target == null || target.ReturnType != typeof(void) || target.ContainsGenericParameters)
                {
                    WarnUnavailable("Could not find the expected static void overload in the active mod's assemblies.");
                    return;
                }

                harmony.Patch(target, prefix: new HarmonyMethod(typeof(WorldDominationRaidCompatibility), nameof(MarkPodPreference)));
            }
            catch (Exception exception)
            {
                WarnUnavailable($"{exception.GetType().Name}: {exception.Message}");
            }
        }

        internal static bool SuppressesTunnelArrival(IncidentParms parms)
        {
            return parms != null && podRaids.TryGetValue(parms, out _);
        }

        private static void MarkPodPreference(IncidentParms __0, PawnsArrivalModeDef __1)
        {
            if (__0 == null)
            {
                return;
            }

            PawnsArrivalModeDef preference = __1 ?? __0.raidArrivalMode;
            if (preference != null && (preference == PawnsArrivalModeDefOf.CenterDrop || preference == PawnsArrivalModeDefOf.EdgeDrop))
            {
                // A walk-in retry reuses these incident parameters even after the pod preference is cleared.
                podRaids.GetValue(__0, static _ => new Marker());
            }
        }

        private static void WarnUnavailable(string reason)
        {
            Logger.WarningOnce(Target, $"Could not install World Domination compatibility hook on {Target}. {reason}");
        }
    }
}

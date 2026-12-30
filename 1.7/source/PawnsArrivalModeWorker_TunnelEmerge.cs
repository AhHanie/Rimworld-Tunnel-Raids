using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Tunnel_Raids
{
    public class PawnsArrivalModeWorker_TunnelEmerge : PawnsArrivalModeWorker
    {
        private const int PawnsPerTunnel = 5;

        private bool IsMechMode => def == TR_PawnsArrivalModeDefOf.TR_MechTunnelEmerge;

        public override bool CanUseWith(IncidentParms parms)
        {
            if (WorldDominationRaidCompatibility.SuppressesTunnelArrival(parms) || !base.CanUseWith(parms))
            {
                return false;
            }
            Faction faction = parms.faction;
            if (IsMechMode)
            {
                return ModsConfig.BiotechActive
                    && ModSettings.enableMechanoidTunnelRaids
                    && faction != null
                    && faction.def == FactionDefOf.Mechanoid
                    && faction.HostileTo(Faction.OfPlayer);
            }
            return faction == null || (faction.def.humanlikeFaction && faction.HostileTo(Faction.OfPlayer) && TunnelRaidEligibility.IsFactionAllowed(faction));
        }

        public override bool CanUseOnMap(Map map)
        {
            return map.IsPlayerHome && base.CanUseOnMap(map);
        }

        public override bool TryResolveRaidSpawnCenter(IncidentParms parms)
        {
            if (!IsMechMode && !TunnelRaidEligibility.IsFactionAllowed(parms.faction))
            {
                Logger.Warning("Faction " + parms.faction.def.defName + " is not allowed to use tunnels, falling back to EdgeWalkIn");
                parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
                return parms.raidArrivalMode.Worker.TryResolveRaidSpawnCenter(parms);
            }
            Map map = (Map)parms.target;
            if (TunnelSiteFinder.IsValidSpawnCenter(map, parms.spawnCenter) || TunnelSiteFinder.TryFindRoot(map, parms, out parms.spawnCenter))
            {
                parms.spawnRotation = Rot4.Random;
                return true;
            }
            Logger.Warning("No tunnel site found, falling back to EdgeWalkIn");
            return ResolveEdgeWalkIn(parms);
        }

        private static bool ResolveEdgeWalkIn(IncidentParms parms)
        {
            parms.spawnCenter = IntVec3.Invalid;
            parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            return parms.raidArrivalMode.Worker.TryResolveRaidSpawnCenter(parms);
        }

        public override void Arrive(List<Pawn> pawns, IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!TunnelSiteFinder.IsValidSpawnCenter(map, parms.spawnCenter) && !TunnelSiteFinder.TryFindRoot(map, parms, out parms.spawnCenter))
            {
                Logger.Warning("Tunnel site became invalid, arriving via EdgeWalkIn");
                if (!ResolveEdgeWalkIn(parms))
                {
                    Logger.Error("No arrival cell found for tunnel raiders");
                    return;
                }
                parms.raidArrivalMode.Worker.Arrive(pawns, parms);
                return;
            }
            int wanted = Mathf.Clamp((pawns.Count + PawnsPerTunnel - 1) / PawnsPerTunnel, 1, TunnelSiteFinder.MaxTunnels);
            List<IntVec3> cells = TunnelSiteFinder.ChooseCells(map, parms.spawnCenter, wanted);
            int count = cells.Count;
            TunnelRaidSpawner[] spawners = new TunnelRaidSpawner[count];
            for (int i = 0; i < count; i++)
            {
                TunnelRaidSpawner spawner = (TunnelRaidSpawner)ThingMaker.MakeThing(TR_ThingDefOf.TR_TunnelRaidSpawner);
                GenSpawn.Spawn(spawner, cells[i], map);
                spawners[i] = spawner;
            }
            for (int i = 0; i < pawns.Count; i++)
            {
                spawners[i % count].TryAddPawn(pawns[i]);
            }
        }
    }
}

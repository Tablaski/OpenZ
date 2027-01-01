using System;
using System.Linq;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        int[] skirmishAlliances;
        SkirmishRules skirmishRules;
        internal SkirmishRules RequestedSkirmishRules { get; private set; }
        DuelRules skirmishProduction;
        readonly double[] alliancePower = new double[8], allianceFlags = new double[8], skirmishTerritory = new double[8], skirmishFort = new double[8];
        internal bool HasSkirmishProduction => skirmishProduction != null;
        internal bool HasIndividualDefeatSequence { get; private set; }
        internal bool SkirmishAllForOne => SkirmishHasTeams && skirmishRules?.AllForOne == true && !skirmishRules.FreeForAll;
        internal bool SkirmishHasTeams { get; private set; }
        internal int SkirmishPlayerCount { get; private set; }
        internal int LargeMatchReviewStride { get; set; } = 1;

        internal void ConfigureSkirmishRules(SkirmishRules rules, int[] closed, bool replica = false, bool officialMap = false,
            string[] portfolioStartingVehicles = null, bool preservePortfolioFortTurrets = false)
        {
            rules = rules.Copy();
            skirmishRules = rules;
            MoveSpeed1996 = !rules.DisableMoveSpeed1996;
            GhillieEnabled = rules.SniperGhillie;
            ApplyFortDefense(rules.OpenZFortDefense);
            HowitzerUnprecision = rules.HowitzerUnprecision;
            ReplaceFortTurrets = rules.ReplaceFortTurrets;
            NoFortMissiles = rules.NoFortMissiles;
            FortMissileNerf1996 = rules.FortMissileNerf1996;
            RequestedSkirmishRules = officialMap ? rules.Copy() : rules;
            if (replica) OpeningPlanResult = "Replica";
            else if (rules.PlayerBalancingEnabled && closed.Length != 0) OpeningPlanResult = "ClosedSeats";
            bool applyPerPlayer = !officialMap;
            if (!applyPerPlayer)
            {
                for (int seat = 0; seat < rules.BuildPercent.Length; seat++) rules.BuildPercent[seat] = 100;
                Array.Clear(rules.Extras, 0, rules.Extras.Length);
                Array.Clear(rules.AiIdleSeconds, 0, rules.AiIdleSeconds.Length);
                Array.Clear(rules.AiFactoryCapture, 0, rules.AiFactoryCapture.Length);
            }
            SkirmishPlayerCount = skirmishAlliances.Length - closed.Length;
            // Deterministic across machines. Zod applies this only after the opening
            // and returns to the full tactical cadence during a home emergency.
            LargeMatchReviewStride = 1;
            HasIndividualDefeatSequence = SkirmishPlayerCount >= 3;
            SkirmishHasTeams = Enumerable.Range(0, skirmishAlliances.Length).Where(seat => !closed.Contains(seat))
                .GroupBy(seat => skirmishAlliances[seat]).Any(alliance => alliance.Count() > 1);
            ApplyMapFactoryTech(rules.VehicleTech, rules.RobotTech);
            SetBehavior(rules.Behavior(ZBehaviorFamily.Tanks));
            SetBehavior(rules.Behavior(ZBehaviorFamily.Robots));
            if (rules.ClassicUnits || rules.CustomRoster || rules.SwapPresetMissileLauncher || rules.UseHeavy1996)
                ConfigureSoloUnits(rules.ClassicUnits ? DuelUnitRoster.Z1996 : rules.CustomRoster ? rules.CustomUnits : DuelUnitRoster.All,
                    rules.ClassicUnits || rules.CustomRoster && rules.ExcludeMammoth,
                    rules.ClassicUnits || rules.CustomRoster && rules.ExcludeBizon,
                    rules.ClassicMissileLauncher, rules.UseHeavy1996);
            if (rules.TerritoryCap != 50 || rules.FortSpeedup != 0 || rules.BuildPercent.Any(percent => percent != 100))
                skirmishProduction = rules.Production;
            if (replica) return;

            // Explicit army settings are layered over the reviewed map.
            if (rules.PlayerBalancingEnabled && closed.Length == 0) TryOpeningPlan(preservePortfolioFortTurrets);
            if (rules.OverrideFortTurrets)
            {
                foreach (var gun in Objects.Where(unit => unit.IsTowerGun && unit.Owner != Team.Neutral).ToArray())
                    DeleteObject(gun);
                FortDoorGuns.RemoveAll(gun => Get(gun.Id) == null);
            }

            foreach (int seat in closed)
            {
                var team = (Team)(seat + 1);
                skirmishEliminated |= 1 << (int)team;
                foreach (var unit in Objects.Where(unit => unit.Owner == team).ToArray())
                {
                    if (unit.IsFort || unit.IsUnit) DeleteObject(unit);
                    else if (unit.Type == "flag") AwardZone(unit, Team.Neutral);
                    else SetOwnerZod(unit, Team.Neutral, false);
                }
            }
            for (int seat = 0; seat < skirmishAlliances.Length; seat++)
            {
                if (closed.Contains(seat)) continue;
                var team = (Team)(seat + 1);
                var fort = Objects.FirstOrDefault(unit => unit.IsFort && unit.Owner == team);
                if (rules.OverrideFortTurrets && fort != null)
                    PlaceFortTurrets(fort, rules.FortTurrets, MAX_UNITS_PER_TEAM - Objects.Count(unit => unit.IsUnit && unit.Owner == team && !unit.Destroyed), explicitOverride: true);
                if (fort != null && OzPortfolioMap.HasArmySlots(portfolioStartingVehicles) &&
                    (seat < 2 || portfolioStartingVehicles.Length == 4))
                    PlaceSkirmishStartingUnits(team, OzPortfolioMap.TeamSlots(portfolioStartingVehicles, team == Team.Blue)
                        .Where(type => !string.IsNullOrEmpty(type) && rules.Allows(type)));
                PlaceSkirmishStartingUnits(team, rules.Common);
            }
            if (applyPerPlayer)
                for (int seat = 0; seat < skirmishAlliances.Length; seat++)
                    if (!closed.Contains(seat))
                        PlaceSkirmishStartingUnits((Team)(seat + 1), rules.Extras.Skip(seat * 4).Take(4));

            ApplyStartingMissileRule();
            ResetZoneOwnagePercentages();
            UpdateSkirmishProduction(true);
        }

        internal void PlaceSkirmishStartingUnits(Team team, System.Collections.Generic.IEnumerable<string> types)
        {
            foreach (string type in types.Where(type => !string.IsNullOrEmpty(type)))
            {
                bool robot = ZBuildLists.IsRobot(type);
                if (Objects.Count(unit => unit.IsUnit && unit.Owner == team && !unit.Destroyed) +
                    StartingUnitCount(type) > MAX_UNITS_PER_TEAM) break;
                if (!robot) { AddHeadStart(team, type); continue; }
                var marker = AddHeadStart(team, "jeep").FirstOrDefault();
                if (marker == null) break;
                int x = marker.LocX, y = marker.LocY;
                DeleteObject(marker);
                CreateRobotGroup(type, x, y, team);
            }
        }

        internal bool SkirmishFriendlyFire => skirmishRules != null && !skirmishRules.FreeForAll && skirmishRules.FriendlyFire;

        internal void UpdateSkirmishProduction(bool initialize = false)
        {
            if (skirmishProduction == null || DuelIsReplica) return;
            Array.Clear(alliancePower, 0, alliancePower.Length);
            Array.Clear(allianceFlags, 0, allianceFlags.Length);
            foreach (var unit in Objects)
            {
                int seat = (int)unit.Owner - 1;
                if ((uint)seat < (uint)skirmishAlliances.Length && IsMilitaryValueUnit(unit))
                    alliancePower[skirmishAlliances[seat]] += Math.Max(0, S.Unit(unit.Type)?.build_time ?? 0);
            }
            for (int seat = 0; seat < skirmishAlliances.Length; seat++)
                if (!SkirmishEliminated((Team)(seat + 1))) allianceFlags[skirmishAlliances[seat]] += TeamFlagFraction((Team)(seat + 1));

            for (int seat = 0; seat < skirmishAlliances.Length; seat++)
            {
                var team = (Team)(seat + 1);
                if (SkirmishEliminated(team)) continue;
                int own = skirmishAlliances[seat], rival = -1;
                for (int other = 0; other < skirmishAlliances.Length; other++)
                {
                    int candidate = skirmishAlliances[other];
                    if (candidate == own || SkirmishEliminated((Team)(other + 1))) continue;
                    if (rival < 0 || alliancePower[candidate] > alliancePower[rival] ||
                        alliancePower[candidate] == alliancePower[rival] && allianceFlags[candidate] > allianceFlags[rival]) rival = candidate;
                }
                double lead = rival < 0 ? 0 : ZForceComparison.RelativePercent(alliancePower[own], alliancePower[rival]);
                double territory = skirmishProduction.TerritoryTimeReduction(allianceFlags[own], lead);
                double speed = lead >= 0 ? 1 : skirmishProduction.FortCatchupSpeed(-lead,
                    skirmishProduction.TerritoryTimeReduction(allianceFlags[rival], -lead));
                double fort = 1 - Math.Min(1 - territory, 1 / speed) / (1 - territory);
                bool territoryChanged = Math.Abs(territory - skirmishTerritory[seat]) > 1e-7;
                bool fortChanged = Math.Abs(fort - skirmishFort[seat]) > 1e-7;
                skirmishTerritory[seat] = territory;
                skirmishFort[seat] = fort;
                if (!initialize && !territoryChanged && !fortChanged) continue;
                foreach (var building in Objects)
                    if (building.Owner == team && building.IsProducer && !building.Destroyed && building.Building &&
                        building.CurUnit != null && (initialize || territoryChanged || building.IsFort))
                        building.DuelUpdateProductionTime(building.ProductionProgress);
            }
        }

        internal double SkirmishBuildSeconds(ZObject building, int seconds)
        {
            int seat = (int)building.Owner - 1;
            double health = building.MaxHealth > 0 ? Math.Max(0, Math.Min(1, (double)building.Health / building.MaxHealth)) : 1;
            if ((uint)seat >= (uint)skirmishAlliances.Length) return seconds * (1 - .5 * building.ZoneOwnage) * (1 + 1.25 * (1 - health));
            double territory = DuelIsReplica ? skirmishProduction.TerritoryTimeReduction(AlliedFlagFraction(building.Owner), 0) : skirmishTerritory[seat];
            double fort = building.IsFort ? skirmishFort[seat] : 0;
            return Math.Max(1, seconds * (1 - territory) * (1 - fort) * (1 + 1.25 * (1 - health)) * skirmishRules.BuildPercent[seat] / 100);
        }

        internal void SetSkirmishAlliances(int[] alliances)
        {
            skirmishAlliances = (int[])alliances.Clone();
        }

        // Use the remaining seats, independent of which units are currently visible.
        internal bool DefeatingFortEndsMatch(Team team, Team opponent)
        {
            if (NoGameEnd || opponent == Team.Neutral || AreAllied(team, opponent)) return false;
            if (!Map.skirmish || skirmishAlliances == null) return true;
            for (int seat = 1; seat <= skirmishAlliances.Length; seat++)
            {
                var other = (Team)seat;
                if (other == opponent || SkirmishEliminated(other) || AreAllied(team, other)) continue;
                if (!SkirmishAllForOne || !AreAllied(opponent, other)) return false;
            }
            return true;
        }

        internal bool HasActiveAlly(Team team)
        {
            if (!SkirmishHasTeams) return false;
            for (int seat = 1; seat <= skirmishAlliances.Length; seat++)
                if ((Team)seat != team && AreAllied(team, (Team)seat) && !SkirmishEliminated((Team)seat)) return true;
            return false;
        }

        Team StrongestSurvivingBotAlliance() => Bots.Select(bot => bot.Team)
            .Where(team => !SkirmishEliminated(team))
            .GroupBy(team => skirmishAlliances[(int)team - 1])
            .Select(alliance => new { Seat = alliance.Min(), Power = alliance.Average(MilitaryValue) })
            .OrderByDescending(alliance => alliance.Power)
            .ThenBy(alliance => alliance.Seat)
            .Select(alliance => alliance.Seat)
            .FirstOrDefault();

        public bool AreAllied(Team left, Team right)
        {
            if (left == right) return true;
            int leftSeat = (int)left - 1;
            int rightSeat = (int)right - 1;
            return skirmishAlliances != null &&
                (uint)leftSeat < (uint)skirmishAlliances.Length &&
                (uint)rightSeat < (uint)skirmishAlliances.Length &&
                skirmishAlliances[leftSeat] == skirmishAlliances[rightSeat];
        }

        public bool IsWinningSeat(Team team) =>
            GameOver && Winner != Team.Neutral && AreAllied(team, Winner);
    }
}

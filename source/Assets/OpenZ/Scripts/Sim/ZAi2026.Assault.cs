using System;
using System.Collections.Generic;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        bool WinningEndgame { get; set; }
        bool AllFlagsControlled => world.Flags.TrueForAll(flag => world.AreAllied(team, flag.Owner));

        internal static bool ControlsEndgameShare(int owned, int total) =>
            total == 0 || 5L * owned >= 4L * total;
        double friendlyFieldPower, hostileFieldPower;
        readonly HashSet<int> approvedFortRush = new();
        ZObject fortRushTarget;
        double fortRushUntil, nextFortRushReview, nextFortRushBoost;

        void AssessWinningEndgame()
        {
            double own = 0, enemy = 0;
            int owned = 0, outside = 0;
            foreach (var unit in allies)
                if (unit.IsMobile && !unit.Stunned && unit.CanAttack() && !IsFortGuard(unit) &&
                    (unit.Owner == team || unit.AttackObject?.IsFort == true)) own += ZAiCombat.Power(unit);
            foreach (var unit in enemies)
                if (unit.IsMobile && unit.CanAttack()) enemy += ZAiCombat.Power(unit);
            double remembered = 0;
            foreach (var contact in contacts.Values)
                if (contact.Mobile)
                    remembered += contact.Power * Math.Max(0, 1 - (world.Time - contact.SeenAt) / tuning.Memory);
            friendlyFieldPower = own;
            hostileFieldPower = Math.Max(enemy, remembered);
            foreach (var flag in world.Flags)
                if (world.AreAllied(team, flag.Owner)) owned++;
                else outside++;
            // The army can be ahead without controlling the map. A direct win is checked independently.
            bool fullControl = outside == 0 && enemies.Exists(unit => unit.IsFort);
            bool dominant = ControlsEndgameShare(owned, owned + outside);
            bool overwhelming = own >= Math.Max(fullControl ? 1 : 30,
                hostileFieldPower * (sight.HasLimitedInformation ? 3 : 2.25));
            WinningEndgame = (!InitialRush || fullControl) && dominant && overwhelming;
        }

        // A defender needs to reach the gate. A runner wins only at the interior point.
        // Keep the earlier gate deadline for defense and compare like endpoints for a race.
        double HomeFortLossTime(int gateX, int gateY)
        {
            double loss = double.PositiveInfinity;
            foreach (var threat in fortApproaches)
            {
                if (!threat.Committed || !Alive(threat.Unit)) continue;
                if (threat.Bombardment)
                {
                    loss = Math.Min(loss, Math.Max(0, threat.Breach - world.Time));
                    continue;
                }
                var runner = threat.Unit;
                if (!threat.AtGate || !HasFortOrder(runner) || !home.GetCreationPoint(out int x, out int y) ||
                    !sight.HasLimitedInformation && runner.PathMode != WpMode.EnterFort) continue;
                if (runner.PathInBuildingStage)
                {
                    loss = Math.Min(loss, RushLegTime(runner, runner.CenterX, runner.CenterY, x, y,
                        NaturalRushSpeed(runner), runner.AiFormationSpeedLimit));
                    continue;
                }
                var route = ObjectiveRoute(runner, gateX, gateY);
                if (route == null) continue;
                var path = new List<(int X, int Y, double Time)>(route);
                AppendFortInterior(runner, path, x, y);
                loss = Math.Min(loss, path[^1].Time);
            }
            return loss;
        }

        bool InFortTerritory(ZObject unit, ZObject fort) =>
            fort.ZoneIndex >= 0 && world.GetZoneIndex(unit.CenterX, unit.CenterY) == fort.ZoneIndex;

        // Only a selected interceptor with a feasible response can change the outcome at home.
        // A runner in the target territory is already committed to the finish.
        double EntryDeadline(ZObject unit, ZObject fort, double lossTime) =>
            InFortTerritory(unit, fort) || unit != fortReserve || !fortApproach.Committed
                ? double.PositiveInfinity : lossTime;

        void ProtectWinningEntry(int gateX, int gateY)
        {
            foreach (var fort in enemies)
            {
                if (!fort.IsFort || !fort.CanEnterFort(team) || !fort.GetCreationMovePoint(out int x, out int y)) continue;
                bool decisive = world.DefeatingFortEndsMatch(team, fort.Owner);
                double deadline = decisive ? HomeFortLossTime(gateX, gateY) : 0;
                bool entering = false;
                foreach (var unit in units)
                {
                    if (unit.PathMode != WpMode.EnterFort || unit.Waypoints[0].refId != fort.Id) continue;
                    entering = true;
                    if (!unit.Stunned && unit.CanOverwriteWP() &&
                        (InFortTerritory(unit, fort) && ObjectiveRoute(unit, x, y) != null ||
                         CanOrderFortEntry(unit, fort, EntryDeadline(unit, fort, deadline))))
                        orders.ProtectEntry(unit.Id);
                }
                if (entering || HasOperationalFortGun(fort) || HasMountedFortTurret(fort) ||
                    GateIsDefended(fort, x, y)) continue;
                // Select an available winner before assigning an interceptor or a reserve.
                CollectEntrants(fort, x, y, deadline, defended: false, winning: true);
                foreach (var (entrant, _) in fortEntrants)
                {
                    var order = new ZWaypoint { mode = WpMode.EnterFort, refId = fort.Id, x = x, y = y };
                    if (!orders.Send(entrant, order, urgent: true, reason: "Enter the uncovered fort immediately")) continue;
                    entrant.AiFormationSpeedLimit = double.PositiveInfinity;
                    orders.ProtectEntry(entrant.Id);
                    break;
                }
            }
        }

        bool CanOrderFortEntry(ZObject unit, ZObject fort, double? winningDeadline = null)
        {
            if (!fort.CanEnterFort(team) || !fort.GetCreationMovePoint(out int x, out int y) ||
                !fort.GetCreationPoint(out int insideX, out int insideY) || !sight.CanSee(x, y)) return false;
            bool uncovered = !HasOperationalFortGun(fort) && !HasMountedFortTurret(fort);
            bool approvedColumn = fort == fortRushTarget && world.Time < fortRushUntil && approvedFortRush.Contains(unit.Id);
            var route = ObjectiveRoute(unit, x, y);
            if (route == null) return false;
            route = new List<(int X, int Y, double Time)>(route);
            AppendFortInterior(unit, route, insideX, insideY);
            double untilEntry = route[route.Count - 1].Time;
            if (!double.IsFinite(untilEntry) || untilEntry >= (winningDeadline ?? fortResponseDeadline)) return false;
            if (approvedColumn && !EmergencyAtHome) return ForecastFortRush(unit, fort, route);
            if (level == ZBotDifficulty.Zod && CountEntranceMissiles(fort) > 0 &&
                !ForecastFortRush(unit, fort, route)) return false;
            if (fort == assaultFort && world.Time < assaultUntil && AssaultReady && EligibleAssault(unit))
                return CanSurviveFortApproach(unit, fort, insideX, insideY, untilEntry, route: route);
            if (winningDeadline.HasValue && unit.PathMode == WpMode.EnterFort && uncovered &&
                (!sight.HasLimitedInformation || sight.CanSee(x, y, mobile: true)))
                return CanSurviveFortApproach(unit, fort, insideX, insideY, untilEntry, 1, route: route);
            if (WinningEndgame)
                return uncovered && !GateIsDefended(fort, x, y);
            bool adjacent = ZAiGeometry.DistanceSquared(unit, x, y) <= 64L * 64;
            if (!adjacent && !uncovered)
                return false;
            if (sight.HasLimitedInformation && !sight.CanSee(x, y, mobile: true)) return false;
            return !CanInterceptFortEntry(unit, fort, route, untilEntry);
        }

        bool HasOperationalFortGun(ZObject fort) => world.FortGunEnabled && !fort.FortGunDestroyed;

        bool HasMountedFortTurret(ZObject fort)
        {
            if (fort.FortDefenderMan is ZObject roof && Alive(roof) && enemies.Contains(roof)) return true;
            foreach (var gun in enemies)
                if (gun.IsTowerGun && gun.Owner == fort.Owner && gun.LocX - fort.LocX is 16 or 112 &&
                    gun.LocY - fort.LocY is 0 or 48) return true;
            return false;
        }

        bool CanInterceptFortEntry(ZObject unit, ZObject fort, List<(int X, int Y, double Time)> route,
            double duration)
        {
            var inside = route[route.Count - 1];
            if (HasOperationalFortGun(fort) && fort.FortGunCanReach(inside.X, inside.Y) ||
                FortWeaponExposure(unit, fort, inside.X, inside.Y, duration, route) > 0) return true;
            // Check every guard at the gate before tracing an entire approach for a distant guard.
            // The first interception disqualifies the route regardless of its position.
            foreach (var guard in enemies)
                if (world.AreAllied(fort.Owner, guard.Owner) && guard.CanAttackObject(unit) &&
                    TimeToThreatenPosition(guard, unit, inside.X, inside.Y, duration) <= duration) return true;
            foreach (var guard in enemies)
            {
                if (!world.AreAllied(fort.Owner, guard.Owner) || !guard.CanAttackObject(unit)) continue;
                for (int i = route.Count - 2; i >= 0; i--)
                    if (TimeToThreatenPosition(guard, unit, route[i].X, route[i].Y, duration) <= duration) return true;
            }
            return false;
        }

        void AppendFortInterior(ZObject unit, List<(int X, int Y, double Time)> route, int x, int y)
        {
            // EnterFort switches from pathfinding at the gate to a forced movement inside the building.
            var gate = route[route.Count - 1];
            // The engine forces robots to run from the final gate approach through the interior.
            // Do not assume a random sprint or count an existing boost twice.
            double speed = NaturalRushSpeed(unit);
            if (unit.IsRobot && ZWorld.FortRushDeviation && !unit.IsEvilZod)
            {
                double terrain = TravelTerrain(unit, unit.CenterX, unit.CenterY);
                speed = Math.Max(1, unit.UncoordinatedAiTravelSpeed / terrain) * world.S.run_unit_speed;
                double time = 0;
                for (int i = 1; i < route.Count; i++)
                {
                    var from = route[i - 1];
                    var to = route[i];
                    bool rushing = SquaredDistance(from.X, from.Y, gate.X, gate.Y) <= ZObject.FortRushRadius * ZObject.FortRushRadius &&
                        SquaredDistance(to.X, to.Y, gate.X, gate.Y) <= ZObject.FortRushRadius * ZObject.FortRushRadius;
                    time += RushLegTime(unit, from.X, from.Y, to.X, to.Y, rushing ? speed : NaturalRushSpeed(unit), unit.AiFormationSpeedLimit);
                    route[i] = (to.X, to.Y, time);
                }
                gate = route[^1];
            }
            route.Add((x, y, gate.Time + RushLegTime(unit, gate.X, gate.Y, x, y, speed, unit.AiFormationSpeedLimit)));
        }

        readonly List<(ZObject Unit, double Arrival)> fortEntrants = new();

        ZObject SingleGateGuard(ZObject fort, int x, int y)
        {
            ZObject guard = null;
            foreach (var enemy in enemies)
            {
                if (!world.AreAllied(enemy.Owner, fort.Owner) || !GuardsGate(enemy, fort, x, y)) continue;
                if (guard != null || enemy.DamageRadius > 0) return null;
                guard = enemy;
            }
            return guard;
        }

        // Split a close, unarmed gate when a single visible guard can be tied down.
        bool TryCoveredGate(ZObject fort, int x, int y)
        {
            if (level != ZBotDifficulty.Zod || EmergencyAtHome || !world.UseAi2026TacticalGroups ||
                !sight.CanSee(x, y, mobile: true) || !fort.CanEnterFort(team)) return false;
            var guard = SingleGateGuard(fort, x, y);
            if (guard == null || guard.Type is not ("jeep" or "gatling" or "grunt")) return false;

            ZObject entrant = null, escort = null;
            double best = 0;
            foreach (var runner in units)
            {
                if (!(Available(runner) || SalvageOrder(runner, fort, WpMode.EnterFort)) || !runner.IsRobot || runner.Minions.Count == 0 ||
                    runner.Destroyed || ZAiGeometry.DistanceSquared(runner, x, y) > 240 * 240) continue;
                double arrival = SalvageTravel(runner, x, y, before: ZAiOrders.AssaultHorizonSeconds);
                if (!double.IsFinite(arrival)) continue;
                foreach (var ally in units)
                {
                    if (ally == runner || !Available(ally) || !ally.CanAttackObject(guard) || !SafeShot(ally, guard) ||
                        orders.FlagClaim(ally) is { } claim && ZAiGeometry.Distance(ally, claim) < 96 ||
                        ZAiGeometry.Distance(ally, guard) > ally.RangeTo(guard) + 224) continue;
                    double score = (guard.AttackObject == ally || guard.AttackObject?.Leader == ally ? 2 : 1) *
                        ExpectedCombatFirepower(ally, guard) / (1 + ZAiGeometry.Distance(runner, fort));
                    if (score <= best) continue;
                    best = score;
                    entrant = runner;
                    escort = ally;
                }
            }
            if (entrant == null) return false;
            var attack = new ZWaypoint { mode = WpMode.Attack, refId = guard.Id, x = guard.CenterX, y = guard.CenterY };
            var order = new ZWaypoint { mode = WpMode.EnterFort, refId = fort.Id, x = x, y = y };
            bool entering = SalvageOrder(entrant, fort, WpMode.EnterFort);
            bool covering = SalvageOrder(escort, guard, WpMode.Attack);
            const string cover = "Cover the group entering the fort";
            const string enter = "Enter while the escort engages the gate guard";
            if (!entering && !orders.SendFormationOrder(entrant, order, enter, validateOnly: true) ||
                !covering && !orders.SendFormationOrder(escort, attack, cover, validateOnly: true)) return false;
            if (!covering && !orders.SendFormationOrder(escort, attack, cover)) return false;
            // Commit a second available tank before exposing infantry to a fixed gun.
            if (guard.Kind == ZKind.Cannon && world.DefeatingFortEndsMatch(team, fort.Owner))
            {
                foreach (var ally in units)
                {
                    if (ally == escort || !IsTankThreat(ally) || !Available(ally) || !ally.CanAttackObject(guard) ||
                        !SafeShot(ally, guard) || ZAiGeometry.Distance(ally, guard) > ally.RangeTo(guard) + 224 ||
                        UnderActiveFire(ally) || HasCommittedFormation(ally)) continue;
                    if (!SalvageOrder(ally, guard, WpMode.Attack) &&
                        !orders.SendFormationOrder(ally, attack, cover)) continue;
                    orders.Reserve(ally.Id);
                    break;
                }
            }
            // Let the escort close first when a wounded squad would be the first target.
            if (!entering && entrant.Health < entrant.MaxHealth && guard.Kind == ZKind.Cannon &&
                !guard.WithinAttackRadius(entrant) && ZAiGeometry.Distance(escort, guard) > escort.RangeTo(guard) +
                Math.Max(0, ZAiGeometry.Distance(entrant, guard) - guard.RangeTo(entrant)) + escort.WidthPix)
            {
                orders.Reserve(entrant.Id);
                orders.Reserve(escort.Id);
                return true;
            }
            if (!entering && !orders.SendFormationOrder(entrant, order, enter)) return false;

            orders.Reserve(escort.Id);
            orders.Reserve(entrant.Id);
            orders.ProtectEntry(entrant.Id);
            return true;

            bool Available(ZObject u) => CanPlanUnit(u) && !IsFortGuard(u) && !WithdrawalInProgress(u) &&
                !HasMissionOtherThanCombat(u) && !ClosingOnProductionFlag(u) && !HoldingSalvageOrder(u);
        }

        // Two fast vehicles can exploit an exposed, decisive gate while nearby
        // armor keeps a hostile tank occupied. Abort if the gate becomes guarded.
        ZObject raidFort, raidLeft, raidRight;
        double raidUntil;
        bool TryScreenedVehicleEntry(ZObject fort, int x, int y)
        {
            if (level != ZBotDifficulty.Zod || !AfterOpening || EmergencyAtHome ||
                !world.UseAi2026TacticalGroups || sight.HasLimitedInformation ||
                !world.DefeatingFortEndsMatch(team, fort.Owner) || !fort.CanEnterFort(team)) return false;
            if (fort == raidFort && world.Time < raidUntil)
            {
                bool active = false;
                foreach (var jeep in units)
                    if ((jeep == raidLeft || jeep == raidRight) && SalvageOrder(jeep, fort, WpMode.EnterFort))
                    {
                        orders.ProtectEntry(jeep.Id);
                        active = true;
                    }
                if (active) return true;
            }
            if (HasFortEntrant(fort) || units.Count < 3) return false;
            ZObject a = null, b = null;
            foreach (var u in units)
            {
                if (u.Type != "jeep" || u.Health < u.MaxHealth * .8 || !Available(u) ||
                    ZAiGeometry.DistanceSquared(u, x, y) > 900L * 900) continue;
                if (a == null) a = u;
                else { b = u; break; }
            }
            if (b == null) return false;
            foreach (var tank in units)
            {
                if (!IsTankThreat(tank) || !Available(tank) || ZAiGeometry.Distance(tank, a) > 160 ||
                    ZAiGeometry.Distance(tank, b) > 160) continue;
                foreach (var threat in enemies)
                {
                    if (!IsTankThreat(threat) || !tank.CanAttackObject(threat) || !SafeShot(tank, threat) ||
                        ZAiGeometry.Distance(tank, threat) > tank.RangeTo(threat) + 64) continue;
                    double eta = Math.Max(SalvageTravel(a, x, y, boarding: true, before: 75), SalvageTravel(b, x, y, boarding: true, before: 75));
                    if (!double.IsFinite(eta) || eta >= fortResponseDeadline) continue;
                    var enter = new ZWaypoint { mode = WpMode.EnterFort, refId = fort.Id, x = x, y = y };
                    var cover = new ZWaypoint { mode = WpMode.Attack, refId = threat.Id, x = threat.CenterX, y = threat.CenterY };
                    const string rush = "Rush the exposed gate under armored cover";
                    const string screen = "Engage the intercepting tank for the gate runners";
                    if (!orders.SendFormationOrder(a, enter, rush, validateOnly: true) ||
                        !orders.SendFormationOrder(b, enter, rush, validateOnly: true) ||
                        !orders.SendFormationOrder(tank, cover, screen)) continue;
                    orders.Reserve(tank.Id);
                    raidFort = fort; raidLeft = a; raidRight = b;
                    raidUntil = world.Time + eta + 10;
                    foreach (var jeep in new[] { a, b })
                        if (orders.SendFormationOrder(jeep, enter, rush)) orders.ProtectEntry(jeep.Id);
                    return true;
                }
            }
            return false;

            bool Available(ZObject u) => CanPlanUnit(u) && !IsFortGuard(u) && !WithdrawalInProgress(u) &&
                !HasMissionOtherThanCombat(u) && !ClosingOnProductionFlag(u) && !HoldingSalvageOrder(u);
        }

        void TakeImmediateFortOpening()
        {
            if (!AfterOpening && level != ZBotDifficulty.Zod) return;
            foreach (var fort in enemies)
            {
                if (!fort.IsFort || !fort.GetCreationMovePoint(out int x, out int y) ||
                    HasOperationalFortGun(fort) || HasMountedFortTurret(fort)) continue;
                if (GateIsDefended(fort, x, y))
                {
                    TryCoveredGate(fort, x, y);
                    continue;
                }
                if (TryScreenedVehicleEntry(fort, x, y) || HasFortEntrant(fort)) continue;
                CollectEntrants(fort, x, y, fortResponseDeadline, defended: false);
                foreach (var (entrant, _) in fortEntrants)
                    if (SendEntrant(entrant, fort, "Enter the uncovered fort immediately")) break;
            }
        }

        void CollectEntrants(ZObject fort, int x, int y, double deadline, bool defended, bool winning = false)
        {
            fortEntrants.Clear();
            if (!fort.GetCreationPoint(out int insideX, out int insideY)) return;
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || !unit.CanMove || !winning && (unit == sortieCrew || IsFortGuard(unit)) ||
                    defended && (WithdrawalInProgress(unit) || HoldingSalvageOrder(unit) ||
                    ClosingOnProductionFlag(unit) || HasMissionOtherThanCombat(unit))) continue;
                if (defended && orders.FlagClaim(unit) != null && PreferSafeClaimToSoloRush(unit, fort, x, y)) continue;
                if (!defended && !ReviewApproach(unit, fort, x, y)) continue;
                double cutoff = winning ? EntryDeadline(unit, fort, deadline) : deadline;
                double cap = unit.AiFormationSpeedLimit;
                unit.AiFormationSpeedLimit = double.PositiveInfinity;
                try
                {
                    if (!double.IsFinite(SalvageTravel(unit, x, y, boarding: true, before: cutoff))) continue;
                    var route = ObjectiveRoute(unit, x, y);
                    if (route == null) continue;
                    var path = new List<(int X, int Y, double Time)>(route);
                    AppendFortInterior(unit, path, insideX, insideY);
                    double eta = path[^1].Time;
                    if (winning && GradedContinuity && level == ZBotDifficulty.Zod &&
                        orders.FlagClaim(unit) is { } flag && flag.LinkedObjects.Exists(site =>
                            site.Type == "vehicle_factory" && site.Owner == flag.Owner && HostileSite(site) &&
                            sight.CanSee(site.CenterX, site.CenterY, false) && site.Building && site.ProductionTimeLeft < eta &&
                            ProductionClaimTime(unit, flag, site.ProductionTimeLeft) < site.ProductionTimeLeft)) continue;
                    if (eta >= cutoff || !double.IsFinite(eta) ||
                        (defended ? !ForecastFortRush(unit, fort, path) :
                        !CanOrderFortEntry(unit, fort, winning ? cutoff : null))) continue;
                    fortEntrants.Add((unit, eta));
                }
                finally { unit.AiFormationSpeedLimit = cap; }
            }
            fortEntrants.Sort((a, b) => a.Arrival != b.Arrival
                ? a.Arrival.CompareTo(b.Arrival) : a.Unit.Id.CompareTo(b.Unit.Id));
        }

        bool SendEntrant(ZObject entrant, ZObject fort, string reason)
        {
            double cap = entrant.AiFormationSpeedLimit;
            entrant.AiFormationSpeedLimit = double.PositiveInfinity;
            if (Issue(entrant, fort, WpMode.EnterFort, urgent: true, reason: reason)) return true;
            entrant.AiFormationSpeedLimit = cap;
            return false;
        }

        void PlanFortRush()
        {
            if (level < ZBotDifficulty.Skilled) return;
            if (diversionFort != null && !ContinueGateDiversion())
            {
                diversionFort = null;
                gateRunner = null;
                gateDiversions.Clear();
            }
            if (fortRushTarget != null && !EmergencyAtHome && Alive(fortRushTarget) &&
                world.Time < fortRushUntil && units.Exists(unit => approvedFortRush.Contains(unit.Id) &&
                SalvageOrder(unit, fortRushTarget, WpMode.EnterFort))) return;
            if (diversionFort != null) return;
            approvedFortRush.Clear();
            fortRushTarget = null;
            if (EmergencyAtHome || world.Time < nextFortRushReview) return;
            nextFortRushReview = world.Time + Math.Max(tuning.Tactics, 1);
            foreach (var fort in enemies)
            {
                if (!fort.IsFort || !fort.CanEnterFort(team) || HasFortEntrant(fort) ||
                    (!HasMountedFortTurret(fort) && !HasOperationalFortGun(fort)) ||
                    !fort.GetCreationMovePoint(out int gateX, out int gateY) ||
                    !sight.CanSee(gateX, gateY, mobile: true)) continue;
                double deadline = Math.Min(ZAiOrders.AssaultHorizonSeconds, fortResponseDeadline);
                if (!units.Exists(unit => unit.CanMove && !IsFortGuard(unit) &&
                    ZAiGeometry.DistanceSquared(unit, gateX, gateY) <=
                    Math.Pow(deadline * NaturalRushSpeed(unit) * ZConst.ROAD_SPEED + 24, 2))) continue;
                // Prefer a faster safe finish from existing firing positions.
                double bombardment = EstimateSiegeFire(fort, fort, deadline);
                if (level == ZBotDifficulty.Skilled)
                {
                    if (!double.IsFinite(bombardment) && world.UseAi2026TacticalGroups &&
                        TryGateDiversion(fort, gateX, gateY, deadline)) return;
                    continue;
                }
                CollectEntrants(fort, gateX, gateY, Math.Min(deadline, bombardment), defended: true);
                foreach (var (unit, eta) in fortEntrants)
                {
                    fortRushTarget = fort;
                    fortRushUntil = world.Time + eta + tuning.Tactics * 2;
                    approvedFortRush.Add(unit.Id);
                    if (SendEntrant(unit, fort, "Exploit the verified firing window at the gate"))
                    {
                        unit.AttemptStartRun(gateX, gateY);
                        return;
                    }
                    approvedFortRush.Remove(unit.Id);
                    fortRushTarget = null;
                }
                if (!double.IsFinite(bombardment) && world.UseAi2026TacticalGroups &&
                    !TryGateDiversion(fort, gateX, gateY, deadline))
                    OpenFortLanes(fort, gateX, gateY, deadline);
            }
        }

        readonly List<(ZObject Gun, AttackLane Lane)> gateDiversions = new();

        ZObject diversionFort, gateRunner;
        double gateDiversionDeadline;

        bool ContinueGateDiversion()
        {
            if (EmergencyAtHome || world.Time >= gateDiversionDeadline || !Alive(diversionFort) ||
                !diversionFort.CanEnterFort(team) || !Alive(gateRunner) || gateRunner.Owner != team ||
                !diversionFort.GetCreationMovePoint(out int x, out int y) ||
                !diversionFort.GetCreationPoint(out int ix, out int iy)) return false;
            bool entering = SalvageOrder(gateRunner, diversionFort, WpMode.EnterFort);
            if (!entering && (!CanPlanUnit(gateRunner) || UnderActiveFire(gateRunner) ||
                HasMissionOtherThanCombat(gateRunner))) return false;
            formationOrders.Clear();
            foreach (var (gun, lane) in gateDiversions)
            {
                if (!Alive(gun) || !enemies.Contains(gun)) continue;
                var screen = lane.Unit;
                if (!Alive(screen) || screen.Owner != team || IsFortGuard(screen) ||
                    screen.Stunned || HasMissionOtherThanCombat(screen)) return false;
                if (screen.BehaviorDodging || !CanPlanUnit(screen)) continue;
                var post = lane.Post;
                if (screen.WithinAttackRadius(gun) && SafeShot(screen, gun) &&
                    Math.Abs(screen.CenterX - x) > GroupBlastClearance(gun, gateRunner, screen))
                    post = new ZWaypoint { mode = WpMode.Attack, refId = gun.Id, x = gun.CenterX, y = gun.CenterY, attackTo = true };
                formationOrders.Add((screen, post));
            }
            if (!SendFormationOrders("Maintain cover for the fort entrant", objective: diversionFort)) return false;
            if (entering) return true;
            var approach = ObjectiveRoute(gateRunner, x, y);
            if (approach == null) return false;
            var path = new List<(int X, int Y, double Time)>(approach);
            AppendFortInterior(gateRunner, path, ix, iy);
            double eta = path[^1].Time;
            if (world.Time + eta > gateDiversionDeadline || eta >= fortResponseDeadline) return false;
            if (!ForecastFortRush(gateRunner, diversionFort, path))
            {
                orders.Reserve(gateRunner.Id);
                return true;
            }
            fortRushTarget = diversionFort;
            fortRushUntil = world.Time + eta + tuning.Tactics * 2;
            approvedFortRush.Add(gateRunner.Id);
            if (SendEntrant(gateRunner, diversionFort, "Cross the gate under confirmed covering fire"))
            {
                gateRunner.AttemptStartRun(x, y);
                return true;
            }
            approvedFortRush.Remove(gateRunner.Id);
            fortRushTarget = null;
            return false;
        }

        bool TryGateDiversion(ZObject fort, int x, int y, double deadline)
        {
            if (!fort.GetCreationPoint(out int ix, out int iy)) return false;
            // Keep the quickest usable entrant out of the attack on the emplacements.
            ZObject runner = null;
            double entryTime = deadline;
            foreach (var unit in units)
            {
                if (!CanPlanUnit(unit) || !unit.CanMove || IsFortGuard(unit) || unit == sortieCrew ||
                    WithdrawalInProgress(unit) || HasMissionOtherThanCombat(unit) || ClosingOnProductionFlag(unit) ||
                    HoldingSalvageOrder(unit) || UnderActiveFire(unit) || unit.AttackObject != null) continue;
                if (!double.IsFinite(SalvageTravel(unit, x, y, before: entryTime))) continue;
                var route = ObjectiveRoute(unit, x, y);
                if (route == null) continue;
                var path = new List<(int X, int Y, double Time)>(route);
                AppendFortInterior(unit, path, ix, iy);
                double eta = path[^1].Time;
                if (eta >= entryTime || FortWeaponExposure(unit, fort, x, y, eta) >= unit.Health ||
                    ThreatAlongMove(unit, x, y, includeFixed: false) != null) continue;
                entryTime = eta;
                runner = unit;
            }
            if (runner == null) return false;

            gateDiversions.Clear();
            double ready = 0;
            foreach (var gun in enemies)
            {
                if (gun.Kind != ZKind.Cannon || !world.AreAllied(gun.Owner, fort.Owner) ||
                    !GuardsGate(gun, fort, x, y) || !gun.CanAttackObject(runner) ||
                    gun.AiWeaponWait >= entryTime || synchronizedAttacks.Exists(a => a.Target == gun)) continue;
                if (gun.AttackObject is ZObject engaged && Alive(engaged) && !engaged.IsMoving &&
                    world.AreAllied(team, engaged.Owner) && gun.WithinAttackRadius(engaged)) continue;
                var attack = new SynchronizedAttack { Target = gun, TargetX = gun.CenterX, TargetY = gun.CenterY };
                AttackLane best = null;
                double score = double.PositiveInfinity;
                int previews = int.MaxValue;
                foreach (var unit in units)
                {
                    if (unit == runner || !CanJoinSynchronizedAttack(unit, gun) || !gun.CanAttackObject(unit) ||
                        gateDiversions.Exists(pair => pair.Lane.Unit == unit)) continue;
                    var lane = FindAttackLane(attack, unit, ref previews, runner, x);
                    if (lane == null || !double.IsFinite(lane.Entry) || lane.Ready + entryTime >= deadline ||
                        lane.Independent || lane.Unit.AiWeaponWait > lane.Ready + entryTime) continue;
                    double expense = lane.Ready + MobileBuildValue(unit) * gun.Damage / Math.Max(1, unit.Health);
                    if (expense >= score) continue;
                    score = expense;
                    best = lane;
                }
                if (best == null) return false;
                gateDiversions.Add((gun, best));
                ready = Math.Max(ready, best.Ready);
            }
            if (gateDiversions.Count == 0) return false;
            formationOrders.Clear();
            foreach (var (gun, lane) in gateDiversions)
            {
                var unit = lane.Unit;
                double cycle = Math.Max(GroupForecastStep, gun.ReloadSeconds);
                double lockTime = Math.Max(lane.Entry, gun.AiWeaponWait);
                double shots = Math.Ceiling((ready + entryTime - lockTime) / cycle);
                double endurance = Math.Ceiling(unit.Health / (double)Math.Max(1, gun.Damage));
                if (shots > endurance) return false;
                var order = unit.WithinAttackRadius(gun)
                    ? new ZWaypoint { mode = WpMode.Attack, refId = gun.Id, x = gun.CenterX, y = gun.CenterY, attackTo = true }
                    : lane.Post;
                formationOrders.Add((unit, order));
            }
            if (!SendFormationOrders("Draw gate fire on separate flanks for the fort entrant", objective: fort)) return false;
            diversionFort = fort;
            gateRunner = runner;
            gateDiversionDeadline = world.Time + deadline;
            // Do not assume the guns actually turned. The next review must see the locks before entry.
            orders.Reserve(runner.Id);
            return true;
        }

        void OpenFortLanes(ZObject fort, int x, int y, double deadline)
        {
            // Each emplacement is a separate objective. Other guns' overlapping fire is checked on every lane.
            foreach (var gun in enemies)
            {
                if (gun.Kind != ZKind.Cannon || !world.AreAllied(gun.Owner, fort.Owner) ||
                    !GuardsGate(gun, fort, x, y) || synchronizedAttacks.Exists(a => a.Target == gun)) continue;
                int previews = int.MaxValue;
                TrySynchronizedAttack(gun, ref previews, deadline: world.Time + deadline);
            }
        }

        void RefreshFortRushBoost()
        {
            if (fortRushTarget == null || !Alive(fortRushTarget) || world.Time >= fortRushUntil ||
                world.Time < nextFortRushBoost || EmergencyAtHome) return;
            nextFortRushBoost = world.Time + .6;
            foreach (int id in approvedFortRush)
            {
                var unit = world.Get(id);
                if (Alive(unit) && unit.Owner == team && SalvageOrder(unit, fortRushTarget, WpMode.EnterFort) &&
                    !unit.IsRunning && fortRushTarget.GetCreationMovePoint(out int x, out int y)) unit.AttemptStartRun(x, y);
            }
        }

        bool CanBombardFortFrom(ZObject unit, ZObject fort, int x, int y)
        {
            if (!WinningEndgame && friendlyFieldPower < hostileFieldPower) return false;
            bool centralGun = HasOperationalFortGun(fort) && world.S.Unit("howitzer") is { Damage: > 0 };
            if (!centralGun && !HasMountedFortTurret(fort)) return true;
            int centralRange = centralGun ? ZObject.FortGunRange(world.S.Unit("howitzer")) + 4 : 0;
            int sx = unit.CenterX, sy = unit.CenterY;
            if (sx == x && sy == y) return FortFireClear(sx, sy, x, y);
            var path = ObjectiveRoute(unit, x, y);
            if (path == null || path.Count < 2) return false;
            foreach (var point in path)
            {
                if (!FortFireClear(sx, sy, point.X, point.Y)) return false;
                (sx, sy) = (point.X, point.Y);
            }
            return true;

            bool FortFireClear(int fromX, int fromY, int toX, int toY)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(
                    (double)(toX - fromX) * (toX - fromX) + (double)(toY - fromY) * (toY - fromY)) / 8));
                foreach (var gun in enemies)
                {
                    if (!gun.IsTowerGun || !world.AreAllied(gun.Owner, fort.Owner) || !gun.CanAttackObject(unit)) continue;
                    double range = gun.RangeTo(unit) + 4;
                    for (int step = 0; step <= steps; step++)
                    {
                        int px = fromX + (toX - fromX) * step / steps, py = fromY + (toY - fromY) * step / steps;
                        if (ZAiGeometry.DistanceSquared(gun, px, py) <= range * range &&
                            (!gun.LosActive || world.Sight.Clear(gun.CenterX, gun.CenterY, world.Sight.ExemptOf(gun), px, py, 0)))
                            return false;
                    }
                }
                if (centralGun)
                    for (int step = 0; step <= steps; step++)
                    {
                        int px = fromX + (toX - fromX) * step / steps, py = fromY + (toY - fromY) * step / steps;
                        if (ZAiGeometry.DistanceSquared(fort, px, py) <= (long)centralRange * centralRange &&
                            fort.FortGunCanReach(px, py)) return false;
                    }
                return true;
            }
        }

        readonly List<(ZObject Gun, ZObject Screen, double Next)> gateFire = new();
        readonly Dictionary<ZObject, double> screenHealth = new();

        bool ForecastFortRush(ZObject entrant, ZObject fort, List<(int X, int Y, double Time)> path)
        {
            var finish = path[^1];
            double damage = FortWeaponExposure(entrant, fort, finish.X, finish.Y, finish.Time, path);
            if (damage >= entrant.Health) return false;
            gateFire.Clear();
            screenHealth.Clear();
            foreach (var guard in enemies)
            {
                if (!guard.IsUnit || !world.AreAllied(guard.Owner, fort.Owner) ||
                    !guard.CanAttackObject(entrant) || guard.AiWeaponWait > finish.Time) continue;
                if (guard.IsMobile && !guard.IsFortDefender)
                {
                    if (TimeToThreatenPosition(guard, entrant, finish.X, finish.Y, finish.Time) <= finish.Time ||
                        guard.WithinAttackRadius(entrant)) return false;
                    continue;
                }

                // Count only actual locks. A projected approach is not a diversion until it draws fire.
                var screen = guard.AttackObject;
                if (screen == entrant || !Alive(screen) || !world.AreAllied(team, screen.Owner) ||
                    screen.IsMoving || !guard.WithinAttackRadius(screen)) screen = null;
                if (screen != null) screenHealth[screen] = screen.Health;
                gateFire.Add((guard, screen, guard.AiWeaponWait));
            }
            int segment = 0;
            for (double t = 0; t < finish.Time + GroupForecastStep; t += GroupForecastStep)
            {
                double time = Math.Min(t, finish.Time);
                var (x, y) = SampleObjectiveRoute(path, time, ref segment);
                for (int i = 0; i < gateFire.Count; i++)
                {
                    var (gun, screen, next) = gateFire[i];
                    if (next > time) continue;
                    bool diverted = screen != null && screenHealth[screen] > 0;
                    if (!diverted)
                    {
                        int range = gun.RangeTo(entrant);
                        if (ZAiGeometry.DistanceSquared(gun, x, y) > (long)range * range ||
                            gun.LosActive && !world.Sight.Clear(gun.CenterX, gun.CenterY,
                                world.Sight.ExemptOf(gun), x, y, 0)) continue;
                        if (gun.Type == "missile_cannon" && entrant.IsRobot) return false;
                    }
                    int aimX = diverted ? screen.CenterX : x, aimY = diverted ? screen.CenterY : y;
                    double flight = gun.DamageIsMissile ?
                        Math.Sqrt(ZAiGeometry.DistanceSquared(gun, aimX, aimY)) / Math.Max(1, gun.MissileSpeed) : 0;
                    if (diverted) screenHealth[screen] -= gun.Damage;
                    gateFire[i] = (gun, screen, time + Math.Max(GroupForecastStep, gun.ReloadSeconds));
                    if (time + flight >= finish.Time) continue;
                    int impactSegment = segment;
                    var (px, py) = SampleObjectiveRoute(path, time + flight, ref impactSegment);
                    int splash = gun.DamageRadius + world.HowitzerScatterRadius(gun.Type) + entrant.WidthPix / 2;
                    if (!diverted || gun.DamageRadius > 0 && SquaredDistance(px, py, aimX, aimY) <= (double)splash * splash)
                        damage += gun.Damage;
                    if (damage >= entrant.Health) return false;
                }
            }
            return true;
        }

        bool PreferSafeClaimToSoloRush(ZObject unit, ZObject fort, int x, int y)
        {
            if (level != ZBotDifficulty.Zod || !IsTankThreat(unit) || !HasOperationalFortGun(fort) ||
                EmergencyAtHome || ZAiGeometry.DistanceSquared(unit, x, y) <= 160 * 160 ||
                !enemies.Exists(e => e.Kind == ZKind.Cannon && GuardsGate(e, fort, x, y) && e.CanAttackObject(unit)) ||
                units.Exists(ally => ally != unit && ally.CanAttack() && ZAiGeometry.Distance(ally, unit) < 240)) return false;
            foreach (var flag in world.Flags)
            {
                if (world.AreAllied(team, flag.Owner) || !world.CanCaptureFlag(team, flag) ||
                    ZAiGeometry.DistanceSquared(flag, x, y) <= ZAiGeometry.DistanceSquared(unit, x, y) ||
                    ZAiGeometry.Distance(unit, flag) > 400) continue;
                double travel = RushClaimTime(unit, flag, 30);
                if (!double.IsFinite(travel) || !CanCompleteFlagRun(unit, flag, travel)) continue;
                if (GoingToFlag(unit, flag)) return true;
                if (SalvageOrder(unit, fort, WpMode.EnterFort) && orders.CancelFortEntry(unit, fort))
                    return Issue(unit, flag, WpMode.Move, urgent: true, reason: "Take territory outside overlapping fort fire");
            }
            return false;
        }

        void ReviewCommittedAssaults()
        {
            foreach (var unit in units)
            {
                if (orders.IsReserved(unit.Id) || !unit.CanOverwriteWP() || unit.Waypoints.Count == 0) continue;
                var order = unit.Waypoints[0];
                if (order.mode != WpMode.EnterFort) continue;
                var fort = world.Get(order.refId);
                if (fort == null || !sight.CanSee(fort.CenterX, fort.CenterY, false)) continue;
                if (fort.GetCreationMovePoint(out int gx, out int gy) && PreferSafeClaimToSoloRush(unit, fort, gx, gy))
                {
                    orders.Reserve(unit.Id);
                    continue;
                }
                if (!CanOrderFortEntry(unit, fort))
                {
                    if (level == ZBotDifficulty.Zod && world.UseAi2026TacticalGroups && unit.IsRobot &&
                        !HasOperationalFortGun(fort) && !HasMountedFortTurret(fort) &&
                        fort.GetCreationMovePoint(out int gateX, out int gateY) &&
                        ZAiGeometry.DistanceSquared(unit, gateX, gateY) <= 240 * 240 &&
                        !EmergencyAtHome && SingleGateGuard(fort, gateX, gateY) is { Type: "gatling" } guard &&
                        units.Exists(ally => IsTankThreat(ally) && SalvageOrder(ally, guard, WpMode.Attack) &&
                            ZAiGeometry.Distance(ally, guard) < ally.RangeTo(guard) + 224))
                    {
                        orders.ProtectEntry(unit.Id);
                        continue;
                    }
                    if (orders.CancelFortEntry(unit, fort) && !AfterOpening) orders.Reserve(unit.Id);
                    continue;
                }
                if (!AfterOpening)
                {
                    if (!EmergencyAtHome && fort == fortRushTarget && world.Time < fortRushUntil && approvedFortRush.Contains(unit.Id))
                        continue;
                    double arrival = SalvageTravel(unit, order.x, order.y);
                    if ((arrival <= homeThreat.Deadline - 2 || !homeThreatened) &&
                        (level != ZBotDifficulty.Zod && arrival <= 2 ||
                        CanSurviveFortApproach(unit, fort, order.x, order.y, arrival, .9))) continue;
                    if (orders.CancelFortEntry(unit, fort)) orders.Reserve(unit.Id);
                    continue;
                }
                orders.Reserve(unit.Id);
            }
        }

        bool CanSurviveFortApproach(ZObject unit, ZObject fort, int x, int y, double arrival, double limit = .7,
            ZObject suppressed = null, List<(int X, int Y, double Time)> route = null)
        {
            if (double.IsInfinity(arrival)) return false;
            route ??= ObjectiveRoute(unit, x, y, boarding: true);
            if (route == null || route.Count == 0) return false;
            double duration = Math.Max(arrival, route[route.Count - 1].Time);
            double damage = FortWeaponExposure(unit, fort, x, y, duration, route);
            foreach (var guard in enemies)
            {
                if (guard == suppressed || !guard.IsUnit || !world.AreAllied(guard.Owner, fort.Owner) ||
                    !guard.CanAttackObject(unit)) continue;
                double exposure = 0;
                double range = guard.RangeTo(unit);
                double intercept = 0;
                if (level == ZBotDifficulty.Zod && guard.IsMobile &&
                    contacts.TryGetValue(guard.Id, out var contact) && ZAiGeometry.DistanceSquared(guard, x, y) < 450L * 450)
                {
                    double gap = Math.Max(1, Math.Sqrt(ZAiGeometry.DistanceSquared(guard, x, y)));
                    double closing = ((x - contact.X) * contact.Vx + (y - contact.Y) * contact.Vy) / gap;
                    intercept = Math.Clamp(closing, 0, guard.MoveSpeed) * Math.Min(duration, 5);
                }
                int segment = 0;
                for (int step = 1; step <= 6; step++)
                {
                    var (px, py) = SampleObjectiveRoute(route, duration * step / 6, ref segment);
                    double reach = range + intercept * step / 6;
                    if (ZAiGeometry.DistanceSquared(guard, px, py) <= reach * reach &&
                        (!guard.LosActive || world.Sight.Clear(guard.CenterX, guard.CenterY, world.Sight.ExemptOf(guard), px, py, 0)))
                        exposure += Math.Max(.15, duration / 6);
                }
                if (exposure == 0) continue;
                double shots = Math.Max(1, exposure / Math.Max(.25, guard.AttackSpeed));
                if (guard.AttackObject != null && guard.AttackObject != unit &&
                    world.AreAllied(team, guard.AttackObject.Owner)) shots *= .75;
                damage += ZAiCombat.Firepower(guard) * Math.Max(.25, guard.AttackSpeed) * shots;
                if (damage > unit.Health * limit) return false;
            }
            return damage <= unit.Health * limit;
        }

        double FortWeaponExposure(ZObject unit, ZObject fort, int x, int y, double duration,
            List<(int X, int Y, double Time)> route = null)
        {
            if (!world.FortGunEnabled) return 0;
            bool observed = sight.CanSee(fort.CenterX, fort.CenterY);
            if (observed && fort.FortGunDestroyed) return 0;
            var shell = world.S.Unit("howitzer");
            if (shell == null || shell.Damage <= 0) return 0;
            route ??= ObjectiveRoute(unit, x, y, boarding: true);
            if (route == null) return double.PositiveInfinity;
            bool mortar = world.FortMortarEnabled;
            double reload = mortar ? ZObject.FortMortarReload : Math.Max(.1, shell.attack_speed);
            double sinceShot = observed && fort.FortGunLastShot >= 0
                ? world.Time - fort.FortGunLastShot : double.PositiveInfinity;
            double ready = Math.Max(0, reload - sinceShot);
            int range = ZObject.FortGunRange(shell);
            double damage = 0;
            if (mortar && sinceShot >= 0 && sinceShot < 5)
            {
                double flight = ZObject.FortMortarFlight(Math.Sqrt(ZAiGeometry.DistanceSquared(fort, fort.FortGunAimX, fort.FortGunAimY)));
                if (sinceShot < flight)
                {
                    int impactSegment = 0;
                    var (px, py) = SampleObjectiveRoute(route, flight - sinceShot, ref impactSegment);
                    double dx = px - fort.FortGunAimX, dy = py - fort.FortGunAimY;
                    int splash = shell.attack_damage_radius + ZObject.FortGunSplashBonusPx + 16;
                    if (dx * dx + dy * dy < (long)splash * splash) damage += shell.Damage;
                }
            }
            int segment = 0;
            for (int step = 0; step <= 8; step++)
            {
                double time = duration * step / 8;
                if (time < ready) continue;
                var (px, py) = SampleObjectiveRoute(route, time, ref segment);
                if (ZAiGeometry.DistanceSquared(fort, px, py) > (long)range * range || !fort.FortGunCanReach(px, py)) continue;
                damage += shell.Damage * (mortar && duration > 0 && (x != unit.CenterX || y != unit.CenterY) ? .65 : 1);
                ready = time + reload;
            }
            return damage;
        }

        bool TrySuppressFortGuard(ZObject unit, ZObject fort, int x, int y)
        {
            if (level < ZBotDifficulty.Skilled || !unit.HasExplosives()) return false;
            ZObject target = null;
            double best = 0;
            foreach (var guard in enemies)
            {
                if (guard.Kind != ZKind.Cannon || !world.AreAllied(guard.Owner, fort.Owner) ||
                    !GuardsGate(guard, fort, x, y) || !unit.CanAttackObject(guard) ||
                    !unit.WithinAttackRadius(guard) || !SafeShot(unit, guard)) continue;
                double score = Engagement(unit, guard, assessDuel: false);
                if (score <= Math.Max(1, best)) continue;
                best = score;
                target = guard;
            }
            return target != null && Issue(unit, target, WpMode.Attack, reason: "Suppress fort turret");
        }
    }
}

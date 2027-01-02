using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenZ.Multiplayer;

namespace OpenZ.Sim
{
    public enum DuelAiStatus { None, IdleWarning, Ordered, CoolingDown }

    public partial class ZObject
    {
        public DuelAiStatus AiHelpStatus;
        public Team AiHelpFactoryFor { get; internal set; } = Team.Neutral;
        internal double AiHelpNextOrder;
    }

    public enum DuelOrderKind { Waypoints, Stop, Hold, Patrol, Build, Queue, CancelQueue, Repeat, Rally, Eject, PlaceCannon, StopBuild, RepeatQueue, ShuttleKick, RestartBuild, BuildShortcut, StopBuildKeepQueue, QueryMoveRoute }

    [Serializable]
    public sealed class DuelOrder
    {
        // No team field: the server derives the team from the authenticated connection.
        public long Sequence;
        public DuelOrderKind Kind;
        public int ObjectId, X, Y, Index;
        public string Unit;
        public bool Enabled;
        public ZWaypoint[] Points = Array.Empty<ZWaypoint>();
    }

    /// <summary>Host-only command acceptance. A receiver is bound permanently to one player's seat.</summary>
    public sealed class DuelOrderReceiver
    {
        const int OrdersPerSecond = 200;
        readonly ZWorld world;
        readonly Team team;
        readonly List<DuelOrder> openingOrders = new List<DuelOrder>();
        long lastSequence;
        double windowStart;
        int windowCount;
        internal const int MaxMoveRoutePoints = 64, MoveRouteHeaderBytes = 8, MoveRoutePointBytes = 8;
        double lastMoveRoute = -1;
        public DuelOrderReceiver(ZWorld world, int slot)
            : this(world, slot == 0 ? Team.Red : slot == 1 ? Team.Blue : throw new ArgumentOutOfRangeException(nameof(slot))) { }

        internal DuelOrderReceiver(ZWorld world, Team team)
        {
            this.world = world ?? throw new ArgumentNullException(nameof(world));
            if (team == Team.Neutral || (team != Team.Red && team != Team.Blue &&
                (!world.Map.skirmish || !world.Objects.Any(o => o.IsFort && o.Owner == team))))
                throw new ArgumentOutOfRangeException(nameof(team));
            this.team = team;
        }

        public bool QueueOpeningOrder(DuelOrder order)
        {
            if (openingOrders.Count >= OrdersPerSecond || !ValidPayload(order)) return false;
            openingOrders.Add(order);
            return true;
        }

        public void ReleaseOpeningOrders()
        {
            foreach (var order in openingOrders) Execute(order);
            openingOrders.Clear();
            windowCount = 0;
        }

        static bool ValidPayload(DuelOrder order) => order != null && order.Kind != DuelOrderKind.QueryMoveRoute &&
            Enum.IsDefined(typeof(DuelOrderKind), order.Kind) &&
            order.Points != null && order.Points.Length <= 64 && (order.Unit == null || order.Unit.Length <= 64);

        internal bool SendMoveRoute(DuelOrder order, IDuelPeer peer)
        {
            if (order?.Kind != DuelOrderKind.QueryMoveRoute || world.DuelIsReplica || world.GameOver ||
                world.Time - lastMoveRoute < .20) return false;
            lastMoveRoute = world.Time;
            var unit = world.Get(order.ObjectId);
            if (unit == null || unit.Owner != team || unit.Destroyed || unit.KillAt >= 0) return false;

            var remaining = unit.PathPoints;
            int count = world.Pathing.TravelTimeRouting && unit.HasActiveMoveRoute
                ? 1 + Math.Min(remaining?.Count ?? 0, MaxMoveRoutePoints - 1) : 0;
            using var payload = new MemoryStream(MoveRouteHeaderBytes + count * MoveRoutePointBytes);
            using var writer = new BinaryWriter(payload);
            writer.Write(unit.Id);
            writer.Write(order.Index);
            if (count > 0)
            {
                var target = unit.CurrentTarget;
                writer.Write(target.x);
                writer.Write(target.y);
                for (int i = 0; i < count - 1; i++)
                {
                    writer.Write(remaining[i].x);
                    writer.Write(remaining[i].y);
                }
            }
            // Only the authenticated requesting owner receives the host's route.
            return peer.Send(new DuelPacket(DuelMessage.MoveRoute, payload.ToArray()));
        }

        public bool Execute(DuelOrder order)
        {
            if (world.DuelIsReplica || world.GameOver || !ValidPayload(order) || order.Sequence <= lastSequence) return false;
            // Server simulation clock; clients cannot reset their own rate limit.
            if (world.Time - windowStart >= 1) { windowStart = world.Time; windowCount = 0; }
            if (++windowCount > OrdersPerSecond) return false;
            lastSequence = order.Sequence;
            var o = world.Get(order.ObjectId);
            if (o == null || o.Owner != team || o.Destroyed || o.KillAt >= 0) return false;
            foreach (var p in order.Points)
                if (!Enum.IsDefined(typeof(WpMode), p.mode) || !OnMap(p.x, p.y)) return false;
            switch (order.Kind)
            {
                case DuelOrderKind.Waypoints: return world.SendWaypoints(team, o, order.Points);
                case DuelOrderKind.Stop: return world.SendStop(team, o);
                case DuelOrderKind.Hold: return world.SendHold(team, o);
                case DuelOrderKind.Patrol: return OnMap(order.X, order.Y) && world.SendPatrol(team, o, order.X, order.Y);
                case DuelOrderKind.Build: return world.StartBuilding(team, o, order.Unit);
                case DuelOrderKind.RestartBuild: return world.RestartBuilding(team, o, order.Unit);
                case DuelOrderKind.BuildShortcut: return world.BuildShortcut(team, o, order.Unit);
                case DuelOrderKind.StopBuild: return world.StopBuilding(team, o);
                case DuelOrderKind.StopBuildKeepQueue: return world.StopBuilding(team, o, false);
                case DuelOrderKind.Queue: return world.AddBuildingQueue(team, o, order.Unit);
                case DuelOrderKind.CancelQueue: return world.CancelBuildingQueue(team, o, order.Index, order.Unit);
                case DuelOrderKind.Repeat: return world.SetBuildingRepeat(team, o, order.Enabled);
                case DuelOrderKind.RepeatQueue: return world.SetBuildingRepeatQueue(team, o, order.Enabled);
                case DuelOrderKind.ShuttleKick: return world.ShuttleKickOrder(team, o);
                case DuelOrderKind.Rally: return world.SetRallyPoints(team, o, order.Points);
                case DuelOrderKind.Eject: return world.Eject(team, o);
                case DuelOrderKind.PlaceCannon:
                    return OnMap(order.X * 16L, order.Y * 16L) && world.PlaceCannon(team, o, order.X, order.Y, order.Index) != null;
                default: return false;
            }

        }
        bool OnMap(long x, long y) => x >= 0 && y >= 0 && x < world.Map.WidthPix && y < world.Map.HeightPix;
    }

    public sealed partial class ZWorld
    {
        DuelRules duelRules;
        ZBot duelAiHelper;
        readonly List<ZObject> duelAiReady = new List<ZObject>();
        readonly List<ZObject> duelAiOffered = new List<ZObject>();
        double nextDuelAiCheck;
        HashSet<string> soloAllowedUnits;
        bool soloRosterConfigured;
        bool soloExcludeMammoth, soloExcludeBizon;
        readonly double[] duelTerritoryReduction = new double[2];
        readonly double[] duelFortReduction = new double[2];
        public bool DuelIsReplica { get; private set; }
        public Func<DuelOrder, bool> DuelForward;
        internal bool DuelOrdersPaused { get; set; }
        public bool DuelDefersOrders => DuelIsReplica || DuelForward != null || DuelOrdersPaused;
        internal bool DuelSend(Team team, ZObject unit, DuelOrder order)
        {
            if (DuelOrdersPaused || unit == null || unit.Owner != team || unit.Destroyed || GameOver || DuelForward == null) return false;
            order.ObjectId = unit.Id; return DuelForward(order);
        }
        internal bool HasDuelRules => duelRules != null;
        public DuelRules DuelConfiguration => duelRules?.Copy();
        internal bool DuelNerfedHowitzers => duelRules?.NerfedHowitzers == true || skirmishRules?.NerfedHowitzers == true;
        // Zod Engine rolls (rand() % 32) - 16 per axis. The lobby rule widens
        // that spread to 125% of the Zod howitzer's 40 px blast radius.
        internal const int StandardShellScatter = 16;
        internal HowitzerSpread? HowitzerUnprecision { get; set; }
        internal int ShellScatter(string type) => type == "howitzer" && DuelNerfedHowitzers ? 50 : StandardShellScatter;

        internal bool UsesHowitzerSpread(string type) => type == "howitzer" && HowitzerUnprecision.HasValue &&
            (HowitzerUnprecision != HowitzerSpread.Off || !DuelNerfedHowitzers);

        internal int HowitzerScatterRadius(string type) => UsesHowitzerSpread(type) ? HowitzerUnprecision switch
        {
            HowitzerSpread.Medium => 14,
            HowitzerSpread.High => 22,
            HowitzerSpread.VeryHigh => 32,
            _ => 0
        } : 0;

        internal void ScatterHowitzerShot(ref int x, ref int y)
        {
            int radius = HowitzerScatterRadius("howitzer");
            if (radius == 0) return;
            int exact = HowitzerUnprecision switch
            {
                HowitzerSpread.Medium => 35,
                HowitzerSpread.High => 8,
                _ => 2
            };
            if (Rng.Next(100) < exact) return;

            // Subtract independent uniform draws on each axis for a symmetric, centre-weighted spread.
            int dx, dy, limit = radius * radius;
            do
            {
                dx = Rng.Next(radius + 1) - Rng.Next(radius + 1);
                dy = Rng.Next(radius + 1) - Rng.Next(radius + 1);
            }
            while (dx * dx + dy * dy > limit || (dx == 0 && dy == 0));
            x += dx;
            y += dy;
        }

        public RadarLossRule DuelRadarLoss => duelRules?.RadarLoss ?? skirmishRules?.RadarLoss ?? RadarLossRule.Off;
        int soloIdleSeconds, soloFactoryMode;
        internal void ConfigureSoloAiHelp(Team player, int idleSeconds, int factoryMode)
        {
            if (DuelIsReplica || duelRules != null || skirmishRules != null || player == Team.Neutral) return;
            soloIdleSeconds = idleSeconds is 15 or 30 ? idleSeconds : 0;
            soloFactoryMode = factoryMode is 1 or 2 ? factoryMode : 0;
            duelAiHelper = soloIdleSeconds > 0 || soloFactoryMode == 1 ? new ZBot(this, player, 439) : null;
            soloHelpTeam = player;
        }
        Team soloHelpTeam = Team.Neutral;
        public bool DuelAiIdleHelp => soloIdleSeconds > 0 || duelRules?.AppliesPlayerBalancing == true && duelRules.AiIdleSeconds > 0 ||
            skirmishRules?.AiIdleSeconds.Any(seconds => seconds > 0) == true;
        readonly ZBot[] skirmishAiHelpers = new ZBot[8];
        public bool DuelAllowsUnit(string type)
        {
            if (duelRules != null) return duelRules.Allows(type);
            if (type == ZBigTanks.Mammoth) return !soloExcludeMammoth;
            if (type == ZBigTanks.Bizon) return !soloExcludeBizon;
            return soloAllowedUnits == null || soloAllowedUnits.Contains(type);
        }
        /// <summary>Solo roster only: preserve campaign production, difficulty, bots and combat profiles.</summary>
        public void ConfigureSoloUnits(IEnumerable<string> types, bool excludeMammoth = false, bool excludeBizon = false, bool classicMissileLauncher = false, bool useHeavy1996 = false)
        {
            if (Time != 0 || duelRules != null || soloRosterConfigured) throw new InvalidOperationException("Configure a fresh solo world only.");
            var selection = new HashSet<string>(StringComparer.Ordinal);
            foreach (string type in types ?? throw new ArgumentNullException(nameof(types)))
                if (!DuelUnitRoster.Known(type) || !selection.Add(type)) throw new ArgumentException("Unknown or duplicate solo unit.");
            soloRosterConfigured = true;
            UseHeavy1996 = useHeavy1996 && selection.Contains(DuelUnitRoster.Heavy);
            ClassicMissileLauncher = classicMissileLauncher && selection.Contains(DuelUnitRoster.MissileLauncher);
            soloExcludeMammoth = excludeMammoth;
            soloExcludeBizon = excludeBizon;
            if (!selection.SetEquals(DuelUnitRoster.All)) soloAllowedUnits = selection;
            if (soloAllowedUnits == null && !soloExcludeMammoth && !soloExcludeBizon) return;
            foreach (var unit in Objects.ToArray())
                if (unit.IsUnit && !DuelAllowsUnit(unit.IsHero ? "heroes" : unit.Type)) DeleteObject(unit);
            FortDoorGuns.RemoveAll(unit => !DuelAllowsUnit(unit.Type));
            FilterProductionRoster();
        }
        public static ZBehaviorProfile DuelProfile(string encoded, ZBehaviorFamily family)
        {
            var profile = string.IsNullOrEmpty(encoded) ? new ZBehaviorProfile { family = family, name = "OpenZ Native", id = "native" } : ZBehaviorProfile.Decode(encoded);
            if (profile.family != family) throw new ArgumentException("Incorrect dynamics family.");
            return profile;
        }
        public System.Collections.Generic.IReadOnlyList<string> ProductionUnits(ZObject building)
        {
            var list = ZBuildLists.For(building);
            if (duelRules == null && soloAllowedUnits == null && !soloExcludeMammoth && !soloExcludeBizon) return list;
            var filtered = new List<string>(); foreach (string type in list) if (DuelAllowsUnit(type)) filtered.Add(type);
            return filtered;
        }

        /// <summary>Call once after map creation, before the first simulation tick.</summary>
        public void ConfigureDuel(DuelRules rules, bool replica)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            rules.Validate();
            if (Time != 0 || duelRules != null || soloRosterConfigured) throw new InvalidOperationException("Configure a fresh world only.");
            var tanks = DuelProfile(rules.TankDynamics, ZBehaviorFamily.Tanks);
            var robots = DuelProfile(rules.RobotDynamics, ZBehaviorFamily.Robots);
            SetBehavior(tanks); SetBehavior(robots);
            duelRules = rules.Copy(); DuelIsReplica = replica;
            MoveSpeed1996 = !rules.DisableMoveSpeed1996;
            GhillieEnabled = rules.SniperGhillie;
            ApplyFortDefense(rules.OpenZFortDefense);
            HowitzerUnprecision = rules.HowitzerUnprecision;
            ReplaceFortTurrets = rules.ReplaceFortTurrets;
            NoFortMissiles = rules.NoFortMissiles;
            FortMissileNerf1996 = rules.FortMissileNerf1996;
            UseHeavy1996 = rules.UseHeavy1996 && rules.Allows(DuelUnitRoster.Heavy);
            ClassicMissileLauncher = rules.ClassicMissileLauncher && rules.Allows(DuelUnitRoster.MissileLauncher);
            Bots.Clear(); Array.Clear(TechBonus, 0, TechBonus.Length);
            if (!replica && rules.AppliesPlayerBalancing && (rules.AiIdleSeconds > 0 || rules.AiManageProduction))
                duelAiHelper = new ZBot(this, rules.HandicapSlot == 0 ? Team.Red : Team.Blue, 439);
            ApplyDuelFactoryTech();
            DuelUpdateFortBonus();
            FilterProductionRoster();
        }

        internal void ConfigureSkirmishReplica()
        {
            if (!Map.skirmish || Time != 0 || DuelIsReplica || duelRules != null || Bots.Count != 0)
                throw new InvalidOperationException("A skirmish replica requires a fresh skirmish battlefield.");
            DuelIsReplica = true;
        }

        public int MapFactoryTech(string factoryType) =>
            Objects.Where(o => o.Type == factoryType).Select(o => o.Level + 1).DefaultIfEmpty(0).Max();

        void ApplyDuelFactoryTech() => ApplyMapFactoryTech(duelRules.VehicleTech, duelRules.RobotTech);

        internal bool UseNativeMapTech { get; private set; }

        internal void ApplySoloMapTech(int vehicleTech, int robotTech, bool native, int fortTech = 0)
        {
            UseNativeMapTech = native;
            ApplyMapFactoryTech(vehicleTech, robotTech, fortTech);
        }

        internal void ApplyMapFactoryTech(int vehicleTech, int robotTech, int fortTech = 0)
        {
            int vehicleDefault = MapFactoryTech("vehicle_factory"), robotDefault = MapFactoryTech("robot_factory");
            bool vehicles = vehicleTech > 0 && vehicleDefault > 0, robots = robotTech > 0 && robotDefault > 0;
            foreach (var building in Objects)
            {
                if (building.IsFort && (fortTech > 0 || vehicles)) building.Level = (fortTech > 0 ? fortTech : vehicleTech) - 1;
                else if (vehicles && building.Type == "vehicle_factory")
                    building.Level = Math.Max(0, building.Level + vehicleTech - vehicleDefault);
                else if (robots && building.Type == "robot_factory")
                    building.Level = Math.Max(0, building.Level + robotTech - robotDefault);
            }
        }

        internal void UpdateDuelAiHelp()
        {
            if (!DuelAiIdleHelp || DuelIsReplica || GameOver || Time < nextDuelAiCheck) return;
            nextDuelAiCheck = Time + .2;
            foreach (var unit in Objects)
            {
                int seat = (int)unit.Owner - 1;
                int idleSeconds = skirmishRules != null ? (uint)seat < 8 ? skirmishRules.AiIdleSeconds[seat] : 0 :
                    duelAiHelper != null && unit.Owner == duelAiHelper.Team ? (duelRules?.AiIdleSeconds ?? soloIdleSeconds) : 0;
                bool eligible = idleSeconds > 0 && unit.IsMobile && unit.CanMove && !unit.Destroyed &&
                    unit.KillAt < 0 && !unit.IsMinion && !unit.IsShuttle && !unit.IsFortDefender && !unit.HoldPosition && !unit.Patrolling;
                if (!eligible)
                {
                    unit.AiHelpStatus = DuelAiStatus.None;
                    unit.AiHelpNextOrder = 0;
                    continue;
                }
                bool busy = unit.Waypoints.Count > 0 || unit.IsMoving || unit.AttackObject != null;
                if (busy)
                {
                    if (unit.AiHelpStatus == DuelAiStatus.CoolingDown && Time < unit.AiHelpNextOrder) continue;
                    if (unit.AiHelpStatus != DuelAiStatus.Ordered) unit.AiHelpStatus = DuelAiStatus.None;
                    unit.AiHelpNextOrder = 0;
                    continue;
                }
                if (unit.AiHelpStatus == DuelAiStatus.Ordered)
                {
                    unit.AiHelpStatus = DuelAiStatus.CoolingDown;
                    unit.AiHelpNextOrder = Time + (idleSeconds == 15 ? 10 : 20);
                }
                if (unit.AiHelpNextOrder == 0) unit.AiHelpNextOrder = Time + idleSeconds;
                if (Time >= unit.AiHelpNextOrder)
                {
                    duelAiOffered.Add(unit);
                }
                else if (unit.AiHelpStatus != DuelAiStatus.CoolingDown && Time >= unit.AiHelpNextOrder - 5)
                    unit.AiHelpStatus = DuelAiStatus.IdleWarning;
            }
            if (duelAiOffered.Count == 0) return;
            foreach (var team in duelAiOffered.GroupBy(unit => unit.Owner))
            {
                duelAiReady.AddRange(team);
                AiHelper(team.Key).AssistIdleUnits(duelAiReady);
                int idleSeconds = skirmishRules == null ? (duelRules?.AiIdleSeconds ?? soloIdleSeconds) : skirmishRules.AiIdleSeconds[(int)team.Key - 1];
                foreach (var unit in team)
                {
                    unit.AiHelpStatus = unit.Waypoints.Count > 0 ? DuelAiStatus.Ordered : DuelAiStatus.None;
                    unit.AiHelpNextOrder = unit.Waypoints.Count > 0 ? 0 : Time + idleSeconds;
                }
                duelAiReady.Clear();
            }
            duelAiOffered.Clear();
        }

        ZBot AiHelper(Team owner)
        {
            if (skirmishRules == null) return duelAiHelper;
            int seat = (int)owner - 1;
            return skirmishAiHelpers[seat] ??= new ZBot(this, owner, 439 + seat);
        }

        static bool WeakProduction(string type) => type == "grunt" || type == "jeep" || type == "gatling";

        internal bool ApplyDuelAiBeforeCapture(ZObject building, Team capturingTeam)
        {
            var previousOwner = building.Owner;
            if (previousOwner == capturingTeam) return false;
            building.AiHelpFactoryFor = Team.Neutral;
            if (capturingTeam == Team.Neutral || building.Destroyed || !building.IsProducer || building.IsFort) return false;
            int mode = FactoryCaptureMode(previousOwner);
            if (mode == 2)
                return StopBuilding(previousOwner, building);
            if (mode != 1 || !WeakProduction(building.CurUnit)) return false;
            string pick = AiHelper(previousOwner).PickProduction(building);
            if (pick == null || WeakProduction(pick))
                pick = ProductionUnits(building).FirstOrDefault(type => !WeakProduction(type));
            if (pick == null || !RestartBuilding(previousOwner, building, pick)) return false;
            building.AiHelpFactoryFor = previousOwner;
            return true;
        }
        internal bool CanInheritProduction(ZObject building, Team capturingTeam)
        {
            if (building.Owner == capturingTeam || capturingTeam == Team.Neutral || !building.Building) return false;
            int mode = FactoryCaptureMode(building.Owner);
            return mode == 0 || mode == 1 && !WeakProduction(building.CurUnit);
        }

        int FactoryCaptureMode(Team previousOwner)
        {
            if (duelRules == null && skirmishRules == null) return previousOwner == soloHelpTeam ? soloFactoryMode : 0;
            int seat = (int)previousOwner - 1;
            return skirmishRules != null ? (uint)seat < 8 ? skirmishRules.AiFactoryCapture[seat] : 0 :
                duelRules?.AppliesPlayerBalancing == true && previousOwner == (duelRules.HandicapSlot == 0 ? Team.Red : Team.Blue)
                    ? (duelRules.AiCancelProduction ? 2 : duelRules.AiManageProduction ? 1 : 0) : 0;
        }

        void FilterProductionRoster()
        {
            foreach (var b in Objects) b.StoredCannons.RemoveAll(t => !DuelAllowsUnit(t));
            // The same neutral technology policy applies to both human seats.
            foreach (var b in Objects) if (b.IsProducer)
            {
                b.Queue.RemoveAll(t => !DuelAllowsUnit(t) || (duelRules != null && !ZBuildLists.InList(b, t)));
                if (b.CurUnit != null && (!DuelAllowsUnit(b.CurUnit) || (duelRules != null && !ZBuildLists.InList(b, b.CurUnit)))) { b.StopBuildingProduction(false); b.SetBuildingDefaultProduction(); }
                b.RecalcBuildTime();
            }
        }

        (double territory, double fort) DuelProductionReductions(Team team, double own, double other)
        {
            double lead = ZForceComparison.RelativePercent(own, other);
            double territory = duelRules.TerritoryTimeReduction(TeamFlagFraction(team), lead);
            if (duelRules.FortSpeedup <= 0)
                return (territory, duelRules.FortLoserReduction(own, other));
            if (lead >= 0) return (territory, 0);
            var opponent = team == Team.Red ? Team.Blue : Team.Red;
            double opponentReduction = duelRules.TerritoryTimeReduction(TeamFlagFraction(opponent), -lead);
            double speed = duelRules.FortCatchupSpeed(-lead, opponentReduction);
            double fortTime = Math.Min(1 - territory, 1 / speed);
            return (territory, 1 - fortTime / (1 - territory));
        }

        public double DuelFortLoserReduction(Team team)
        {
            if (duelRules?.UsesDynamicProduction != true || (team != Team.Red && team != Team.Blue)) return 0;
            if (!DuelIsReplica) return duelFortReduction[team == Team.Red ? 0 : 1];
            return DuelProductionReductions(team, MilitaryValue(team), MilitaryValue(team == Team.Red ? Team.Blue : Team.Red)).fort;
        }

        internal void DuelUpdateFortBonus()
        {
            if (HasSkirmishProduction) { UpdateSkirmishProduction(); return; }
            if (duelRules?.UsesDynamicProduction != true || DuelIsReplica) return;
            double red = MilitaryValue(Team.Red), blue = MilitaryValue(Team.Blue);
            for (int slot = 0; slot < 2; slot++)
            {
                Team team = slot == 0 ? Team.Red : Team.Blue;
                var (territory, fort) = DuelProductionReductions(team, slot == 0 ? red : blue, slot == 0 ? blue : red);
                bool territoryChanged = Math.Abs(territory - duelTerritoryReduction[slot]) > .0000001;
                bool fortChanged = Math.Abs(fort - duelFortReduction[slot]) > .0000001;
                if (!territoryChanged && !fortChanged) continue;
                duelTerritoryReduction[slot] = territory;
                duelFortReduction[slot] = fort;
                foreach (var building in Objects)
                    if (building.IsProducer && building.Owner == team && !building.Destroyed && building.Building &&
                        building.CurUnit != null && (territoryChanged || building.IsFort))
                        building.DuelUpdateProductionTime(building.ProductionProgress);
            }
        }

        internal double DuelBuildSeconds(ZObject building, int seconds)
        {
            if (HasSkirmishProduction) return SkirmishBuildSeconds(building, seconds);
            if (duelRules == null) throw new InvalidOperationException("Not a duel world.");
            int slot = building.Owner == Team.Blue ? 1 : 0;
            bool hasTeam = building.Owner == Team.Red || building.Owner == Team.Blue;
            double territory = hasTeam && duelRules.UsesDynamicProduction && !DuelIsReplica
                ? duelTerritoryReduction[slot]
                : duelRules.TerritoryTimeReduction(Math.Max(0, Math.Min(1, building.ZoneOwnage)), 0);
            double fort = building.IsFort && hasTeam ? duelFortReduction[slot] : 0;
            double health = building.MaxHealth > 0 ? Math.Max(0, Math.Min(1, (double)building.Health / building.MaxHealth)) : 1;
            double armyDuration = (duelRules.AppliesPlayerBalancing && duelRules.HandicapSlot == slot ? duelRules.Handicap : duelRules.Common).BuildDuration;
            return Math.Max(duelRules.MinimumBuildSeconds, seconds * (1 - territory) * (1 - fort) * (1 + 1.25 * (1 - health)) * armyDuration);
        }
    }

    public partial class ZObject
    {
        // Called only by the small production hook installed into the original game.
        internal bool DuelResetZoneBuildTime(double fraction)
        {
            if (World?.HasSkirmishProduction == true) { ZoneOwnage = fraction; return true; }
            if (World == null || !World.HasDuelRules) return false;
            if (ZoneOwnage == fraction) return true;
            double progress = ProductionProgress;
            ZoneOwnage = fraction;
            if (IsProducer && CurUnit != null && Building) DuelUpdateProductionTime(progress);
            return true;
        }

        internal void DuelUpdateProductionTime(double progress)
        {
            double duration = World.DuelBuildSeconds(this, World.S.Unit(CurUnit)?.build_time ?? 0);
            BInit = World.Time - progress * duration;
            BFinal = BInit + duration;
        }
    }
}

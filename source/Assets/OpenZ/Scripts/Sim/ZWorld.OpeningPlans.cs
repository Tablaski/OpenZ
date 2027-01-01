using System.Linq;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        // Apply the authored delta before pathfinding, zone binding and object creation.
        // Old replays and unchanged maps always keep their original grid.
        internal ZMapData.Obj[] OriginalOpeningObjects { get; private set; }
        internal bool ManualOpening => OriginalOpeningObjects != null;
        internal string OpeningSource { get; private set; } = "None";

        static uint ManualSignature(ZMapData map)
        {
            uint h = 2166136261;
            void Add(int v) => h = unchecked((h ^ (uint)v) * 16777619);
            Add(map.width); Add(map.height);
            foreach (int tile in map.tiles) Add(tile);
            foreach (int c in map.classes) Add(c);
            foreach (var zone in map.zones) { Add(zone.x); Add(zone.y); Add(zone.w); Add(zone.h); }
            foreach (var o in map.objects)
            {
                foreach (char c in o.kind) Add(c);
                Add(o.x); Add(o.y); Add((int)ZMapData.ParseOwner(o.owner));
                Add(o.blevel); Add(o.extra_links); Add(o.health_percent);
            }
            return h;
        }

        static void ApplyDelta(ZMapData map, int[] terrain, int[] sequence, ZMapData.Obj[] changes)
        {
            var objects = sequence.Select(i => i < 0 ? changes[-1-i] : map.objects[i]).ToList();
            for (int i = 0; i < terrain.Length; i += 3)
            {
                map.tiles[terrain[i]] = terrain[i+1];
                map.classes[terrain[i]] = terrain[i+2];
            }
            map.objects = objects;
        }

        // These edits change map objects (including buildings and flags) before the
        // simulation builds zones. Use fresh objects so scene binding can retire the originals.
        static bool LoadCampaignPatch(ZMapData map)
        {
            uint expected = map.file switch
            {
                "p02_bb_orig09.map" => 2067197043u,
                "p02_bb_orig11.map" => 1865413692u,
                "p02_bb_orig12.map" => 169100724u,
                "p02_bb_orig13.map" => 530019002u,
                "p02_bb_orig15.map" => 489338075u,
                "p02_bb_orig16.map" => 1788731737u,
                _ => 0u
            };
            if (expected == 0 || ManualSignature(map) != expected) return false;

            // Coordinates are top-left tiles, as in the original grid.
            var result = map.objects.ToList();
            void Edit(string kind, int x, int y, int toX, int toY, string type = null,
                int id = -1, string owner = null, bool copy = false)
            {
                int index = map.objects.FindIndex(o => o.kind == kind && o.x == x && o.y == y);
                var from = map.objects[index];
                var to = new ZMapData.Obj
                {
                    kind = type ?? kind, ot = from.ot, oid = id < 0 ? from.oid : id,
                    x = toX, y = toY, owner = owner ?? from.owner, blevel = from.blevel,
                    extra_links = from.extra_links, health_percent = from.health_percent
                };
                if (copy) result.Add(to);
                else result[index] = to;
            }

            switch (map.file)
            {
                case "p02_bb_orig09.map": // Slippery Jim
                    Edit("cannon:gatling", 45, 79, 45, 79, "cannon:gun", 1);
                    Edit("cannon:gun", 41, 30, 41, 30, owner: "null");
                    Edit("cannon:gun", 55, 30, 53, 41, owner: "null");
                    Edit("building:radar", 61, 78, 80, 39);
                    break;
                case "p02_bb_orig11.map": // Chilly Willy
                    Edit("building:vehicle_factory", 39, 9, 39, 9, "building:robot_factory", 4);
                    Edit("cannon:gun", 59, 71, 59, 71, "cannon:howitzer", 2);
                    Edit("vehicle:medium", 64, 16, 64, 16, "vehicle:apc", 4);
                    break;
                case "p02_bb_orig12.map": // Heavy Metal
                    Edit("cannon:gun", 41, 102, 41, 102, "cannon:howitzer", 2);
                    Edit("cannon:gun", 47, 102, 47, 102, "cannon:howitzer", 2);
                    Edit("cannon:gun", 42, 45, 57, 68);
                    Edit("cannon:howitzer", 12, 31, 76, 77, copy: true);
                    break;
                case "p02_bb_orig13.map": // Hot n Steamy
                    Edit("map_item:flag", 14, 71, 14, 64);
                    Edit("building:radar", 81, 26, 20, 12);
                    Edit("cannon:gun", 74, 97, 74, 97, "cannon:howitzer", 2);
                    Edit("cannon:gun", 80, 97, 80, 97, "cannon:howitzer", 2);
                    Edit("cannon:howitzer", 83, 49, 77, 74);
                    break;
                case "p02_bb_orig15.map": // Swamp Fever
                    Edit("vehicle:crane", 100, 41, 89, 90);
                    Edit("map_item:flag", 20, 61, 20, 58);
                    // Both batteries use MountHomeBatteries after the door guns are known.
                    Edit("cannon:gun", 60, 60, 60, 60, "cannon:howitzer", 2);
                    Edit("cannon:gun", 66, 60, 66, 60, "cannon:howitzer", 2);
                    break;
                case "p02_bb_orig16.map": // The Jungle
                    Edit("robot:sniper", 45, 109, 59, 111, copy: true);
                    Edit("cannon:howitzer", 63, 42, 63, 81);
                    // Match Blue's door missile so Hard uses the same slot.
                    Edit("cannon:gun", 54, 109, 54, 109, "cannon:missile_cannon", 3);
                    Edit("cannon:howitzer", 48, 109, 54, 112, copy: true);
                    break;
            }
            map.objects = result;
            return true;
        }

        // Only these two mangroves interrupt the mirrored fields of fire on the central road.
        internal bool OpeningClearsTree(string uid) =>
            ManualOpening && Map.file == "p02_bb_orig16.map" &&
            (uid == "SWP_Mangrove_22" || uid == "SWP_Mangrove_47");

        void PrepareManualOpening()
        {
            if (Map.aiMap || !IsOpeningDuel) return;
            var original = Map.objects;
            bool campaign = LoadCampaignPatch(Map);
            if (!campaign && !LoadManualOpening(Map)) return;
            OriginalOpeningObjects = original.ToArray();
            OpeningSource = campaign ? "FixedPatch" : "Manual";
            OpeningPlanResult = "Applied";
            openingSurveyed = true;
        }

        // Additions to verified fixed layouts only. Coordinates come from the offline
        // opening survey. Keep the source grid intact for OFF and scene binding.
        void CompleteFixedArmies(bool preserveTurrets = false)
        {
            bool Allowed(string type) => DuelAllowsUnit(type) && (skirmishRules == null || skirmishRules.Allows(type));
            switch (Map.file)
            {
                case "p02_bb_orig29_fixed.map":
                    if (Allowed("psycho")) CreateRobotGroup("psycho", 1832, 456, Team.Blue);
                    break;
                case "p02_bb_orig20.map":
                    if (Allowed("sniper")) CreateRobotGroup("sniper", 280, 1544, Team.Red);
                    if (Allowed("psycho")) CreateRobotGroup("psycho", 1720, 536, Team.Blue);
                    break;
                case "p02_bb_orig25_fixed.map":
                    if (Allowed("sniper")) CreateRobotGroup("sniper", 984, 1224, Team.Red);
                    if (Allowed("laser")) CreateRobotGroup("laser", 936, 776, Team.Blue);
                    break;
                case "p02_bb_orig26_fixed.map":
                    if (Allowed("pyro")) CreateRobotGroup("pyro", 1784, 1192, Team.Red);
                    if (Allowed("laser")) CreateRobotGroup("laser", 376, 728, Team.Blue);
                    if (Allowed("medium"))
                    {
                        CreateObject("vehicle", "medium", 336, 720, Team.Blue);
                        // Match the existing empty Medium near Blue as well as the crewed one near Red.
                        CreateObject("vehicle", "medium", 1648, 1232, Team.Neutral);
                    }
                    break;
                case "p02_bb_orig30_fixed.map":
                    if (Allowed("laser")) CreateRobotGroup("laser", 1480, 1000, Team.Red);
                    if (Allowed("grunt")) CreateRobotGroup("grunt", 760, 1032, Team.Blue);
                    break;
            }

            // Hard can replace unlike door weapons on otherwise equal batteries.
            if (preserveTurrets || FortDoorGuns.Count != 2) return;
            var red = Objects.FirstOrDefault(o => o.IsFort && o.Owner == Team.Red);
            var blue = Objects.FirstOrDefault(o => o.IsFort && o.Owner == Team.Blue);
            if (red == null || blue == null) return;
            foreach (string type in new[] { FortDoorGunType, "howitzer" })
            {
                if (!Allowed(type)) continue;
                int delta = Objects.Count(o => o.IsTowerGun && o.Owner == Team.Red && o.Type == type)
                    - Objects.Count(o => o.IsTowerGun && o.Owner == Team.Blue && o.Type == type);
                if (delta != 0) PlaceFortTurrets(delta > 0 ? blue : red, new[] { type }, 1);
            }
        }

        // Imported maps and Hard starts may already exceed the territory limit.
        // Keep the gun, crew and condition. Prefer moving an unclaimed field piece.
        void EnforceOpeningCannonLimit()
        {
            var guns = Objects.Where(o => o.Kind == ZKind.Cannon && !o.Destroyed && o.ZoneIndex >= 0).ToArray();
            foreach (var group in guns.GroupBy(o => o.ZoneIndex).ToArray())
            {
                int excess = group.Count() - ZObject.MAX_STORED_CANNONS;
                if (excess <= 0) continue;
                foreach (var gun in group.OrderBy(o => o.IsTowerGun).ThenBy(o => o.Owner != Team.Neutral)
                    .ThenByDescending(o => o.Id).Take(excess))
                {
                    int best = int.MaxValue, bx = 0, by = 0, zone = -1;
                    foreach (var z in Zones)
                    {
                        if (guns.Count(o => o.ZoneIndex == z.Id) >= ZObject.MAX_STORED_CANNONS) continue;
                        for (int y = z.Y + 16; y <= z.Y + z.H - 48; y += 16)
                        for (int x = z.X + 16; x <= z.X + z.W - 48; x += 16)
                        {
                            int dx = x - gun.LocX, dy = y - gun.LocY, d = dx * dx + dy * dy;
                            if (d >= best || GetZoneIndex(x, y) != z.Id || !OpeningGunGround(x, y)) continue;
                            best = d; bx = x; by = y; zone = z.Id;
                        }
                    }
                    if (zone < 0) throw new System.InvalidOperationException("No legal territory for excess cannon on " + Map.file);
                    gun.SetCords(bx, by);
                    gun.ZoneIndex = zone;
                    gun.Ejectable = true;
                }
            }
        }

        bool OpeningGunGround(int x, int y)
        {
            for (int ty = y / 16; ty < y / 16 + 2; ty++)
            for (int tx = x / 16; tx < x / 16 + 2; tx++)
            {
                var c = Map.ClassAt(tx, ty);
                if ((c != ZClass.Ground && c != ZClass.Road) || !Path.TilePassable(tx, ty, false)) return false;
            }
            return !Objects.Any(o => !o.Destroyed && WithinSelection(o, x, x + 32, y, y + 32));
        }

        // An owned home battery uses the same mounts and power order as the lobby.
        // Leave forward emplacements in other territories alone.
        void MountHomeBatteries()
        {
            foreach (var fort in Objects.Where(o => o.IsFort && !o.Destroyed && o.Owner != Team.Neutral && o.ZoneIndex >= 0))
            {
                var guns = Objects.Where(o => o.Kind == ZKind.Cannon && !o.Destroyed &&
                    o.Owner == fort.Owner && o.ZoneIndex == fort.ZoneIndex)
                    .OrderByDescending(o => FortTurretPower(o.Type)).ThenBy(o => o.Id).ToArray();
                if (guns.All(o => o.IsTowerGun)) continue;
                fort.GetCreationMovePoint(out _, out int gateY);
                var mounts = FortTurretMounts(Map, fort.LocX, fort.LocY, gateY < fort.LocY,
                    Objects.Where(o => o.IsBridge && !o.Destroyed).Select(o => (o.LocX, o.LocY, o.WidthPix, o.HeightPix)))
                    .Where(p => GetZoneIndex(p.x, p.y) == fort.ZoneIndex &&
                        !Objects.Any(o => o.IsUnit && !o.Destroyed && !guns.Contains(o) &&
                            WithinSelection(o, p.x, p.x + 32, p.y, p.y + 32))).ToArray();
                if (mounts.Length < guns.Length) continue;
                for (int i = 0; i < guns.Length; i++)
                {
                    guns[i].SetCords(mounts[i].x, mounts[i].y);
                    guns[i].Ejectable = false;
                }
            }
        }

        // Match the effective opening. A closed seat or a changed grid invalidates the plan.
        internal uint OpeningKey(bool fixedReference = false)
        {
            uint key = 2166136261;
            void Mix(int value) => key = unchecked((key ^ (uint)value) * 16777619);
            Mix(Map.width); Mix(Map.height);
            foreach (int tile in Map.classes) Mix(tile);
            foreach (var o in Objects)
            {
                if (fixedReference && o == L10FortShuttle) continue;
                if (!o.IsUnit && !o.IsFort && !o.IsBridge && o.Type != "flag" && !o.IsDestroyableImpass && o.Kind != ZKind.Building) continue;
                foreach (char c in o.Type) Mix(c);
                int x = o.LocX, y = o.LocY;
                // Only reverse a recorded exit-lane move for matching. Never undo parking in the world.
                if (fixedReference && o.Kind == ZKind.Vehicle)
                    foreach (var move in ExitLaneMoves)
                        if (move.id == o.Id && move.type == o.Type &&
                            move.tx * ZConst.TILE == x && move.ty * ZConst.TILE == y)
                        {
                            x = move.fx * ZConst.TILE;
                            y = move.fy * ZConst.TILE;
                            break;
                        }
                Mix((int)o.Owner); Mix(x); Mix(y);
                Mix(o.Destroyed ? 1 : 0);
                if (!o.IsUnit) continue;
                Mix(o.IsMinion ? 1 : 0); Mix(o.IsTowerGun ? 1 : 0);
                if (o.IsRobot) Mix(o.MoveSpeed);
                if (o.CanBeEntered()) Mix(o.Health);
            }
            return key;
        }

        readonly struct Placement
        {
            internal readonly string Type;
            internal readonly int Owner, X, Y, Health, FromX, FromY;
            internal readonly bool Tower;
            internal Placement(string type, int owner, int x, int y, int health, bool tower, int fromX, int fromY)
            {
                Type = type; Owner = owner; X = x; Y = y; Health = health;
                Tower = tower; FromX = fromX; FromY = fromY;
            }
        }

        internal string OpeningPlanResult { get; set; } = "NotRequested";
        bool RejectOpening(string reason)
        {
            if (!openingSurveyed) OpeningPlanResult = reason;
            return false;
        }

        internal bool OpeningPlanApplied => openingSurveyed;

        // Use the authored seats, before the lobby removes closed forts.
        internal bool IsOpeningDuel => Map.objects
            .Where(o => o.Type == "fort_front" || o.Type == "fort_back")
            .Select(o => ZMapData.ParseOwner(o.owner)).Where(team => team != Team.Neutral)
            .Distinct().Take(3).Count() == 2;

        // One fixed patch per level. Accept only the reviewed initial inventories.
        // Door missiles already supplied by the game can replace or occupy a pad.
        static Placement[] FixedLevelPatch(string file, uint key)
        {
            var changes = new System.Collections.Generic.List<Placement>();
            void Add(string type, Team side, int x, int y, bool tower = false) =>
                changes.Add(new Placement(type, (int)side, x, y, 0, tower, -1, -1));
            void Pickup(string type, int hp, int x, int y, int fromX = -1, int fromY = -1) =>
                changes.Add(new Placement(type, 0, x, y, hp, false, fromX, fromY));

            switch (file)
            {
                case "p02_bb_orig04.map" when key is 3277995830u or 3579344438u or 867609745u:
                    if (key == 867609745u) Add("gatling", Team.Red, 624, 1520, true);
                    else Add("gatling", Team.Red, 720, 1472, true);
                    break;
                case "p02_bb_orig05.map" when key is 1481304262u or 3396729988u:
                    Pickup("gun", 3378, 976, 1392, 192, 1216);
                    if (key == 1481304262u) Add("gun", Team.Red, 960, 1008, true);
                    Add("gun", Team.Red, 864, 1056, true);
                    Pickup("gatling", 1756, 304, 1088);
                    break;
                case "p02_bb_orig06.map" when key is 1119100263u or 3608833937u:
                    Add("grunt", Team.Red, 664, 1480);
                    if (key == 1119100263u) Add("gun", Team.Red, 672, 1584, true);
                    break;
                case "p02_bb_orig07.map" when key is 2284161368u or 1052550367u:
                    Pickup("gun", 3378, 352, 1456, 224, 400);
                    Add("psycho", Team.Red, 664, 1368);
                    if (key == 1052550367u) Add("gun", Team.Red, 608, 1536, true);
                    break;
                case "p02_bb_orig08.map" when key is 3919128326u or 3888400836u:
                    Pickup("gun", 3378, 576, 1280, 512, 784);
                    Pickup("gun", 3378, 784, 1248, 912, 752);
                    Add("tough", Team.Red, 584, 1416);
                    Pickup("light", 3378, 672, 1280);
                    break;
                case "p02_bb_orig10.map" when key is 2277367837u or 275188347u:
                    // Keep the original empty Light. Each side gets a crewed and a recoverable tank.
                    Add("light", Team.Red, 464, 1360);
                    Pickup("light", 3378, 512, 144);
                    break;
                case "p02_bb_orig14.map" when key is 2281720773u or 2383204339u:
                    Pickup("gun", 3378, 1088, 1600, 800, 688);
                    Add("howitzer", Team.Red, 528, 1760, true);
                    Add("gun", Team.Blue, 976, 112, true);
                    if (key == 2281720773u)
                    {
                        Add("howitzer", Team.Red, 624, 1760, true);
                        Add("gun", Team.Blue, 1072, 112, true);
                    }
                    break;
                default: return null;
            }
            return changes.ToArray();
        }

        // Resolve every source before applying anything. Unreviewed or unmatched layouts stay unchanged.
        internal bool TryOpeningPlan(bool preserveTurrets = false)
        {
            if (Time != 0) return RejectOpening("AfterStart");
            if (DuelIsReplica) return RejectOpening("Replica");
            if (openingSurveyed) return false;
            if (!IsOpeningDuel) return RejectOpening("NotTwoAuthoredTeams");
            uint nativeSignature = NativeMapSignature(Map.file);
            if (nativeSignature != 0)
            {
                if (ManualSignature(Map) != nativeSignature) return RejectOpening("NativeLayoutMismatch");
                if (!preserveTurrets)
                {
                    MountHomeBatteries();
                    // On mixed native batteries Hard can replace an existing gun on one side
                    // and occupy a vacant pad on the other. Restore only that displaced model.
                    foreach (var door in FortDoorGuns)
                    {
                        string type = door.Source?.Type;
                        if (type == null || type == door.Type || !DuelAllowsUnit(type) ||
                            (skirmishRules != null && !skirmishRules.Allows(type))) continue;
                        var fort = Objects.FirstOrDefault(o => o.IsFort && o.Owner == door.Owner);
                        int own = Objects.Count(o => o.IsTowerGun && o.Owner == door.Owner && o.Type == type);
                        if (fort != null && Objects.Count(o => o.IsTowerGun && o.Owner != door.Owner &&
                            o.Owner != Team.Neutral && o.Type == type) > own)
                            PlaceFortTurrets(fort, new[] { type }, 1);
                    }
                }
                OpeningSource = "Native";
                OpeningPlanResult = "VerifiedNative";
                openingSurveyed = true;
                return true;
            }
            uint fixedSignature = FixedMapSignature(Map.file);
            if (fixedSignature != 0)
            {
                if (ManualSignature(Map) != fixedSignature) return RejectOpening("FixedLayoutMismatch");
                if (!preserveTurrets) MountHomeBatteries();
                CompleteFixedArmies(preserveTurrets);
                OpeningSource = "Manual";
                OpeningPlanResult = "AlreadyFixed";
                openingSurveyed = true;
                return true;
            }
            uint key = OpeningKey();
            var plan = FixedLevelPatch(Map.file, ExitLaneMoves.Count == 0 && L10FortShuttle == null
                ? key : OpeningKey(fixedReference: true));
            bool fixedLevel = plan != null;
            if (!fixedLevel && !ApprovedOpenings.TryGetValue((Map.file, key), out plan))
                return RejectOpening("NoMatchingApprovedLayout");
            var sources = new ZObject[plan.Length];
            for (int i = 0; i < plan.Length; i++)
            {
                var p = plan[i];
                if (!DuelAllowsUnit(p.Type) || (skirmishRules != null && !skirmishRules.Allows(p.Type))) return RejectOpening("UnitExcluded:" + p.Type);
                if (preserveTurrets && p.Tower) return RejectOpening("PreserveTurrets");
                if (fixedLevel && !p.Tower)
                {
                    int size = ZBuildLists.IsRobot(p.Type) ? ZConst.TILE : 2 * ZConst.TILE;
                    if (L10FortShuttle != null && WithinSelection(L10FortShuttle, p.X, p.X + size, p.Y, p.Y + size))
                        return RejectOpening("OccupiedByShuttle");
                    foreach (var move in ExitLaneMoves)
                    {
                        var parked = Get(move.id);
                        if (parked != null && WithinSelection(parked, p.X, p.X + size, p.Y, p.Y + size))
                            return RejectOpening("OccupiedByParkedVehicle");
                    }
                }
                if (p.FromX < 0) continue;
                sources[i] = Objects.FirstOrDefault(o => o.CanBeEntered() && !o.IsTowerGun && o.Owner == Team.Neutral && p.Owner == 0 && o.Type == p.Type &&
                    o.CenterX == p.FromX && o.CenterY == p.FromY && o.Health == p.Health);
                if (sources[i] == null || System.Array.IndexOf(sources, sources[i], 0, i) >= 0) return RejectOpening("MissingSource:" + p.Type);
            }
            for (int i = 0; i < plan.Length; i++)
            {
                var p = plan[i];
                var unit = sources[i];
                if (unit != null)
                {
                    unit.SetCords(p.X, p.Y);
                    unit.ZoneIndex = GetZoneIndex(p.X, p.Y);
                    unit.InitRealMoveSpeed(Map);
                }
                else if (ZBuildLists.IsRobot(p.Type)) CreateRobotGroup(p.Type, p.X, p.Y, (Team)p.Owner);
                else
                {
                    unit = CreateObject(ZBuildLists.IsCannon(p.Type) ? "cannon" : "vehicle", p.Type, p.X, p.Y, (Team)p.Owner);
                    if (p.Tower) unit.Ejectable = false;
                    if (p.Owner == 0) unit.Health = p.Health;
                }
            }
            OpeningSource = fixedLevel ? "FixedPatch" : "Automatic";
            EnforceOpeningCannonLimit();
            if (!preserveTurrets) MountHomeBatteries();
            openingSurveyed = true;
            OpeningPlanResult = "Applied";
            return true;
        }
    }
}

using System.Collections.Generic;

namespace OpenZ.Sim
{
    /// <summary>
    /// Gun ground rule (deviation DV80). The Zod placement rule (ZCore::CannonPlacable, zcore.cpp:637-676) tests the zone and the
    /// objects in the way and ends on an empty "is it all over good terrain?" step, so a stored gun could be put into a river or
    /// on top of impassable ground. OpenZ closes that step: the four tiles of the 2x2 spot must be plain ground or road. A fort
    /// tower spot is exempt (the gun stands on the fort). Ground sites must also be on the producer's connected land within
    /// its zone. ZWorld.CannonPlacable applies both checks to player orders, the placement overlay and AI orders.
    /// Also here: the reason why a spot is refused, for the player's notice. The yes or no always comes from CannonPlacable itself.
    /// </summary>
    public sealed partial class ZWorld
    {
        /// <summary>true (default): no gun on water or on impassable ground. false: the Zod rule (no terrain check).</summary>
        public static bool GunGroundRule = true;

        /// <summary>Why a spot takes no gun. Ok = CannonPlacable says yes.</summary>
        public enum GunSpot { Ok, NoZone, OutsideZone, Water, RoughGround, Blocked, NoGroundRoute }

        /// <summary>The 2x2 spot stands on plain ground or road only (always true with the rule off, and on a fort tower spot).</summary>
        public bool GunGroundOk(int tx, int ty)
        {
            if (!GunGroundRule) return true;
            bool jungle = IsOfficialJungleTerrain;
            bool ground = true;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    var c = Map.ClassAt(tx + i, ty + j);
                    if ((c != ZClass.Ground && c != ZClass.Road) || jungle && Path.IsJungleRavineFloor(tx + i, ty + j)) ground = false;
                }
            return ground || AreaIsFortTurret(tx, ty);                      // a fort tower spot: the gun stands on the fort, not on the ground
        }

        readonly Dictionary<int, (int Version, bool[] Tiles)> gunDeliveryGround = new();

        bool GunSiteReachable(ZObject building, ZZone zone, int tx, int ty)
        {
            if (!GunGroundRule) return true;
            int width = zone.W / ZConst.TILE;
            int left = zone.X / ZConst.TILE, top = zone.Y / ZConst.TILE;
            if (!gunDeliveryGround.TryGetValue(building.Id, out var cached) || cached.Version != Path.Version)
            {
                cached = (Path.Version, FindGunDeliveryGround(building, left, top, width, zone.H / ZConst.TILE));
                gunDeliveryGround[building.Id] = cached;
            }
            int tile = (ty - top) * width + tx - left;
            return (cached.Tiles[tile] && cached.Tiles[tile + 1] && cached.Tiles[tile + width] && cached.Tiles[tile + width + 1]) ||
                AreaIsFortTurret(tx, ty);
        }

        bool[] FindGunDeliveryGround(ZObject building, int left, int top, int width, int height)
        {
            var reached = new bool[width * height];
            if (!building.GetCreationMovePoint(out int exitX, out int exitY)) return reached;
            var queue = new Queue<int>();
            Visit(exitX / ZConst.TILE - left, exitY / ZConst.TILE - top);
            if (queue.Count == 0 && building.GetCreationPoint(out int startX, out int startY))
                Visit(startX / ZConst.TILE - left, startY / ZConst.TILE - top);
            while (queue.Count != 0)
            {
                int tile = queue.Dequeue();
                int x = tile % width, y = tile / width;
                Visit(x - 1, y);
                Visit(x + 1, y);
                Visit(x, y - 1);
                Visit(x, y + 1);
            }
            return reached;

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= width || y >= height) return;
                int tile = y * width + x;
                if (reached[tile]) return;
                int tx = left + x, ty = top + y;
                if (Path.IsJungleRavineFloor(tx, ty)) return;
                // Dry terrain remains connected around temporary blockers. A bridge provides a crossing only while passable.
                if (Map.ClassAt(tx, ty) is not (ZClass.Ground or ZClass.Road) &&
                    !Path.TilePassableGrid(tx, ty, isRobot: false, noRocks: true)) return;
                reached[tile] = true;
                queue.Enqueue(tile);
            }
        }

        /// <summary>The spot is one of a fort's four tower spots (bfort.cpp:534-548), as the placement rule sees it.</summary>
        public bool GunSpotOnFortPad(int tx, int ty) => AreaIsFortTurret(tx, ty);

        /// <summary>CannonPlacable's answer with the reason for a refusal, in the rule's own order: the zone first, then things in
        /// the way, then the ground. (A bridge stands on water and impassable tiles: pointing at its deck must say "blocked", not
        /// "water" or "rough ground"; the same for a rock or a building at the water's edge.)</summary>
        public GunSpot GunSpotState(ZObject b, int tx, int ty)
        {
            if (CannonPlacable(b, tx, ty)) return GunSpot.Ok;
            var z = ZoneOf(b);
            if (z == null) return GunSpot.NoZone;
            int x = tx * 16, y = ty * 16;
            if (tx < 0 || ty < 0 || tx > Map.width || ty > Map.height) return GunSpot.OutsideZone;
            if (x < z.X + 16 || y < z.Y + 16 || x + 32 > z.X + z.W - 16 || y + 32 > z.Y + z.H - 16) return GunSpot.OutsideZone;
            foreach (var o in Objects)
            {
                if (o.Kind == ZKind.Vehicle || o.Kind == ZKind.Robot) continue;
                if (CannonNotPlacable(o, x, x + 32, y, y + 32)) return GunSpot.Blocked;
            }
            if (!GunGroundOk(tx, ty))
            {
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                        if (Map.ClassAt(tx + i, ty + j) == ZClass.Impassable || Path.IsJungleRavineFloor(tx + i, ty + j)) return GunSpot.RoughGround;
                return GunSpot.Water;
            }
            return GunSpot.NoGroundRoute;
        }
    }
}

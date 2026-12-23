// OpenZ (GPL-3.0). L20 keeps its imported map. Only one empty crane slot is
// reassigned here. The other start unit is additional, never a substitution.
using System;

namespace OpenZ.Sim
{
    public sealed partial class ZWorld
    {
        public static Team City20Opponent = Team.Neutral;
        public ZObject City20Mammoth { get; private set; }
        public ZObject City20Bizon { get; private set; }

        internal bool City20Map => Map.width == 128 && Map.height == 128 &&
            string.Equals(Map.file, "p02_bb_orig20.map", StringComparison.OrdinalIgnoreCase);

        bool City20ParkedVehicle(ZMapData.Obj source, Team team)
        {
            if (source.x != 71 || source.y != 107 || source.kind != "vehicle:crane" ||
                source.owner != "null" || team != Team.Neutral || !City20Map || !MammothDeviation)
                return false;
            // Keep the map id and source transform. SceneAlias and OzV2Units
            // swap the actual crane mesh for the neutral Mammoth.
            City20Mammoth = CreateObject("vehicle", ZBigTanks.Mammoth, source.x*16, source.y*16,
                Team.Neutral, source.extra_links, source.health_percent, source);
            return true;
        }

        public ZObject StartingBlueGeneral { get; private set; }

        ZObject ParkCampaignVehicle(string type, Team side, int tx, int ty)
        {
            if (S.Unit(type) == null) return null;
            for (int r = 0; r <= 8; ++r)
                for (int y = -r; y <= r; ++y)
                    for (int x = -r; x <= r; ++x)
                    {
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) != r || !ParkingFree(tx+x, ty+y, null, type)) continue;
                        return CreateObject("vehicle", type, (tx+x)*16, (ty+y)*16, side);
                    }
            return null;
        }

        void AddCampaignStarts()
        {
            if (ParkedStart) return;
            if (CampaignVehicles && string.Equals(Map.file, "p02_bb_orig04.map", StringComparison.OrdinalIgnoreCase))
            {
                // Both banks offer an empty craft before either army reaches the islands.
                ParkCampaignVehicle(ZHovercraft.Type, Team.Neutral, 31, 37);
                ParkCampaignVehicle(ZHovercraft.Type, Team.Neutral, 54, 70);
                return;
            }
            if (!City20Map || !EvilZodDeviation || !HeroSquadDeviation) return;
            var rider = ParkCampaignVehicle(ZGeneralBike.Type, Team.Red, 27, 105);
            if (rider != null)
            {
                GeneralBikeId = rider.Id;
                rider.BikeYaw = 90f;
            }
            PlaceBlueGeneral();
        }

        void PlaceBlueGeneral()
        {
            if (StartingBlueGeneral != null) return;
            var fort = EvilFort(Team.Blue);
            if (fort != null && S.Unit(ZEvilZod.Type) != null && EvilGuardSpot(fort,null,out int x,out int y))
                StartingBlueGeneral = CreateRobotGroup(ZEvilZod.Type, x-8, y-8, Team.Blue, 1);
        }

        void AddCity20Opponent()
        {
            Team side = City20Opponent;
            City20Opponent = Team.Neutral;
            if (!City20Map || !BizonDeviation || ParkedStart || (side != Team.Red && side != Team.Blue)) return;
            // Outside the departure lane and clear of the infantry and flags.
            // Use the ordinary start parking checks including scene keep-outs.
            int tx = side == Team.Blue ? 95 : 32;
            int ty = side == Team.Blue ? 20 : 106;
            for (int r = 0; r <= 7; r++)
                for (int j = -r; j <= r; j++)
                    for (int i = -r; i <= r; i++)
                    {
                        if (Math.Max(Math.Abs(i),Math.Abs(j)) != r ||
                            !ParkingFree(tx+i, ty+j, null, ZBigTanks.Bizon)) continue;
                        City20Bizon = CreateObject("vehicle", ZBigTanks.Bizon, (tx+i)*16, (ty+j)*16, side);
                        return;
                    }
        }
    }
}

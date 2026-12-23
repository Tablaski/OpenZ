namespace OpenZ.Sim
{


    /// <summary>
    /// DV12's veteran crew in a LID TANK (a vehicle with Zod's lid: light, medium (the mech), M-tank,
    /// heavy, Mammoth, Bizon) is no longer "buttoned up" (never drawn, never firing, x0.25 snipe chance while the rules' lid is open). Now:
    /// <list type="bullet">
    /// <item>Zod's lid roll (ZObject.SignalLidShouldOpen, zvehicle.cpp:198-207): still ONE draw of the rules' stream in the same place,
    /// Rng.Next(5). A normal crew's lid opens on 4 of its 5 outcomes (Zod: 0 keeps it shut); a veteran crew's lid opens on 1 of the 5
    /// (only 0 opens it): four times less often (<see cref="LidRollShut"/>).</item>
    /// <item>While the lid is open the veteran IS a normal hatch driver: the view draws him (View/VeteranMarks.cs ButtonedUp), he fires
    /// by DV87 (ZObject.HatchGunAlways.cs HatchGunRankOk) and every hit on him is sniped at the NORMAL chance (ZVeterancy.cs
    /// SnipeChanceAgainst and ZObject.JeepCharge.cs ChargeSnipeChance skip DV12's x0.25 for him, <see cref="VeteranLidRuled"/>). His
    /// protection is that he is up four times less.</item>
    /// <item>MAMMOTH and BIZON with DV211 (ZObject.BigTankUp.cs: the driver up for the whole fight): a veteran crew is up in ONE OF FOUR
    /// fights: a per-tank counter of fights with a veteran crew, up in the first of every four (1st, 5th, 9th ...); in the other three
    /// the lid stays shut the whole fight (Zod's roll cannot open it either) and he cannot be sniped. A FIGHT (BigTankUp.cs) starts in
    /// the first tick BigTankFighting() is true (a target, or a first order ATTACK / AGRO on a live enemy inside its agro reach) while no
    /// fight runs, and ends BigTankUpLingerSeconds (8 s) after its last fighting tick, or when the tank is emptied / not crewed / not
    /// owned, the switch DV211 goes off, or the step missed a tick (DV79's empty hold). A crew that is promoted DURING a fight counts that
    /// fight as its first veteran fight (it stays up: no pop); a crew that is not veteran at a fight's start resets the counter. Without
    /// DV211 the big tanks are lid tanks like the others (the 1-in-5 roll).</item>
    /// <item>Unchanged: a veteran never rests in the open hatch (DV75, ZObject.IdleRest.cs); vehicles and guns WITHOUT a lid keep x0.25
    /// (the jeep, the crewed guns, the crane's driver up in his cab hatch (DV141), the APC whose veteran lone driver stays inside (DV87 C,
    /// DV143), the missile launcher); every other number of DV12 / DV75 / DV87 / DV211.</item>
    /// </list>
    /// Deterministic: sim state and whole numbers only (the one Zod draw, the fight counter, the rank), no draw of its own. Switch
    /// <see cref="ZWorld.VeteranLidRule"/> (default true; false = the veteran buttoned up as before this decision). Inert without DV12
    /// (VeteranActive is false in 'Zod exact' and wherever the deviation is off).
    /// </summary>
    public partial class ZObject
    {
        /// <summary>DV211 + this rule: the running big-tank fight is a veteran's "down" fight (lid held shut); the count of fights this
        /// tank fought with a veteran crew (the first of every four is up).</summary>
        bool btDown; int btVetFights;

        /// <summary>1.6: the veteran rule of 6 Dec is for this vehicle (switch on, a vehicle with Zod's lid). Used by the snipe chance
        /// (no x0.25 for a veteran here), the hatch gun and the view (drawn in the hatch whenever the lid is open).</summary>
        internal bool VeteranLidRuled => ZWorld.VeteranLidRule && Kind == ZKind.Vehicle && HasLid;

        /// <summary>DV211 + the rule: the big tank's veteran crew is in a down fight now (checks and the view). False for everyone else.</summary>
        public bool BigTankVeteranDown => btDown;
        /// <summary>DV211 + the rule: fights this big tank fought with a veteran crew (checks).</summary>
        public int BigTankVeteranFights => btVetFights;

        /// <summary>SignalLidShouldOpen, with Zod's one draw r = Rng.Next(5) (drawn by the caller exactly as before): true = the lid stays
        /// shut. A normal crew: shut on 0 only (Zod, 80 % open). A veteran crew in a lid tank: open on 0 only (20 %), and never in a
        /// Mammoth's / Bizon's down fight (nor at the start of a fight that will be one).</summary>
        bool LidRollShut(int r)
        {
            if (!VeteranActive || !VeteranLidRuled) return r == 0;
            bool shut = r != 0 || BigTankVetDownNow();
            if (shut) { if (ZWorld.VetLidRollsShut < int.MaxValue) ZWorld.VetLidRollsShut++; }
            else if (ZWorld.VetLidRollsOpen < int.MaxValue) ZWorld.VetLidRollsOpen++;
            return shut;
        }

        /// <summary>The Mammoth / Bizon veteran is down now: the running fight is a down fight, or (no fight running: the lid roll of a
        /// new target comes in the tick before BigTankUpStep sees the fight) the next fight will be one.</summary>
        bool BigTankVetDownNow()
        {
            if (!ZWorld.BigTankUpDeviation || !ZBigTanks.Is(Type) || !VeteranActive || !VeteranLidRuled || World == null) return false;
            bool inFight = btFightAt >= 0 && World.Time < btUntil;
            return inFight ? btDown : btVetFights % ZWorld.VeteranBigTankUpEvery != 0;
        }

        /// <summary>BigTankUpStep: a new fight starts in this tick. Decides up or down for a veteran crew (no draw).</summary>
        void BigTankFightStart()
        {
            btDown = false;
            if (!VeteranLidRuled) return;
            if (!VeteranActive) { btVetFights = 0; return; }
            if (btVetFights < int.MaxValue) btVetFights++;
            btDown = (btVetFights - 1) % ZWorld.VeteranBigTankUpEvery != 0;
            if (btDown) { btHeld = false; if (ZWorld.VetBigFightsDown < int.MaxValue) ZWorld.VetBigFightsDown++; }
            else if (ZWorld.VetBigFightsUp < int.MaxValue) ZWorld.VetBigFightsUp++;
        }

        /// <summary>BigTankUpStep, in a running fight where DV211 would hold the lid open: true = a down fight (the lid is kept shut, no
        /// hold). Also: a crew promoted during an up fight counts it as its first veteran fight (and, check round, in the counter
        /// VetBigFightsUp too, so the counter equals the up fights the player sees).</summary>
        bool BigTankVetDownHold()
        {
            if (!btDown)
            {
                if (btVetFights == 0 && VeteranActive && VeteranLidRuled)
                {
                    btVetFights = 1;
                    if (ZWorld.VetBigFightsUp < int.MaxValue) ZWorld.VetBigFightsUp++;
                }
                return false;
            }
            LidOpen = false; doCloseLid = false;
            return true;
        }
    }

    public sealed partial class ZWorld
    {
        /// <summary>
        /// less (the lid roll 1 in 5; a Mammoth / Bizon with DV211 in one fight of four) and when up is drawn, fires and is sniped at the
        /// normal chance. Default on; false = DV12's "buttoned up" as before (with HatchGunAlways false too: 1.5 exactly).</summary>
        public static bool VeteranLidRule = true;
        /// <summary>DV211 + the rule: a veteran Mammoth / Bizon crew is up in the first of every this many fights.</summary>
        public const int VeteranBigTankUpEvery = 4;
        /// <summary>1.6 counters (all worlds): veteran lid rolls that opened / stayed shut; veteran big-tank fights up / down.</summary>
        public static int VetLidRollsOpen, VetLidRollsShut, VetBigFightsUp, VetBigFightsDown;
    }
}

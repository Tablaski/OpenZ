using System;

namespace OpenZ.Sim
{
    internal sealed partial class ZAi2026
    {
        // CombatLab OpenZ profile (38bd3dbd912b), 50 trials per pairing and condition.
        // Full squads and full-health units start outside weapon range. Hit and Run applies to the row unit.
        const sbyte NoDuelReference = -128;
        static readonly sbyte[,] duelResults = {
            { -128, -70, -72, -72, -72, -72, -71, -50, -72, -72, -72, -72, -72, -72, -72, -72, -72, -71, -71, -69, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -71, 72, 67 }, // grunt
            { 70, -128, -64, -70, -71, -70, 50, 66, -70, -70, -69, -72, -71, -72, -72, -71, -70, 10, -63, 63, -69, -67, -72, -56, -70, -62, -71, -56, -71, -71, 66, 72, 71 }, // psycho
            { 72, 64, -128, -19, -45, -29, 63, 72, -11, -29, -4, 27, -60, -72, -72, -62, 5, 69, -64, 72, 72, 27, -72, -57, -68, -59, -68, -59, -68, -72, 71, 72, 72 }, // sniper
            { 72, 70, 19, -128, -53, 13, 59, 70, -12, -45, -59, -62, -61, -72, -72, -65, -44, 65, 60, 69, 16, 16, -72, 56, -50, 61, -63, 62, -58, -72, 71, 72, 71 }, // tough
            { 72, 71, 45, 53, -128, 60, 66, 72, 49, 34, -19, 6, 37, -71, -72, 30, 37, 69, 67, 71, 56, 56, -65, 66, 35, 67, -49, 68, -26, -66, 71, 72, 72 }, // pyro
            { 72, 70, 29, -13, -60, -128, 66, 72, 28, 23, 21, 48, -25, -71, -72, -6, 29, 68, 64, 72, 72, 49, -60, 63, -62, 64, -63, 63, -60, -72, 71, 72, 72 }, // laser
            { 71, -50, -63, -59, -66, -66, -128, 72, 72, 72, 72, 72, -64, -66, -66, -67, 72, 72, 72, 72, 72, -61, -59, -59, 72, 72, 72, -52, 72, -67, 64, 72, 72 }, // electrobot
            { 50, -66, -72, -70, -72, -72, -72, -128, -49, -58, -36, -72, -72, -72, -72, -72, -72, -67, -71, -50, -72, -71, -72, -72, -72, -70, -72, -70, -72, -72, -70, 72, 67 }, // jeep
            { 72, 70, 11, 12, -49, -28, -72, 49, -128, -48, -56, -61, -61, -70, -72, -65, -53, 67, -49, 46, 13, 11, -70, -72, -62, 52, -62, 53, -57, -63, 40, 72, 70 }, // light
            { 72, 70, 29, 45, -34, -23, -72, 58, 48, -128, -35, -54, -56, -60, -52, -59, -57, 71, -46, 71, 52, 48, -60, -72, -40, 60, -60, 60, -50, -64, 61, 72, 71 }, // medium
            { 72, 69, 4, 59, 19, -21, -72, 36, 56, 35, -128, -52, -35, -61, -61, -58, -58, 70, 46, 31, 58, 41, -62, -72, -39, 62, -58, 62, -47, -59, 60, 72, 71 }, // mtank
            { 72, 72, -27, 62, -6, -48, -72, 72, 61, 54, 52, -128, -49, -56, -56, -53, -52, 71, 55, 67, 65, 42, -63, -72, 19, 66, -53, 65, 16, -49, 57, 72, 72 }, // flame_tank
            { 72, 71, 60, 61, -37, 25, 64, 72, 61, 56, 35, 49, -128, -22, -49, 10, 26, 72, 63, 72, 72, 55, 17, 62, 38, 65, -32, 66, 31, -54, 63, 72, 72 }, // heavy
            { 72, 72, 72, 72, 71, 71, 66, 72, 70, 60, 61, 56, 22, -128, -14, 43, 67, 71, 62, 72, 72, 49, 72, 62, 43, 67, 6, 67, 16, -48, 66, 72, 72 }, // missile_launcher
            { 72, 72, 72, 72, 72, 72, 66, 72, 72, 52, 61, 56, 49, 14, -128, 57, 67, 71, 63, 72, 72, 49, 72, 59, 40, 67, 9, 65, 15, -47, 67, 72, 72 }, // mslr_1996
            { 72, 71, 62, 65, -30, 6, 67, 72, 65, 59, 58, 53, -10, -43, -57, -128, 2, 72, 56, 72, 72, 60, 48, 64, 48, 67, -22, 67, 41, -54, 64, 72, 72 }, // mammoth
            { 72, 70, -5, 44, -37, -29, -72, 72, 53, 57, 58, 52, -26, -67, -67, -2, -128, 70, 58, 70, 58, 32, -71, -72, -7, 66, -60, 65, 36, -63, 63, 72, 72 }, // bizon
            { 71, -10, -69, -65, -69, -68, -72, 67, -67, -71, -70, -71, -72, -71, -71, -72, -70, -128, -55, 60, -69, -61, -70, -72, -70, -65, -70, -64, -70, -71, -63, 72, 70 }, // hovercraft
            { 71, 63, 64, -60, -67, -64, -72, 71, 49, 46, -46, -55, -63, -62, -63, -56, -58, 55, -128, 69, 52, 61, -68, -72, -58, 56, -65, 59, -60, 63, 58, 72, 70 }, // generalbike
            { 69, -63, -72, -69, -71, -72, -72, 50, -46, -71, -31, -67, -72, -72, -72, -72, -70, -60, -69, -128, -128, -128, -128, -72, -72, -68, -71, -72, -71, -72, -72, -128, -128 }, // gatling
            { 72, 69, -72, -16, -56, -72, -72, 72, -13, -52, -58, -65, -72, -72, -72, -72, -58, 69, -52, -128, -128, -128, -128, -72, -72, 33, -64, -72, -55, -60, -72, -128, -128 }, // gun
            { 72, 67, -27, -16, -56, -49, 61, 71, -11, -48, -41, -42, -55, -49, -49, -60, -32, 61, -61, -128, -128, -128, -128, 8, -56, -3, -58, 8, -58, -72, 5, -128, -128 }, // howitzer
            { 72, 72, 72, 72, 65, 60, 59, 72, 70, 60, 62, 63, -17, -72, -72, -48, 71, 70, 68, -128, -128, -128, -128, 59, 52, 70, 60, 66, 55, 7, 23, -128, -128 }, // missile_cannon
            { 72, 56, 57, -56, -66, -63, 59, 72, 72, 72, 72, 72, -62, -62, -59, -64, 72, 72, 72, 72, 72, -8, -59, -128, 72, 72, 72, 48, 72, -62, 45, 72, 72 }, // apc:electrobot
            { 72, 70, 68, 50, -35, 62, -72, 72, 62, 40, 39, -19, -38, -43, -40, -48, 7, 70, 58, 72, 72, 56, -52, -72, -128, 64, -54, 64, -18, -52, 58, 72, 72 }, // apc:laser
            { 72, 62, 59, -61, -67, -64, -72, 70, -52, -60, -62, -66, -65, -67, -67, -67, -66, 65, -56, 68, -33, 3, -70, -72, -64, -128, -68, 50, -64, -65, 47, 72, 69 }, // apc:psycho
            { 72, 71, 68, 63, 49, 63, -72, 72, 62, 60, 58, 53, 32, -6, -9, 22, 60, 70, 65, 71, 64, 58, -60, -72, 54, 68, -128, 67, 41, 50, 64, 72, 72 }, // apc:pyro
            { 72, 56, 59, -62, -68, -63, 52, 70, -53, -60, -62, -65, -66, -67, -65, -67, -65, 64, -59, 72, 72, -8, -66, -48, -64, -50, -67, -128, -64, -67, 32, 72, 72 }, // apc:sniper
            { 72, 71, 68, 58, 26, 60, -72, 72, 57, 50, 47, -16, -31, -16, -15, -41, -36, 70, 60, 71, 55, 58, -55, -72, 18, 64, -41, 64, -128, -49, 62, 72, 72 }, // apc:tough
            { 72, 71, 72, 72, 66, 72, 67, 72, 63, 64, 59, 49, 54, 48, 47, 54, 63, 71, -63, 72, 60, 72, -7, 62, 52, 65, -50, 67, 49, -128, 72, 72, 72 }, // evilzod
            { 71, -66, -71, -71, -71, -71, -64, 70, -40, -61, -60, -57, -63, -66, -67, -64, -63, 63, -58, 72, 72, -5, -23, -45, -58, -47, -64, -32, -62, -72, -128, 72, 71 }, // heroes
            { -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -72, -128, -128, -128, -128, -72, -72, -72, -72, -72, -72, -72, -72, -128, -128 }, // shuttle
            { -67, -71, -72, -71, -72, -72, -72, -67, -70, -71, -71, -72, -72, -72, -72, -72, -72, -70, -70, -128, -128, -128, -128, -72, -72, -69, -72, -72, -72, -72, -71, -128, -128 }, // crane
        };

        // High byte is the row unit's win percentage. Low byte is its average HP loss percentage.
        // Native tracked Hit and Run: 38bd3dbd912b.
        static readonly ushort[,] hitAndRunMatchups = {
            { 10848, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25600, 25622 }, // grunt
            { 25606, 25160, 100, 100, 100, 100, 100, 25630, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25677, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 5729, 25600, 25604 }, // psycho
            { 25601, 25607, 7765, 19995, 23063, 13381, 25617, 25600, 25600, 25600, 25600, 25600, 100, 100, 100, 100, 25600, 25600, 25667, 25600, 25600, 14416, 25092, 15951, 23111, 25600, 25602, 100, 25092, 100, 25608, 25600, 25600 }, // sniper
            { 25601, 25612, 5211, 100, 1124, 612, 25650, 25608, 612, 612, 100, 100, 100, 100, 100, 100, 100, 25632, 25647, 25619, 4194, 1124, 100, 12887, 100, 25663, 100, 24131, 100, 100, 25613, 25600, 25605 }, // tough
            { 25601, 25608, 14923, 612, 21560, 14933, 25625, 25605, 612, 100, 100, 7776, 100, 100, 100, 100, 100, 25622, 25604, 25612, 8285, 8286, 100, 25627, 100, 25634, 100, 25652, 100, 100, 25611, 25600, 25602 }, // pyro
            { 25601, 25606, 9303, 15434, 10841, 3681, 25626, 25601, 25626, 22070, 25115, 25613, 100, 100, 100, 100, 25123, 25607, 25634, 25600, 25600, 10330, 100, 5726, 100, 25622, 25636, 4703, 19537, 100, 25611, 25600, 25600 }, // laser
            { 25602, 25601, 11844, 25600, 25622, 1123, 100, 25600, 25600, 25600, 25600, 25600, 100, 100, 100, 100, 25600, 25600, 25600, 25600, 25600, 100, 100, 100, 25600, 25600, 25600, 25641, 25600, 100, 25616, 25600, 25600 }, // electrobot
            { 6736, 100, 100, 100, 100, 100, 100, 610, 100, 100, 1634, 100, 100, 100, 100, 100, 100, 100, 25600, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25600, 25619 }, // jeep
            { 25600, 25603, 13891, 23080, 24618, 100, 100, 15403, 9310, 100, 100, 100, 100, 100, 100, 100, 100, 25618, 25600, 18983, 100, 1635, 100, 100, 100, 25628, 612, 5731, 100, 100, 6239, 25600, 25609 }, // light
            { 25600, 25601, 19493, 25611, 25612, 17978, 100, 23562, 25611, 8799, 25600, 25655, 100, 100, 100, 100, 25600, 25606, 25600, 25605, 25675, 7264, 100, 100, 100, 25627, 100, 24136, 10321, 100, 25627, 25600, 25606 }, // medium
            { 25600, 25603, 15924, 20554, 25122, 3167, 100, 21012, 25657, 19027, 5219, 100, 100, 100, 100, 100, 19548, 25610, 25600, 16426, 24147, 9820, 100, 100, 100, 25640, 100, 25664, 100, 100, 25632, 25600, 25605 }, // mtank
            { 25600, 25604, 2652, 25640, 18000, 1634, 100, 25601, 25640, 25667, 25675, 25697, 100, 100, 100, 100, 25167, 25606, 25648, 25094, 25629, 19520, 100, 100, 21587, 25624, 100, 25629, 16990, 100, 25636, 25600, 25600 }, // flame_tank
            { 25600, 25601, 24072, 25606, 25630, 19481, 25600, 25600, 25600, 25600, 25600, 25600, 2659, 100, 100, 8287, 25600, 25600, 25600, 25600, 25600, 21567, 21030, 25640, 15438, 25610, 20020, 25628, 25632, 100, 25610, 25600, 25602 }, // heavy
            { 25600, 25600, 25602, 25600, 25600, 25601, 25600, 25600, 25602, 25600, 25600, 25600, 25608, 6753, 100, 25631, 25600, 25600, 25600, 25600, 25600, 25165, 25600, 25645, 25662, 25603, 25617, 25624, 25626, 100, 25609, 25600, 25600 }, // missile_launcher
            { 25600, 25600, 25601, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 13918, 100, 25650, 25600, 25600, 25600, 25600, 25600, 25165, 25600, 25637, 25655, 25601, 25604, 25623, 25615, 100, 25600, 25600, 25600 }, // mslr_1996
            { 25600, 25601, 22542, 25611, 25614, 24581, 25600, 25600, 25600, 25600, 25600, 25600, 25600, 100, 100, 11868, 25600, 25600, 25600, 25600, 25600, 23096, 25600, 25628, 19519, 25611, 13880, 25623, 25638, 100, 25608, 25600, 25601 }, // mammoth
            { 25600, 25607, 21542, 19025, 15946, 100, 100, 25603, 25670, 12893, 2148, 100, 100, 100, 100, 100, 9314, 25611, 25600, 25610, 24143, 5730, 100, 100, 100, 25645, 100, 25676, 100, 100, 25645, 25600, 25601 }, // bizon
            { 25606, 100, 100, 100, 100, 100, 100, 25616, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25600, 10826, 25600, 611, 100, 100, 100, 100, 100, 100, 100, 100, 5215, 25600, 25610 }, // hovercraft
            { 25604, 25635, 25633, 100, 100, 100, 100, 25606, 25173, 24148, 1636, 100, 100, 100, 100, 100, 100, 24112, 12893, 25612, 25676, 25641, 100, 100, 100, 25662, 100, 25650, 100, 25636, 25651, 25600, 25609 }, // generalbike
            { 25103, 100, 100, 100, 100, 100, 100, 23086, 2146, 100, 4192, 1123, 100, 100, 100, 100, 100, 100, 100, 0, 0, 0, 0, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0 }, // gatling
            { 25601, 25612, 100, 4194, 100, 100, 100, 25603, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25616, 100, 0, 0, 0, 0, 100, 100, 19030, 100, 100, 100, 100, 100, 0, 0 }, // gun
            { 25601, 25616, 9281, 7766, 100, 100, 25642, 25608, 10310, 2140, 100, 100, 100, 2140, 2140, 100, 4193, 22553, 100, 0, 0, 0, 0, 15459, 100, 11863, 100, 12888, 100, 100, 7261, 0, 0 }, // howitzer
            { 25600, 25602, 25601, 25600, 24599, 19484, 25649, 25600, 25609, 25642, 25640, 25634, 3172, 100, 100, 2148, 25608, 25609, 25616, 0, 0, 0, 0, 25649, 23614, 25608, 25646, 25623, 25662, 3682, 16440, 0, 0 }, // missile_cannon
            { 25601, 25603, 25619, 25600, 25609, 24129, 25649, 25600, 25600, 25600, 25600, 25600, 100, 100, 100, 100, 25600, 25600, 25600, 25600, 25600, 15425, 1633, 12899, 25600, 25600, 25600, 25620, 25600, 100, 25617, 25600, 25600 }, // apc:electrobot
            { 25600, 25600, 25633, 25604, 25601, 25616, 100, 25600, 25600, 25600, 25600, 25600, 3683, 100, 100, 1124, 25600, 25601, 25600, 25600, 25600, 18501, 100, 100, 11868, 25600, 25600, 25658, 25600, 21088, 25636, 25600, 25600 }, // apc:laser
            { 25602, 25632, 25174, 100, 100, 100, 100, 25609, 100, 100, 100, 100, 100, 100, 100, 100, 100, 25638, 25600, 25633, 100, 100, 100, 100, 100, 1124, 100, 100, 100, 100, 24638, 25600, 25613 }, // apc:psycho
            { 25600, 25604, 25625, 25639, 25633, 19534, 100, 25602, 25641, 24116, 25667, 100, 10337, 100, 100, 9825, 25163, 25608, 25600, 25608, 25663, 25144, 100, 100, 5730, 25623, 5218, 25636, 12888, 25670, 25635, 25600, 25602 }, // apc:pyro
            { 25602, 25604, 25641, 6232, 14922, 9304, 25600, 25600, 25600, 25600, 25600, 25600, 100, 100, 100, 100, 25600, 25600, 25600, 25600, 25600, 100, 25600, 25608, 25600, 25600, 25600, 15455, 25600, 100, 25630, 25600, 25600 }, // apc:sniper
            { 25600, 25601, 25618, 25619, 25604, 23104, 100, 25604, 25648, 20043, 24139, 25669, 4705, 100, 100, 8288, 25665, 25610, 25600, 25606, 25665, 21568, 100, 100, 612, 25613, 9301, 25648, 12379, 21088, 25629, 25600, 25603 }, // apc:tough
            { 25600, 25604, 25604, 25600, 25623, 25604, 25620, 25601, 25635, 25632, 25649, 25686, 25667, 25175, 25694, 25667, 25635, 25605, 100, 25601, 25645, 25600, 100, 25639, 25156, 25625, 100, 25619, 25172, 12877, 25601, 25600, 25602 }, // evilzod
            { 25607, 100, 100, 100, 100, 100, 24121, 25609, 7774, 9820, 612, 3676, 607, 100, 100, 98, 10, 25638, 4191, 25600, 25600, 8283, 3169, 7255, 2145, 17478, 611, 100, 100, 100, 70, 25600, 25605 }, // heroes
            { 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0, 0, 0, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0 }, // shuttle
            { 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0, 0, 0, 100, 100, 100, 100, 100, 100, 100, 100, 0, 0 }, // crane
        };

        static int DuelTypeIndex(string type) => type switch
        {
            "grunt" => 0,
            "psycho" => 1,
            "sniper" => 2,
            "tough" => 3,
            "pyro" => 4,
            "laser" => 5,
            "electrobot" => 6,
            "jeep" => 7,
            "light" => 8,
            "medium" => 9,
            "mtank" => 10,
            "flame_tank" => 11,
            "heavy" => 12,
            "missile_launcher" => 13,
            "mslr_1996" => 14,
            "mammoth" => 15,
            "bizon" => 16,
            "hovercraft" => 17,
            "generalbike" => 18,
            "gatling" => 19,
            "gun" => 20,
            "howitzer" => 21,
            "missile_cannon" => 22,
            "apc:electrobot" => 23,
            "apc:laser" => 24,
            "apc:psycho" => 25,
            "apc:pyro" => 26,
            "apc:sniper" => 27,
            "apc:tough" => 28,
            "evilzod" => 29,
            "heroes" => 30,
            "shuttle" => 31,
            "crane" => 32,
            _ => -1
        };

        static int DuelUnitIndex(ZObject unit)
        {
            if (unit.UsesHeavy1996 || unit.Stunned || unit.Behavior?.On(ZBehaviorKey.Enabled) == true) return -1;
            if (unit.IsHero) return unit.Hero.Id == ZHeroSquads.AlanBrad ? DuelTypeIndex("heroes") : -1;
            if (unit.Type == "apc" && unit.Passengers.Count > 0) return DuelTypeIndex("apc:" + unit.PassengerType);
            if (unit.UsesClassicMissileLauncher) return DuelTypeIndex("mslr_1996");
            return DuelTypeIndex(unit.Type);
        }

        static int HitAndRunMatchup(int own, ZObject target)
        {
            int enemy = DuelUnitIndex(target);
            return enemy < 0 ? 0 : hitAndRunMatchups[own, enemy];
        }

        int KnownHitAndRunMatchup(ZObject unit, int own, ZObject target) =>
            KnowsDuel(unit, target) ? HitAndRunMatchup(own, target) : 0;

        static bool FightingElsewhere(ZObject unit, ZObject opponent)
        {
            var target = unit.AttackObject;
            return target != null && target != opponent && target.Leader != opponent && opponent.Leader != target &&
                (target.Leader == null || target.Leader != opponent.Leader) && unit.WithinAttackRadius(target);
        }

        bool DuelAlreadyInProgress(ZObject unit, ZObject target)
        {
            if (world.Time - unit.LastEnemyHit < 2) return true;
            if (unit.AttackObject is { IsUnit: true } engaged && Alive(engaged) &&
                unit.WithinAttackRadius(engaged)) return true;
            if (target != null && FiringAtGroup(target, unit) && target.WithinAttackRadius(unit)) return true;
            foreach (var member in unit.Minions)
                if (Alive(member) && (world.Time - member.LastEnemyHit < 2 ||
                    member.AttackObject is { IsUnit: true } contact && Alive(contact) &&
                    member.WithinAttackRadius(contact))) return true;
            return false;
        }

        // Use the same knowledge decision for every Skilled lookup in a given matchup.
        bool KnowsDuel(ZObject unit, ZObject target) =>
            level != ZBotDifficulty.Skilled || AllowsTactic(Tactic.DuelJudgment, unit.Id, target.Id);

        double JudgeDuel(ZObject unit, ZObject target, double exchange, bool openingAttack)
        {
            if (unit.IsMinion || !target.IsUnit || target.IsMinion || !target.CanAttack() ||
                DuelAlreadyInProgress(unit, target) ||
                tuning.DuelJudgmentChance < 1 &&
                Occasion(unit.Id, target.Id, (int)Tactic.DuelJudgment) >= tuning.DuelJudgmentChance)
                return exchange;
            var (x, y) = FiringApproach(unit, target);
            if (!openingAttack || !CanUseCombatTables || !MatchesFreshReference(unit) || !MatchesFreshReference(target))
                return IsIsolatedDuel(unit, target, x, y, clearance: 0) ? AdjustForDuelReference(unit, target, exchange) : exchange;
            if (!ReferenceSides(unit, target, x, y, 0, true, out var ally, out var hostile)) return exchange;
            if (ally != null || hostile != null) return JudgeReferenceGroup(unit, target, ally, hostile, x, y, exchange);
            int terrain = ReferenceTerrain(unit, target, x, y);
            double previous = AdjustForDuelReference(unit, target, exchange);
            if (terrain < 0) return previous;
            int measured = ZAi2026CombatTables.Solo(terrain, DuelUnitIndex(unit), DuelUnitIndex(target), false);
            // The existing ground correction already uses the matched native duel data. Keep its health-adjusted scale.
            return terrain == 0 && previous != exchange ? previous :
                CalibrateEngagement(previous, measured, inverted: false, group: false);
        }

        bool IsIsolatedDuel(ZObject unit, ZObject target, int firingX, int firingY, int clearance) =>
            ReferenceSides(unit, target, firingX, firingY, clearance, false, out _, out _);

        bool ReferenceSides(ZObject unit, ZObject target, int firingX, int firingY, int clearance, bool allowPair,
            out ZObject friendly, out ZObject hostile)
        {
            friendly = hostile = null;
            // A stock squad is a single roster entry. Its individual members cannot stand in for the whole squad.
            if (unit.IsMinion || target.IsMinion || !unit.CanAttackObject(target) || !target.CanAttackObject(unit) ||
                FightingElsewhere(unit, target) || FightingElsewhere(target, unit)) return false;

            double approach = SalvageTravel(unit, firingX, firingY);
            if (!double.IsFinite(approach)) return false;
            double joinWindow = 2.5 + Math.Min(3, approach);
            foreach (var ally in allies)
                if ((ally.Leader ?? ally) != unit &&
                    CanInterveneInDuel(ally, target, target.CenterX, target.CenterY, joinWindow, clearance))
                {
                    var group = ally.Leader ?? ally;
                    if (!allowPair || friendly != null && friendly != group) return false;
                    friendly = group;
                }
            foreach (var enemy in enemies)
                if ((enemy.Leader ?? enemy) != target &&
                    (CanInterveneInDuel(enemy, unit, firingX, firingY, joinWindow, clearance) ||
                     (firingX != unit.CenterX || firingY != unit.CenterY) &&
                     CanInterveneInDuel(enemy, unit, unit.CenterX, unit.CenterY, joinWindow, clearance)))
                {
                    var group = enemy.Leader ?? enemy;
                    if (!allowPair || hostile != null && hostile != group) return false;
                    hostile = group;
                }
            if (world.FortGunEnabled)
                foreach (var fort in forts)
                    if (FortIntervenesInDuel(fort, target.CenterX, target.CenterY)) return false;
            return true;
        }

        bool CanInterveneInDuel(ZObject other, ZObject target, int x, int y, double window, int clearance)
        {
            if (other.IsFort) return FortIntervenesInDuel(other, x, y);
            if (!other.IsUnit || !Alive(other) || other.Stunned) return false;
            double reach = other.RangeTo(target) + clearance;
            if (other.CanMove) reach += Math.Min(96, other.MoveSpeed * window);
            return reach > 0 && ZAiGeometry.DistanceSquared(other, x, y) <= reach * reach &&
                other.CanAttackObject(target) && !world.EngageBarrierBetween(other.CenterX, other.CenterY, x, y) &&
                (!other.LosActive || world.Sight.Clear(other.CenterX, other.CenterY, world.Sight.ExemptOf(other), x, y, 0));
        }

        bool FortIntervenesInDuel(ZObject fort, int x, int y)
        {
            if (!world.FortGunEnabled || fort.FortGunDestroyed || !Alive(fort)) return false;
            var gun = world.S.Unit("howitzer");
            if (gun == null || gun.Damage <= 0) return false;
            long range = ZObject.FortGunRange(gun);
            return ZAiGeometry.DistanceSquared(fort, x, y) <= range * range && fort.FortGunCanReach(x, y);
        }

        static double AdjustForDuelReference(ZObject unit, ZObject target, double exchange)
        {
            int own = DuelUnitIndex(unit), enemy = DuelUnitIndex(target);
            if (own < 0 || enemy < 0) return exchange;
            int edge = duelResults[own, enemy];
            if (edge == NoDuelReference) return exchange;

            // Adjust the bias of the base weapon estimate at full health. Keep the actual HP,
            // avoidance, support and weapon conditions from the live estimate.
            double reference = (110.0 + edge) / (110.0 - edge);
            double stock = ZAiCombat.Exchange(unit, target, false) *
                (unit.MaxHealth / (double)Math.Max(1, unit.Health)) *
                (target.Health / (double)Math.Max(1, target.MaxHealth));
            double correction = Math.Clamp(Math.Sqrt(reference / Math.Max(.05, stock)), .62, 1.60);
            if (FightingElsewhere(unit, target) || FightingElsewhere(target, unit))
                correction = 1 + .25 * (correction - 1);
            return exchange * correction;
        }
    }
}

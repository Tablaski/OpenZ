// OpenZ (GPL-3.0) - version 1.6, level 10 "The Wall", kit l10_sticks_destructible: the ice view's side of the marker sticks
// (View/OzL10IceSticks.cs): the 10 low sticks MakeLamps makes with switch OzL10IceSticks.FewLow (round 2), and two small doors into the view
// for the breaking. No field of the view is set here and no frame of the view changes while no stick has been broken.
using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzL10IceView
    {

        // Switch OzL10IceSticks.FewLow, read by MakeLamps when level 10 starts: true = MakeLamps hands over to
        // StickMakeFew below (10 sticks, 1.30 m to the bulb top); false = MakeLamps exactly as before (28 poles of 2.2 m).
        // The 10 were worked out offline from Resources/OpenZ/Maps/L10_grid.json with MakeLamps' own rules: one per crossing, five in the north
        // half (blue fort) and five in the south half (red fort), the biggest crossings, every two at least 14.6 tiles apart, each on a land
        // tile at an end of its lane, 1.6 tiles to the side. Eight stand exactly where MakeLamps put them; for the crossings of slabs 19-20 and
        // 21 both of MakeLamps' ends lay on water tiles (its farthest-tiles rule took the channel's direction for the lane), so their stick
        // stands at the lane's land end instead. A crossing is named by its lowest map slab number: a fixed table, the same every match.
        static readonly int[] StickSlab = { 1, 5, 6, 10, 13, 14, 17, 19, 21, 22 };
        static readonly float[] StickLand =   // the foot in tiles (x, y), as MakeLamps' land point
        {
            35.18f, 10.74f,   38.38f, 29.32f,   37.28f, 48.05f,   60.11f, 34.35f,   66.50f, 49.10f,    // north: slabs 1-2, 5, 6-8, 10, 13
            41.39f, 63.10f,   31.98f, 78.39f,   46.50f, 91.10f,   51.50f, 77.40f,   13.70f, 83.05f,    // south: slabs 14-16, 17-18, 19-20, 21, 22-24
        };
        // the low stick (m): pole 1.1 (was 2.2), band at 0.775 of it as before (it is the pole's child), bulb centre 1.19 (was 2.32), 0.22 across (was 0.26)
        const float StickHalfLow = 0.55f, StickBulbYLow = 1.19f, StickBulbDLow = 0.22f;
        static bool StickFewOn => OzL10IceSticks.FewLow;

        /// <summary>MakeLamps with FewLow: one low stick for each of the 10 crossings of the table, built as MakeLamps builds its poles.
        /// A crossing without a stick simply has no lamp.</summary>
        void StickMakeFew(Transform root, Dictionary<int, List<int>> groups)
        {
            foreach (var l in groups.Values)
            {
                int id = int.MaxValue; foreach (int i in l) id = Mathf.Min(id, slabs[i].s.Id);
                Vector3 pos;
                if(game.level=="L09")
                {
                    var c=OpenZ.Sim.ZIceRun.At(id==OpenZ.Sim.ZIceRun.West.First?0:1);
                    pos=ZGame.PxToWorld((c.X-.71f)*16,(c.Y+.18f)*16);
                }
                else
                {
                    int k=System.Array.IndexOf(StickSlab,id); if(k<0)continue;
                    pos=ZGame.PxToWorld(StickLand[2*k]*16,StickLand[2*k+1]*16);
                }
                pos.y = GroundY(pos);
                var lamp = new Lamp { pos = pos }; lamp.slabs.AddRange(l);
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(pole.GetComponent<Collider>());
                pole.name = "L10IcePole"; pole.transform.SetParent(root, false); pole.transform.position = pos + Vector3.up * StickHalfLow; pole.transform.localScale = new Vector3(0.09f, StickHalfLow, 0.09f);
                pole.GetComponent<Renderer>().sharedMaterial = matPole;
                var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(band.GetComponent<Collider>());
                band.transform.SetParent(pole.transform, false); band.transform.localPosition = new Vector3(0, 0.55f, 0); band.transform.localScale = new Vector3(1.2f, 0.06f, 1.2f);
                band.GetComponent<Renderer>().sharedMaterial = matLampR;
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(bulb.GetComponent<Collider>());
                bulb.name = "L10IceLamp"; bulb.transform.SetParent(root, false); bulb.transform.position = pos + Vector3.up * StickBulbYLow; bulb.transform.localScale = Vector3.one * StickBulbDLow;
                lamp.r = bulb.GetComponent<Renderer>(); lamp.r.sharedMaterial = matLampG; lamp.col = 0;
                lamps.Add(lamp);
            }
        }

        /// <summary>Kit l10_sticks_destructible: the marker sticks of this view, one entry each: its foot on the ground, the pole (with its
        /// reflector band as a child) and the lamp bulb. Read once when OzL10IceSticks binds.</summary>
        internal void StickList(List<(Vector3 foot, Transform pole, Renderer bulb)> into)
        {
            into.Clear();
            for (int i = 0; i < lamps.Count; i++)
            {
                var l = lamps[i];
                if (!l.r) continue;
                var bt = l.r.transform; var root = bt.parent; Transform pole = null;
                int si = bt.GetSiblingIndex();
                if (root && si > 0 && root.GetChild(si - 1).name == "L10IcePole") pole = root.GetChild(si - 1);   // MakeLamps adds the pole, then its bulb
                if (!pole && root)
                {   // else the pole nearest the lamp's foot
                    float best = 0.25f;
                    for (int c = 0; c < root.childCount; c++)
                    {
                        var t = root.GetChild(c); if (t.name != "L10IcePole") continue;
                        float dx = t.position.x - l.pos.x, dz = t.position.z - l.pos.z, d2 = dx * dx + dz * dz;
                        if (d2 < best) { best = d2; pole = t; }
                    }
                }
                into.Add((l.pos, pole, l.r));
            }
        }

        /// <summary>Kit l10_sticks_destructible: a broken stick's lamp leaves the lamp list, so LampStep never colours it or clicks for it
        /// again (its light is out for the rest of the match). False = not one of this view's lamps.</summary>
        internal bool StickRetire(Renderer bulb)
        {
            for (int i = 0; i < lamps.Count; i++)
                if (lamps[i].r == bulb) { lamps.RemoveAt(i); return true; }
            return false;
        }

        /// <summary>Kit l10_sticks_destructible: the pole's own material and the dark lamp material (for the fallen stick's band).</summary>
        internal Material StickPoleMat => matPole;
        internal Material StickBandMat => matLampOff;
    }
}

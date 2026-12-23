// OpenZ (GPL-3.0). Voice-locked desert flyovers. World coordinates in metres.
using UnityEngine;
using OpenZ.Sim;

namespace OpenZ
{
    public sealed partial class ZodShotList
    {
        static ZodCineShotDef Glide34(string name,float seconds,Vector3 from,Vector3 to,Vector3 first,Vector3 last,float f1,float f2,float floor=5f)
        {
            return new ZodCineShotDef { name=name, subject=ZodCineSubject.Free, seconds=seconds,
                camA=from, camB=to, lookA=first, lookB=last, fovA=f1, fovB=f2, floor=floor, ease=ZodCineEase.InOut };
        }
        static ZodCineShotDef Home34(float seconds,bool blue)
        {
            return new ZodCineShotDef { name="our_base_home", subject=ZodCineSubject.OwnBaseHome, seconds=seconds,
                yawA=blue?-8f:8f, pitchA=blue?51f:57f, distA=90f, fovA=32f, aimUp=1.5f, ease=ZodCineEase.InOut };
        }
        internal static readonly Vector3 LandingLookOffset = new Vector3(-1,0,3.8f);
        static Vector3 Landing34()
        {
            var p = new Vector3(109,1,-141);
            var g=ZGame.I;
            if (!g || g.level!="L04" || g.World==null) return p;
            float best=54f;
            foreach (var o in g.World.Objects)
            {
                if (!o.IsHovercraft || o.Owner!=Team.Neutral) continue;
                var a=g.CenterWorld(o);
                if (a.z>-110f) continue;
                float r=Vector3.Distance(a,new Vector3(109f,0f,-141f));
                if (r<best){best=r;p=a+Vector3.up*1.0f;}
            }
            return p;
        }
        static ZodShotList Desert34(string level, bool blue)
        {
            bool valley = level == "L03";
            ZodCineShotDef[] plan;
            if (valley && !blue)
                plan=new[]{
                    // Keep the entire fork in frame while Zod gives the order. The west
                    // crossing stays below the feed and the other road leads up to Blue.
                    Glide34("both_crossings",7.72f,new Vector3(54,58,-178),new Vector3(39,73,-157),new Vector3(43,1,-118),new Vector3(37,1,-117),44,44),
                    Glide34("valley_north",4.27f,new Vector3(109,52,-82),new Vector3(92,50,-78),new Vector3(72,2,-34),new Vector3(71,3,-30),43,43),
                    Home34(3.0f,false)};
            else if(valley)
                plan=new[]{
                    Glide34("high_noon",4.55f,new Vector3(34,54,-73),new Vector3(54,50,-79),new Vector3(68,1,-37),new Vector3(71,1,-32),43,43),
                    Glide34("valley_south",4.99f,new Vector3(42,73,-53),new Vector3(58,79,-62),new Vector3(46,1,-111),new Vector3(44,1,-109),43,43),
                    Home34(2.91f,true)};
            else if(!blue)
            {
                // Spawn can move to a clear pad when the shoreline changes. Keep the shot on the actual unit.
                Vector3 p=Landing34();
                plan=new[]{
                    // One uninterrupted approach. Keep the shore, the vehicle and its island
                    // destination together so the player can read the crossing.
                    Glide34("desert_islands",6.05f,new Vector3(155,62,-159),p+new Vector3(17,43,-22),
                        new Vector3(94,1,-112),p+LandingLookOffset,43,43),
                    Home34(2.59f,false)};
            }
            else plan=new[]{
                Glide34("islands_from_the_north",6.64f,new Vector3(45,62,-57),new Vector3(66,72,-54),
                    new Vector3(94,2,-110),new Vector3(93,1,-124),43,43),
                Glide34("southern_garrison",5.16f,new Vector3(126,55,-136),new Vector3(100,50,-134),
                    new Vector3(92,2,-179),new Vector3(90,2,-183),43,43),
                Home34(2.69f,true)};
            return new ZodShotList {level=level+(blue?"B":""),open=.65f,lastMin=2.4f,maxTotal=17f,shots=plan};
        }
    }

    public sealed partial class ZodFlyover
    {
                                                                                 
                                                                   
        Light islandFill;
        void IslandGlint(CineShot shot, float u)
        {
            if (shot.name != "desert_islands") { if (islandFill) islandFill.enabled=false; return; }
            float strength = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.46f,.68f,u))
                           * Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1f,.88f,u));
            if (strength<=0f) { if (islandFill) islandFill.enabled=false; return; }
            if (!islandFill)
            {
                islandFill=new GameObject("Island sunlight").AddComponent<Light>();
                islandFill.transform.SetParent(game.transform,false);
                islandFill.transform.position=shot.b.look-ZodShotList.LandingLookOffset+new Vector3(1.15f,3.05f,-.5f);
                islandFill.type=LightType.Point;
                islandFill.shadows=LightShadows.None;
                islandFill.range=6.7f;
                islandFill.color=new Color(1f,.845f,.64f);
            }
            islandFill.intensity=31f*strength;
            islandFill.enabled=true;
        }
        void EndIslandGlint()
        {
            if (!islandFill) return;
            islandFill.enabled=false;
            UnityEngine.Object.Destroy(islandFill.gameObject);
            islandFill=null;
        }
    }
}

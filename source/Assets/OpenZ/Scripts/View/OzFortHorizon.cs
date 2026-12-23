using OpenZ.Sim;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
    // At scenery construction only. Camera clearance follows the actual
    // fort coordinates and the direction its gate faces, never the map centre.
    // The saddle widens toward the distant tier. Preserve side silhouettes.
    internal readonly struct OzFortHorizon
    {
        readonly Vector2 north,south;
        readonly float width,depth;
        readonly bool hasNorth,hasSouth;
        internal OzFortHorizon(ZMapData map)
        {
            width=2*map.width; depth=2*map.height;
            north=south=default;
            hasNorth=hasSouth=false;
            foreach(var o in map.objects)
            {
                if(o.kind=="building:fort_front")
                {
                    north=new Vector2(2*o.x+10, -2*o.y-12); hasNorth=true;
                }
                if(o.kind=="building:fort_back")
                {
                    south=new Vector2(2*o.x+10, -2*o.y-11); hasSouth=true;
                }
            }
        }
        // A wide, tilted shot can come through either corner or a neighbouring
        // factory. Protect all four edges. Leave the lowest skyline behind the
        // gates, allowing the sides to climb again beyond the camera's reach.
        float Clearance(Vector3 foot,float radius,out float slope)
        {
            float side=Max(0,Max(-foot.x,foot.x-width));
            float end=Max(0,Max(foot.z,-depth-foot.z));
            float run=Sqrt(side*side+end*end);
            bool up=foot.z>-.5f*depth;
            var fort=up?north:south;
            float lateral=Max(0,Abs(foot.x-fort.x)-radius);
            float dz=Abs(foot.z-fort.y);
            float corridor=SmoothStep(1,0,InverseLerp(23+.35f*dz,50+.49f*dz,lateral));
            if(up?!hasNorth:!hasSouth)corridor=0;
            float behind=SmoothStep(0,1,InverseLerp(-12,10,end-side+.31f*radius));
            slope=Lerp(.362f,Lerp(.232f,.158f,corridor),behind);
            return run;
        }
        // Fixed-width procedural columns. Compress high outliers instead of
        // chopping all the tops off on the same plane.
        internal float Limit(Vector3 foot,float radius,float height)
        {
            if(height<=0)return height;
            float d=Clearance(foot,radius,out float slope);
            if(d<=0f)return height;
            float roll=PerlinNoise(.071f*foot.x+13.8f,.056f*foot.z+15.2f);
            float top=(3.62f+slope*Max(0,d-radius))*(.77f+.23f*roll);
            float limit=Max(1.38f,top-foot.y);
            float free=Min(height,.6f*limit);
            float excess=height-free;
            return free+excess/(1+excess/(.4f*limit));
        }
        // Isotropic meshes shrink around their planted foot. As scale drops
        // their nearest point also moves outwards. Solve both together so
        // even rotated massif shoulders fit, without crushing distant peaks.
        internal float Fit(Vector3 foot,float radius,float height)
        {
            if(height<=0)return height;
            float d=Clearance(foot,radius,out float slope);
            if(d<=0f)return height;
            float room=Max(.94f,3.8f-foot.y);
            float k=Max(room/height,(room+slope*d)/(height+slope*radius));
            return height*Min(k,1f);
        }
        internal float Works(Vector3 foot,float radius,float height)
        {
            if(height<=0 || (foot.x>0 && foot.x<width && foot.z<0 && foot.z>-depth))return height;
            float d=Clearance(foot,radius,out float slope);
            float top=4.8f+Min(.36f,slope+.048f)*Max(0,d-radius);
            return Min(height,Max(1.9f,top-foot.y));
        }
        internal void Shape(Vector3 foot,float radius,ref float h,ref Vector3 lean)
        {
            float low=Limit(foot,radius+lean.magnitude,h);
            if(low>=h)return;
            lean*=low/h;
            h=low;
        }
    }
}

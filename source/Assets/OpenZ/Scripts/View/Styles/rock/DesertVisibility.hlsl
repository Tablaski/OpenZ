#ifndef OPENZ_DESERT_VISIBILITY_INCLUDED
#define OPENZ_DESERT_VISIBILITY_INCLUDED

float4 _OZNearRim; // reciprocal focus depth, strength, map width and height
float4 _OZRimEye;

// A border may be one continuous mesh. Decide per viewing ray, in
// map coordinates (east, south). The ray must go inland across every
// wall at this point AND reach playing ground behind the fragment.
// Protect the far side even for a low, oblique camera close to it.
float OZInlandRay(float3 world, float2 edge)
{
    float2 at=float2(world.x,-world.z);
    float2 ray=at-float2(_OZRimEye.x,-_OZRimEye.z);
    float2 toward=ray*sign(.5*_OZNearRim.zw-at);
    float2 inward=smoothstep(0.,.09,toward*rsqrt(max(dot(ray,ray),1e-5)));
    float drop=_OZRimEye.y-world.y;
    float2 ground=at+ray*(max(0.,world.y)/max(drop,.001));
    // Check clearance at the side the viewing ray crosses. A distant
    // projection past the far wall is not a reason to cover nearer
    // playable ground. The opposite wall fails the inward test itself.
    float2 room=lerp(ground,_OZNearRim.zw-ground,step(.5*_OZNearRim.zw,at));
    float2 side=1.-smoothstep(14.,21.,edge);
    float2 gate=1.-side*(1.-inward*smoothstep(.35,2.4,room)*smoothstep(0.,.35,drop));
    return min(gate.x,gate.y);
}

float OZDesertFade(float3 world, float3 normalWS)
{
    float fade=0;
    UNITY_BRANCH if (_OZNearRim.y>0 && all(abs(_WorldSpaceCameraPos-_OZRimEye.xyz)<0.05))
    {
        // A perimeter wall may be one enormous mesh. Cut by pixel, never
        // hide its opposite face or the units behind it. Keep a low sill.
        float2 edge=min(float2(world.x,-world.z),_OZNearRim.zw-float2(world.x,-world.z));
        float rim=1-smoothstep(12,17,min(edge.x,edge.y));
        float rel=-TransformWorldToView(world).z*_OZNearRim.x;
        float high=smoothstep(1.0,5.6,world.y);
        float close=1-smoothstep(0.27,0.44,rel);
        float cut=rim*high*(1-smoothstep(.70,.92,rel));
        // Desert Islands: the south mesa behind the fort has a second ledge.
        // Seen obliquely from outside the southern boundary, its back lip is
        // near the focus plane even when the wall below is fully cut away.
        // Extend just that upper shelf's falloff, including planted brush.
        UNITY_BRANCH if (all(abs(_OZNearRim.zw-float2(172,220))<.5) && _OZRimEye.z < -220)
        {
            float outside=smoothstep(0,8,-_OZRimEye.z-220);
            float shelf=outside * smoothstep(80,84,world.x)
                      * (1-smoothstep(111,118,world.x)) * (1-smoothstep(10,13,220+world.z));
            // The western end turns back along the inside lip. Stop the
            // silhouette from breaking into narrow points as the eye sweeps.
            float lowLip=2.95*smoothstep(6.2,8.4,220+world.z)
                *(1-smoothstep(87,90,world.x))*smoothstep(0,.5,world.y);
            cut=max(cut,shelf*smoothstep(2.25,3.97,world.y+lowLip)*(1-smoothstep(1.10,1.23,rel)));
            // Detached lower shoulder, visible from the west. Its far
            // face is part of the silhouette when looking back east.
            float shoulder=outside * smoothstep(69.6,70.8,world.x) * (1-smoothstep(73.7,75.2,world.x));
            float inland=220+world.z;
            float lip=smoothstep(8.15,9.42,inland+smoothstep(72,73.2,world.x))
                     * (1-smoothstep(11.6,13,inland)) * smoothstep(.12,.86,world.y);
            cut=max(cut,shoulder*lip*(1-smoothstep(.875,.941,rel)));
            // A recessed, inward-facing facet can survive the nearer fade
            // as a vertical line when seen almost exactly edge-on.
            float facing=abs(dot(normalWS,normalize(_OZRimEye.xyz-world)));
            float sliver=outside * smoothstep(.10,.34,normalWS.z) * (1-smoothstep(.15,.23,facing))
                        * smoothstep(.30,1.90,world.y) * (1-smoothstep(10.,14.,inland))
                        * (1-smoothstep(.74,.82,rel));
            cut=max(cut,sliver);
        }
        // From beyond the rim, remove the entire foreground cross
        // section over the field, including recessed faces at grazing
        // angles. Height-only clipping left thin upright facets at the
        // foot of the wall on oblique views of the Death Valley fort.
        float2 at=float2(world.x,-world.z);
        float2 eye=float2(_OZRimEye.x,-_OZRimEye.z);
        float2 rimSide=step(.5*_OZNearRim.zw,at);
        float2 outside=-lerp(eye,_OZNearRim.zw-eye,rimSide);
        // Use the entire near cross-section, even when the eye passes
        // directly above the rim. A depth ramp over the front face alone
        // leaves thin slices of back face and unsupported vegetation.
        float2 wall=1.-smoothstep(13.,19.,edge);
        float2 sameEdge=(1.-smoothstep(7.,15.,-outside))*wall;
        float visibility=lerp(max(close,cut),max(sameEdge.x,sameEdge.y),max(wall.x,wall.y));
        fade=max(fade,visibility*_OZNearRim.y*OZInlandRay(world,edge));
    }
    return fade;
}

// The plants use their support position. Apply the same height and
// depth coverage without interpreting leaf normals as cliff faces.
float OZDesertFade(float3 world) { return OZDesertFade(world,float3(0,0,0)); }

// All visible passes use the same subpixel coverage as the underlying sandstone.
void OZDesertClip(float4 positionCS, float fade)
{
    if (fade > 0.001)
    {
        uint2 p = (uint2)positionCS.xy;
        uint x0 = p.x & 1u, y0 = p.y & 1u, x1 = (p.x >> 1) & 1u, y1 = (p.y >> 1) & 1u;
        uint b = ((((x0 ^ y0) << 1) | y0) << 2) | (((x1 ^ y1) << 1) | y1);
        clip((1.0 - fade) - ((half)b + 0.5) / 16.0);
    }
}

#endif

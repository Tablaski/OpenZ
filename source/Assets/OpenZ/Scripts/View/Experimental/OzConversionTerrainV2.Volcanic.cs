// OpenZ-VK (GPL-3.0).
using System;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Experimental
{
    public partial class OzConversionTerrainV2
    {
        // Continue the volcanic bank over the edge of the playable grid. The outer
        // apron is scenery. Keep it out of the lava, height and navigation queries.
        static float RimDistance(ZMapData map,float x,float z) =>
            Mathf.Max(Mathf.Max(-x,x-map.width*2),Mathf.Max(-z,z-map.height*2));

        static float VolcanicShelf(ZMapData map,float x,float z,float terrain)
        {
            float d=RimDistance(map,x,z);
            if(d< -6 || (d<=0 && terrain<.9f)) return terrain;
            // Blend the shelf through the last few metres of solid rock where
            // there is room. At a walkable boundary keep the exact grid height.
            if(d<=0)
            {
                int left=Mathf.Max(0,Mathf.FloorToInt((x-1.6f)*.5f));
                int right=Mathf.Min(map.width-1,Mathf.FloorToInt((x+1.6f)*.5f));
                int top=Mathf.Max(0,Mathf.FloorToInt((z-1.6f)*.5f));
                int bottom=Mathf.Min(map.height-1,Mathf.FloorToInt((z+1.6f)*.5f));
                for(int j=top;j<=bottom;j++)
                for(int i=left;i<=right;i++)
                    if(!Solid(map,j*map.width+i)) return terrain;
            }
            float shoulder=Mask(map,Mathf.Clamp(x,1,map.width*2-1),Mathf.Clamp(z,1,map.height*2-1),Solid);
            float ridge=Mathf.PerlinNoise(x*.081f+1.6f,z*.083f+35);
            float cracks=Mathf.PerlinNoise(x*.34f+34,z*.32f+13)-.5f;
            float blend=Mathf.SmoothStep(0,1,(d+6)/6);
            float shelf=1.1f+3.45f*ridge+1.46f*cracks;
            float bank=Mathf.Lerp(terrain,shelf,shoulder*blend);
            float basin=Mathf.PerlinNoise(x*.072f+81,z*.083f+21)+cracks*.21f;
            float depression=Mathf.SmoothStep(0,1,(basin-.38f)*5.8f);
            float floor=.89f+2.6f*ridge+.85f*cracks-4.1f*depression;
            float lip=Mathf.SmoothStep(0,1,(d-13+cracks*6)/8);
            float crest=3.45f+3.1f*ridge+1.37f*cracks;
            float inner=Mathf.SmoothStep(0,1,d/(2.1f+4.4f*ridge));
            return Mathf.Lerp(Mathf.Lerp(bank,floor,inner),crest,lip);
        }

        void VolcanicShelfSurface(ZMapData map,List<Vector3> points,int stride,int step)
        {
            const float melt=-.30f;
            var lava=Resources.Load<Material>(OzLava.MaterialRes);
            if(!lava) return;
            var verts=new List<Vector3>();
            var colors=new List<Color>();
            var faces=new List<int>();
            var corners=new Dictionary<int,int>();
            for(int i=0;i<points.Count;i++)
            {
                var p=points[i];
                p.y=VolcanicShelf(map,p.x,-p.z,p.y);
                points[i]=p;
            }
            int Corner(int id)
            {
                if(corners.TryGetValue(id,out var index)) return index;
                var p=points[id];
                index=verts.Count;
                corners.Add(id,index);
                verts.Add(new Vector3(p.x,melt,p.z));
                // No wake, gameplay field or reaction to units for off-grid pools.
                colors.Add(new Color(Mathf.Clamp01((melt-p.y)*1.6f),.39f,6.5f/OzLavaIds.FieldSlots,0));
                return index;
            }
            for(int i=0;i+stride+1<points.Count;i++)
            {
                if((i+1)%stride==0) continue;
                var p=points[i];
                float d=RimDistance(map,p.x+step*.5f,-p.z+step*.5f);
                if(d<step || d>Apron-1) continue;
                if(p.y>melt && points[i+1].y>melt && points[i+stride].y>melt && points[i+stride+1].y>melt) continue;
                int a=Corner(i),b=Corner(i+1),c=Corner(i+stride),e=Corner(i+stride+1);
                faces.Add(a); faces.Add(b); faces.Add(c);
                faces.Add(c); faces.Add(b); faces.Add(e);
            }
            if(faces.Count==0) return;
            var field=new Color32[64*64];
            for(int y=0;y<64;y++)
            for(int x=0;x<64;x++)
            {
                float flow=Mathf.PerlinNoise(x*.24f,y*.24f);
                field[y*64+x]=new Color(.31f+flow*.29f,.68f-flow*.23f,.95f,.25f);
            }
            var look=new Material(lava);
            look.SetTexture("_FieldMap",NewTexture(64,64,field,true,"Outside lava flow"));
            look.SetVector("_FieldRect",new Vector4(-Apron,-2*map.height-Apron,.5f/(map.width+Apron),.5f/(map.height+Apron)));
            look.SetFloat("_OBase",look.GetFloat("_OBase")*.76f);
            AddV5SceneryMesh("Exterior melt",verts,faces,look,null,colors);
            Debug.Log($"[V7 lava] {mapId}: {faces.Count/6} exterior faces");
        }

        void BuildVolcanicVents(ZMapData map, Func<float, float, float> baseHeight, OzAiTerrainV4.Bridge[] bridges)
        {
            if (map.tiles?.Length != map.classes.Length) return;
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            var colors = new List<Color>();
            var placed = new List<Vector2>();
            var vents = IsPaletteV7 ? Resources.Load<OzBiomeV7Assets>(OzBiomeV7Assets.Resource)?.basaltVents : null;
            int textured = 0;
            var profile = IsPaletteV7 ? OzTerrainV8.For(map.planet) : null;
            var steam = profile != null ? new OzCaldera.Batch() : null;
            bool RimRock(int x, int z) => x < 0 || z < 0 || x >= map.width || z >= map.height ||
                Solid(map, z * map.width + x);
            bool SafeVent(Vector2 point, float radius)
            {
                foreach (Vector2 offset in new[] { Vector2.zero, Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                {
                    Vector2 tip = point + offset * radius;
                    if (!RimRock(Mathf.FloorToInt(tip.x / 2), Mathf.FloorToInt(tip.y / 2)) ||
                        Array.Exists(bridges, bridge => bridge.Clearance(tip.x, tip.y) > 0)) return false;
                }
                return true;
            }
            for (int z = 0; z < map.height; z++)
            for (int x = 0; x < map.width; x++)
            {
                if (Mathf.Min(Mathf.Min(x, z), Mathf.Min(map.width - 1 - x, map.height - 1 - z)) > 5) continue;
                int index = z * map.width + x;
                if (map.tiles[index] is not (260 or 263 or 267 or 334 or 354 or 389 or 406 or 425 or 448) || !Solid(map, index)) continue;
                if (!RimRock(x - 1, z) || !RimRock(x + 1, z) || !RimRock(x, z - 1) || !RimRock(x, z + 1)) continue;
                float q = Mathf.Repeat(Mathf.Sin(x * 12.9898f + z * 78.233f) * 43758.5453f, 1);
                if (q < .13f) continue;
                var p = new Vector2(x * 2 + 1, z * 2 + 1);
                p += new Vector2(Mathf.Sin(q * 61), Mathf.Cos(q * 42)) * 1.3f;
                float radius = 1.40f + .83f * q;
                if (placed.Exists(previous => (previous - p).sqrMagnitude < 135) || !SafeVent(p, radius)) continue;
                AddVent(p, radius, 1.1f + 1.24f * q, q);
                int neighbours = q > .50f ? 4 : 3;
                for (int n = 0; n < neighbours; n++)
                {
                    float angle = q * 6.28f + n * 2.37f;
                    float satelliteSize = .54f + .54f * Mathf.Repeat(q * 9 + n * .39f, 1);
                    var satellite = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) *
                        (radius + .49f + n * .4f);
                    if (SafeVent(satellite, satelliteSize))
                        AddVent(satellite, satelliteSize, satelliteSize * .83f, q + n * .17f);
                }
                placed.Add(p);
            }
            float width = map.width * 2, depth = map.height * 2;
            var landmarks = new List<Vector2>();
            foreach (Transform part in transform)
                if (part.name.StartsWith("L07_Volcano_",StringComparison.Ordinal)) landmarks.Add(new Vector2(part.position.x,-part.position.z));
            for (int side = 0; side < 4; side++)
            {
                float length = side < 2 ? width : depth;
                for (float along = 7; along < length - 7;)
                {
                    float q = Mathf.PerlinNoise(along * .173f + 8, side * 2.77f + 12);
                    // Offset clusters in two dimensions so the skyline does not follow a straight fence.
                    float scatter = Mathf.Repeat(along*.1731f + side*.719f + q*11.37f,1);
                    float across = IsPaletteV7 ? 5.85f + 6.7f*scatter + 1.65f*q : 8.2f + 7.4f * q;
                    var p = side switch
                    {
                        0 => new Vector2(along,-across),
                        1 => new Vector2(along,depth + across),
                        2 => new Vector2(-across,along),
                        _ => new Vector2(width + across,along)
                    };
                    if (!landmarks.Exists(point => (point - p).sqrMagnitude < 33))
                    {
                        float prominence = Mathf.PerlinNoise(along * .081f, side * 3 + 9);
                        float height = .9f + 2.95f * prominence * prominence;
                        if (IsPaletteV7) height = 6.9f + 8.6f*prominence*prominence + 3.65f*scatter;
                        float radius = .95f + height * .46f;
                        if (IsPaletteV7) radius = Mathf.Min(radius*1.14f,across*.70f);
                        AddVent(p,radius,height,q);
                        var axis = side < 2 ? Vector2.right : Vector2.up;
                        var normal = new Vector2(-axis.y,axis.x);
                        if (IsPaletteV7)
                        {
                            var outward = side switch {0=>Vector2.down,1=>Vector2.up,2=>Vector2.left,_=>Vector2.right};
                            int count = scatter>.68f ? 2 : 1;
                            for (int j=0;j<count;j++)
                            {
                                float drift=Mathf.Repeat(scatter*7.77f+j*.421f,1);
                                float offset=(j==0 ? -1 : 1)*radius*(.68f+.67f*drift);
                                float depthOffset=(j==1 ? .75f : -.49f)*radius*(.69f+.87f*drift);
                                float r=Mathf.Min(radius*(.49f+.32f*drift),(across+depthOffset)*.69f);
                                AddVent(p+axis*offset+outward*depthOffset,r,r*(1.15f+.82f*drift),q+j*.37f+drift);
                            }
                        }
                        else
                        {
                            AddVent(p - axis * (radius + 1) + normal * (q - .5f) * 2,.64f + q * .55f,.49f + q * .83f,q + .31f);
                            if (q > .42f)
                                AddVent(p + axis * (radius + 1.1f) - normal * (q - .38f) * 2,.52f + q * .53f,.49f + q * .62f,q + .66f);
                        }
                    }
                    if (IsPaletteV7 && scatter>.12f)
                    {
                        // Embed low outcrops in the foot of the outer slope.
                        var inward=side switch {0=>Vector2.up,1=>Vector2.down,2=>Vector2.right,_=>Vector2.left};
                        var tangent=side<2?Vector2.right:Vector2.up;
                        for(int j=0;j<3;j++)
                        {
                            float drift=Mathf.Repeat(q*41.7f+j*.347f,1);
                            float reach=Mathf.Repeat(scatter*13.7f+j*.613f,1);
                            var foot=p+inward*(across-3.8f+reach*6.6f)+tangent*(j*2.4f-2.4f);
                            float r=1.25f+1.42f*drift;
                            // Keep spires and their widest flutes inside solid cells.
                            if(!ClearShelf(foot,r*1.41f)) continue;
                            float height=.83f+2.23f*drift+reach*reach*4.3f;
                            AddVent(foot,r,height,scatter+drift);
                        }
                    }
                    along += IsPaletteV7 ? 6.7f + scatter * scatter * 8.2f : 7.2f + q * 5.4f;
                }
            }
            if (textured>0) Debug.Log($"[V7 ash] {mapId}: {textured} textured vents");
            if (steam != null && steam.v.Count > 0)
            {
                var plumeMesh = NewMesh("Caldera steam",steam.v);
                plumeMesh.SetNormals(steam.n);
                plumeMesh.SetUVs(0,steam.uv);
                plumeMesh.SetColors(steam.c);
                plumeMesh.SetTriangles(steam.indices,0);
                var bounds = plumeMesh.bounds;
                bounds.Expand(75f);
                plumeMesh.bounds = bounds;
                var plumeMaterial = new Material(Shader.Find("OpenZ/CalderaSteam"));
                generated.Add(plumeMaterial);
                plumeMaterial.SetTexture("_Grain",profile.noise);
                var plume = new GameObject("Caldera steam",typeof(MeshFilter),typeof(MeshRenderer));
                plume.transform.SetParent(transform,false);
                plume.GetComponent<MeshFilter>().sharedMesh = plumeMesh;
                var renderer = plume.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = plumeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (vertices.Count == 0) return;
            var basalt = new Material(Shader.Find("OpenZ/TeamLit")) { name = "Scoria vent rock" };
            basalt.SetFloat("_UseVertexColor", 1);
            basalt.SetFloat("_TeamMode", 0);
            basalt.SetFloat("_Smoothness", .21f);
            basalt.SetFloat("_Triplanar", 1);
            basalt.SetFloat("_OzAiRockV5", 2);
            if (IsPaletteV7) basalt.SetFloat("_OzAiRockV5Detail", 2);
            AddV5SceneryMesh("Volcanic rim vents", vertices, indices, basalt, null, colors);
            Debug.Log($"[AI map terrain] {mapId}: {vertices.Count / (IsPaletteV7 ? 161 : 80)} small and medium rim cones");

            bool ClearShelf(Vector2 p,float reach)
            {
                int x0=Mathf.Max(0,Mathf.FloorToInt((p.x-reach)*.5f));
                int x1=Mathf.Min(map.width-1,Mathf.FloorToInt((p.x+reach)*.5f));
                int z0=Mathf.Max(0,Mathf.FloorToInt((p.y-reach)*.5f));
                int z1=Mathf.Min(map.height-1,Mathf.FloorToInt((p.y+reach)*.5f));
                for(int z=z0;z<=z1;z++)
                for(int x=x0;x<=x1;x++)
                    if(!RimRock(x,z)) return false;
                foreach(var bridge in bridges)
                    if(bridge.DistanceOutsideApproaches(p.x,p.y)<reach+1) return false;
                foreach(var o in map.objects)
                    if(o.x>=x0-1 && o.x<=x1+1 && o.y>=z0-2 && o.y<=z1) return false;
                return true;
            }

            void AddVent(Vector2 center, float radius, float height, float phase)
            {
                if (IsPaletteV7)
                {
                    // Satellite cones can reach beyond the outer edge even
                    // when their parent stands well inside the apron. Bound
                    // their full rotated footprint and keep the aspect ratio.
                    float room=Apron-.5f-RimDistance(map,center.x,center.y);
                    if (room<=0) return;
                    float fit=Mathf.Min(1,room/(radius*1.415f));
                    height*=fit;
                    radius*=fit;
                }
                if(vents!=null && vents.Length>0)
                {
                    // The kit meshes point along local -Z. Bound all rotations by
                    // the footprint diagonal and leave the banks and objects clear.
                    if(radius<1.17f || !ClearShelf(center,radius*1.415f)) return;
                    var vent=vents[Mathf.FloorToInt(Mathf.Repeat(phase*11.37f,1)*vents.Length)];
                    var box=vent.mesh.bounds;
                    float scale=radius/Mathf.Max(box.extents.x,box.extents.y);
                    float baseY=baseHeight(center.x,center.y);
                    float sink=Mathf.Min(height*.27f,.43f+radius*.21f);
                    var root=new GameObject("Scoria vent",typeof(MeshFilter),typeof(MeshRenderer)) {layer=2};
                    var t=root.transform;
                    t.SetParent(transform,false);
                    t.localScale=new Vector3(scale,scale,(height+sink)/box.size.z);
                    t.localRotation=Quaternion.Euler(0,phase*781,0)*vent.rotation;
                    var pivot=new Vector3(box.center.x,box.center.y,box.max.z);
                    t.localPosition=new Vector3(center.x,baseY-sink,-center.y)
                        -t.localRotation*Vector3.Scale(pivot,t.localScale);
                    root.GetComponent<MeshFilter>().sharedMesh=vent.mesh;
                    root.GetComponent<MeshRenderer>().sharedMaterial=vent.material;
                    if (steam != null)
                        OzCaldera.AddPlume(steam,new Vector3(center.x,baseY+height,-center.y),2.38f,4.4f,.42f,.48f);
                    textured++;
                    return;
                }
                int sides = IsPaletteV7 ? 32 : 16;
                int first = vertices.Count;
                float ground = baseHeight(center.x, center.y);
                bool exterior = IsPaletteV7 && RimDistance(map,center.x,center.y)>0;
                if(exterior) ground=Mathf.Max(-.46f,ground);
                float lip = IsPaletteV7 ? .37f+.21f*Mathf.Repeat(phase*12.53f,1) : 0;
                for (int ring = 0; ring < 5; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float a = 2 * Mathf.PI * i / sides + phase * 2;
                    float uneven = Mathf.Sin(3 * a + phase) * .13f + Mathf.Cos(5 * a - phase) * .07f;
                    float reach = radius * (ring switch { 0 => 1, 1 => .69f, 2 => .37f, 3 => .28f, _ => .10f });
                    if (IsPaletteV7)
                    {
                        // Deep grooves at the foot give way to a narrower, broken lip.
                        uneven += .057f*Mathf.Sin(11*a+phase*19);
                        uneven+=.061f*Mathf.Cos(13*a+phase*53+ring*1.17f);
                        if (ring>=2) uneven*=.53f;
                        uneven+=.061f*Mathf.Sin(3*a+phase*37);
                        reach = radius * (ring switch { 0 => 1, 1 => .79f, 2 => lip, 3 => lip-.087f, _ => lip*.49f });
                        uneven+=.073f*Mathf.Sin(7*a+ring*1.24f+phase*93);
                    }
                    var point = center + reach * (1 + uneven) * new Vector2(Mathf.Cos(a), Mathf.Sin(a) * .83f);
                    float y = ring == 0 ? baseHeight(point.x, point.y) - .18f : ground + height *
                        (ring switch { 1 => .34f, 2 => 1 + uneven, 3 => .85f + uneven, _ => .53f });
                    if (IsPaletteV7)
                    {
                        if (ring>=2) point+=radius*.16f*new Vector2(Mathf.Sin(phase*25),Mathf.Cos(phase*25));
                        if (ring==0) y-=exterior ? 1.26f : .45f;
                        if (ring==1) y+=height*.09f*Mathf.Sin(4*a+phase*58);
                        if (ring==2 || ring==3) y=ground+height*((ring==2?1f:.965f)+.12f*Mathf.Sin(2*a+phase*23)+.049f*Mathf.Sin(9*a+phase*59));
                    }
                    vertices.Add(new Vector3(point.x, y, -point.y));
                    Color tone = ring switch
                    {
                        0 => new Color(.035f, .030f, .033f),
                        1 => new Color(.049f, .039f, .043f),
                        2 => new Color(.083f, .067f, .064f),
                        3 => new Color(.054f, .029f, .023f),
                        _ => new Color(.030f, .015f, .013f)
                    };
                    if (IsPaletteV7)
                    {
                        float grit = Mathf.PerlinNoise(point.x*1.35f,point.y*1.35f);
                        float ash = ring switch { 0 => .039f, 1 => .148f, 2 => .32f, 3 => .049f, _ => .011f };
                        float vein = .58f + .43f*Mathf.Sin(11*a+phase*13);
                        tone = new Color(ash,ash*.85f,ash*.71f)*(.43f+1.44f*grit)*(.51f+1.12f*vein);
                        if (ring==1 && vein<.28f && grit>.67f) tone=new Color(.28f,.071f,.031f);
                    }
                    colors.Add(tone * (1 + uneven * 1.55f));
                }
                if (IsPaletteV7)
                {
                    int floor=vertices.Count;
                    vertices.Add(new Vector3(center.x,ground+height*.39f,-center.y));
                    colors.Add(new Color(.009f,.004f,.003f));
                    for(int i=0;i<sides;i++)
                    {
                        indices.Add(first+4*sides+i);
                        indices.Add(first+4*sides+(i+1)%sides);
                        indices.Add(floor);
                    }
                }
                for (int ring = 0; ring < 4; ring++)
                for (int i = 0; i < sides; i++)
                {
                    int a = first + ring * sides + i, b = first + ring * sides + (i + 1) % sides;
                    indices.AddRange(new[] { a, b, a + sides, b, b + sides, a + sides });
                }
            }
        }

        void SeatVolcanicLandmarks(ZMapData map, Func<float, float, float> terrainHeight)
        {
            float width = 2 * map.width, depth = 2 * map.height;
            foreach (Transform landmark in transform)
            {
                if (!landmark.name.StartsWith("L07_Volcano_", StringComparison.Ordinal)) continue;
                var renderers = landmark.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0 || landmark.GetComponentInChildren<Collider>()) continue;
                var old = landmark.position;
                var location = new Vector2(old.x, -old.z);
                float west = -location.x, east = location.x - width, north = -location.y, south = location.y - depth;
                float outside = Mathf.Max(Mathf.Max(west,east),Mathf.Max(north,south));
                if (outside <= 0) continue;
                const float crest = 12f;
                location.x = Mathf.Clamp(location.x,12,width-12);
                location.y = Mathf.Clamp(location.y,12,depth-12);
                if (outside == west) location.x = -crest;
                else if (outside == east) location.x = width + crest;
                else location.y = outside == north ? -crest : depth + crest;
                landmark.localScale *= .62f;
                landmark.position = new Vector3(location.x, 0, -location.y);
                float bottom = float.PositiveInfinity;
                foreach (var renderer in renderers) bottom = Mathf.Min(bottom, renderer.bounds.min.y);
                landmark.position += Vector3.up * (terrainHeight(location.x, location.y) - bottom - .5f);
            }
        }
    }
}

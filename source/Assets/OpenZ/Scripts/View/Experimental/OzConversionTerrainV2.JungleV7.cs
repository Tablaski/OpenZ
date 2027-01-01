// OpenZ-VK (GPL-3.0).
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Experimental
{
    public partial class OzConversionTerrainV2
    {
        public bool IsPaletteV7 { get; private set; }

        // The collider already owns its copy of the original vertices. Seat
        // trees and the rendered shoreline on the same visual surface.
        static void JungleRim(ZMapData map,List<Vector3> vertices,OzJungleTerracesV4 terraces,
            OzAiTerrainV4.Bridge[] bridges)
        {
            for (int i=0;i<vertices.Count;i++)
            {
                var p=vertices[i];
                float x=p.x,z=-p.z;
                float outside=RimDistance(map,x,z);
                if (outside>0)
                {
                    float fold=Mathf.PerlinNoise(x*.108f+19,-z*.12f+24);
                    float shelf=Mathf.SmoothStep(0,1,(outside-.25f-fold*1.35f)/2.5f);
                    p.y=Mathf.Max(p.y,shelf*(3.25f+2.55f*fold));
                }
                else
                {
                    // The ravine solver assigns a single low floor to both dry
                    // and wet tiles. Build a muddy lip on the dry side where
                    // the pool would otherwise end in mid-air above that floor.
                    if (!terraces.HasTerraces || p.y>=0 || TerraceAdjustment(map,terraces,x,z,0)>=0) continue;
                    bool protectedSpan=false;
                    foreach(var bridge in bridges)
                        if (bridge.DistanceOutsideApproaches(x,z)<2) { protectedSpan=true; break; }
                    if (protectedSpan) continue;
                    float wet=Mask(map,x,z,Water);
                    float distance=7;
                    int col=(int)(x*.5f),row=(int)(z*.5f);
                    for(int j=Mathf.Max(0,row-3);j<=Mathf.Min(map.height-1,row+3);j++)
                    for(int k=Mathf.Max(0,col-3);k<=Mathf.Min(map.width-1,col+3);k++)
                    {
                        if(!Water(map,j*map.width+k)) continue;
                        float dx=x-2*k-1,dz=z-2*j-1;
                        distance=Mathf.Min(distance,Mathf.Sqrt(dx*dx+dz*dz));
                    }
                    float grain=Mathf.PerlinNoise(x*.65f+71,z*.65f+3)-.5f;
                    float dry=1-Mathf.SmoothStep(0,1,(wet+.13f*grain-.28f)/.66f);
                    float bank=Mathf.SmoothStep(0,1,(7-distance)*.25f);
                    // Match the depth on the other side of a terrace boundary.
                    // Otherwise the water shader reveals the rectangular step.
                    float bed=Mathf.Lerp(-.88f,-2.5f,Mask(map,x,z,Deep));
                    float shore=Mathf.Lerp(bed,-.034f+.18f*grain,dry);
                    p.y=Mathf.Lerp(p.y,Mathf.Max(p.y,shore),bank);
                }
                vertices[i]=p;
            }
        }

        // Split each shared edge only once. Adjacent triangles use the same midpoint,
        // including where the ground and cliff submeshes meet. Never edit the collider.
        Mesh JungleBankSurface(ZMapData map, Mesh original, List<Vector3> source, List<Vector2> uv,
            List<int>[] channels, OzAiTerrainV4.Bridge[] bridges, int stride, int step)
        {
            var points = new List<Vector3>(source);
            var coords = new List<Vector2>(uv);
            // Split the shoreline only after flattening the old terrain beneath the new
            // rock walls. Otherwise interpolated vertices retain the previous slope.
            bool ledges=map.planet=="desert";
            bool volcanic=map.planet=="volcanic";
            if(volcanic) VolcanicShelfSurface(map,points,stride,step);
            var walls=ledges ? PermanentLedges(map,points,coords,bridges,DryRimBacking(map,bridges)) : null;
            if(ledges || volcanic) source=points.GetRange(0,source.Count);
            // Preserve the unsplit surface's continuous slope weights at cliff crests.
            var normals = new List<Vector3>(original.normals);
            var mids = new Dictionary<(int, int), int>();
            var faces = new List<int>[channels.Length];
            int[] ring = new int[6];
            for (int s = 0; s < channels.Length; s++)
            {
                var old = channels[s];
                var triangles = faces[s] = new List<int>(old.Count);
                for (int i = 0; i < old.Count; i += 3)
                {
                    int a = old[i], b = old[i+1], c = old[i+2];
                    int count = 0;
                    for (int j = 0; j < 3; j++)
                    {
                        int from = old[i+j], to = old[i+(j+1)%3];
                        ring[count++] = from;
                        int mid = Edge(from, to);
                        if (mid >= 0) ring[count++] = mid;
                    }
                    if (count == 3)
                    {
                        triangles.Add(a); triangles.Add(b); triangles.Add(c);
                        continue;
                    }
                    int center = points.Count;
                    points.Add(Shape((source[a]+source[b]+source[c])/3));
                    normals.Add((normals[a]+normals[b]+normals[c]).normalized);
                    coords.Add((uv[a]+uv[b]+uv[c])/3);
                    for (int j = 0; j < count; j++)
                    {
                        triangles.Add(ring[j]); triangles.Add(ring[(j+1)%count]); triangles.Add(center);
                    }
                }
            }
            if(ledges)
            {
                var cliffs=faces[1];
                for(int i=0;i<cliffs.Count;i+=3)
                {
                    int a=cliffs[i],b=cliffs[i+1],c=cliffs[i+2];
                    var group=Mathf.Max(points[a].y,points[b].y,points[c].y)<.28f ? faces[0] : walls;
                    group.Add(a);group.Add(b);group.Add(c);
                }
                faces[1]=walls;
            }
            if(volcanic)
            {
                // Keep the ground's bank heat continuous through shallow shore triangles.
                var ground=new List<int>(faces[0].Count);
                var cliffFaces=new List<int>(faces[1].Count);
                for(int i=0;i<faces[1].Count;i+=3)
                {
                    int a=faces[1][i],b=faces[1][i+1],c=faces[1][i+2];
                    var p=(points[a]+points[b]+points[c])/3;
                    bool bank=RimDistance(map,p.x,-p.z)<0 &&
                        Mathf.Max(points[a].y,points[b].y,points[c].y)<.28f && Mask(map,p.x,-p.z,Lava)>.01f;
                    var group=bank ? ground : cliffFaces;
                    group.Add(a); group.Add(b); group.Add(c);
                }
                faces[1]=cliffFaces;
                for(int i=0;i<faces[0].Count;i+=3)
                {
                    int a=faces[0][i],b=faces[0][i+1],c=faces[0][i+2];
                    var p=(points[a]+points[b]+points[c])/3;
                    var group=RimDistance(map,p.x,-p.z)>0 && p.y>.32f ? cliffFaces : ground;
                    group.Add(a); group.Add(b); group.Add(c);
                }
                faces[0]=ground;
            }
            var mesh = NewMesh("Terrain banks V7", points);
            mesh.SetUVs(0, coords);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
            if(ledges || volcanic) mesh.RecalculateNormals();
            else
            {
                // Keep the unsplit crests inland. The rebuilt banks and the
                // outer shelf need normals from their visible slopes.
                mesh.RecalculateNormals();
                var rimNormals=mesh.normals;
                for (int i=0;i<points.Count;i++)
                    if (points[i].y<.32f || RimDistance(map,points[i].x,-points[i].z)>=0)
                        normals[i]=rimNormals[i];
                mesh.SetNormals(normals);
            }
            mesh.RecalculateBounds();
            return mesh;

            int Edge(int a, int b)
            {
                var p = (source[a]+source[b])*.5f;
                if (p.x < 1 || p.z > -1 || p.x > map.width*2-1 || -p.z > map.height*2-1) return -1;
                if (p.y < WaterLevel-.45f || (p.y > -.07f && p.y < .6f)) return -1;
                if (Mathf.Abs(source[a].y-source[b].y) < .055f) return -1;
                var key = a < b ? (a,b) : (b,a);
                if (mids.TryGetValue(key, out int index)) return index;
                index = points.Count;
                points.Add(Shape(p));
                normals.Add((normals[a]+normals[b]).normalized);
                coords.Add((uv[a]+uv[b])*.5f);
                mids.Add(key,index);
                return index;
            }

            Vector3 Shape(Vector3 p)
            {
                if (Mask(map,p.x,-p.z,Road) > .02f) return p;
                foreach (var bridge in bridges)
                    if (bridge.DistanceOutsideApproaches(p.x,-p.z)<1) return p;
                float rock = Mathf.SmoothStep(0,1,(p.y-.65f)*.7f);
                float ripple = Mathf.PerlinNoise(p.x*1.17f+13,p.z*1.17f)-.5f;
                float lip = Mathf.Clamp01(1-Mathf.Abs(p.y-WaterLevel)*3);
                if(volcanic && lip>0)
                {
                    float grain=Mathf.PerlinNoise(p.x*3.1f+7,p.z*3.6f+11)-.5f;
                    p.y+=(ripple*.34f+grain*.21f)*lip;
                }
                p.y += ripple*(lip*.105f+rock*.27f);
                return p;
            }
        }

        // L16 medians relative to the nearest pool. Use them as moisture bands:
        // the original surface must remain coincident with the picking mesh.
        static readonly float[] JungleBanks = { -.28f, .51f, .83f, 1.01f, 1.20f };

        void JungleV7(ZMapData map, Material groundLook, List<Vector3> vertices, int stride, int step,
            bool[] channel, OzAiTerrainV4.Bridge[] bridges)
        {
            int w = map.width, h = map.height;
            var profileV8 = OzTerrainV8.For(map.planet);
            var kit = Resources.Load<OzJungleV7Assets>("OpenZ/AiMaps/JungleV7");
            var reserved = new bool[w*h];
            var gravel = new float[w*h];
            var shade = new float[w*h];
            foreach (var obj in map.objects)
            {
                int radius = obj.ot == 2 ? 6 : 2;
                for (int j = Mathf.Max(0, obj.y - 2); j < Mathf.Min(h, obj.y + radius); j++)
                for (int i = Mathf.Max(0, obj.x - 2); i < Mathf.Min(w, obj.x + radius); i++)
                    reserved[j*w+i] = true;
            }
            OzPortfolioGenerator.ReserveJunglePaths(map,reserved,gravel);

            var bands = new Color32[w*h];
            var decor = new GameObject("Jungle V7 understory").transform;
            decor.SetParent(transform, false);
            var random = new System.Random(16);
            float Next() => (float)random.NextDouble();
            int instances = 0, painted=0;
            bool replaced=false;
            var layer=EditableDetails?new DetailLayer(decor):null;
            Transform manualParent=decor;
            var eligible=EditableDetails?new bool[w*h]:null;
            int sourceTile=-1;
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int k = j*w+i;
                bool wet = Water(map,k) || channel[k];
                int nearest = 16;
                for (int y = Mathf.Max(0,j-4); y <= Mathf.Min(h-1,j+4); y++)
                for (int x = Mathf.Max(0,i-4); x <= Mathf.Min(w-1,i+4); x++)
                {
                    int n = y*w+x;
                    if ((Water(map,n) || channel[n]) != wet)
                        nearest = Mathf.Min(nearest, (x-i)*(x-i)+(y-j)*(y-j));
                }
                int distance = Mathf.RoundToInt(Mathf.Sqrt(nearest));
                float humidity = 1 - JungleBanks[wet ? 0 : distance] / JungleBanks[4];
                float px = i*2+1, pz = j*2+1;
                float patch = Mathf.PerlinNoise(px*.078f+12,pz*.078f+5);
                bands[(h-1-j)*w+i] = new Color(Mathf.Clamp01(humidity),patch,gravel[k],1);
                if (!kit || reserved[k] || Road(map,k)) continue;
                bool protectedSpan = false;
                foreach (var bridge in bridges)
                    if (bridge.DistanceOutsideApproaches(px,pz) < .75f) { protectedSpan = true; break; }
                if (protectedSpan) continue;
                var detail=OzPortfolioMap.DetailAt(map,k);
                sourceTile=k;
                if(EditableDetails)eligible[k]=!wet;
                replaced=!EditableDetails&&detail!=null&&!wet;
                if(replaced)Place(detail.Plant,px,pz,detail.Scale,manual:true);
                float roll = Next();
                if (wet)
                {
                    if (distance > 2 || patch < .38f) continue;
                    if (distance==1 && roll>.91f && patch>.54f)
                        Place(13,px,pz,.47f+Next()*.24f);
                    if (distance==1 && roll<.18f)
                        Place(2,px,pz,.6f+Next()*.45f);
                    else if (roll < .42f)
                        Place(random.Next(2),px,pz,.65f+Next()*.52f,true);
                }
                else if (Solid(map,k))
                {
                    if (roll < .36f && patch > .39f)
                        Place(random.Next(9,13),px,pz,.55f+.37f*Next());
                    else if (roll < .55f) Place(7,px,pz,.45f+Next()*.47f);
                    else if (roll > .89f) Place(4,px,pz,.4f+Next()*.55f);
                }
                else if (distance == 1 && roll < .39f && patch > .35f)
                {
                    // Follow the channel rather than stamping the same plant on every tile.
                    for (int a=0; a<2; a++)
                    {
                        float x = px+Next()*1.8f-.9f, z = pz+Next()*1.8f-.9f;
                        int kind = a==0 ? (roll<.055f ? 8 : 2) : (Next()<.24f ? 4 : 3);
                        Place(kind,x,z,.36f+Next()*.42f);
                    }
                }
                else if (map.tiles?.Length==w*h && map.tiles[k]==OzPortfolioMap.JungleForest)
                {
                    bool nearRoad=false;
                    for(int y=Mathf.Max(0,j-1); y<=Mathf.Min(h-1,j+1); y++)
                    for(int x=Mathf.Max(0,i-1); x<=Mathf.Min(w-1,i+1); x++)
                        nearRoad |= Road(map,y*w+x) || reserved[y*w+x];
                    if(!nearRoad && roll<patch)
                        Place(random.Next(9,13),px,pz,.52f+.42f*Next());
                    else Place(3,px,pz,.31f+Next()*.35f);
                }
                else if (patch > .55f && roll < .18f)
                {
                    bool nearRoad = false;
                    for (int y=Mathf.Max(0,j-1); y<=Mathf.Min(h-1,j+1); y++)
                    for (int x=Mathf.Max(0,i-1); x<=Mathf.Min(w-1,i+1); x++)
                        nearRoad |= Road(map,y*w+x) || reserved[y*w+x];
                    if (!nearRoad && roll < .12f)
                        Place(roll<.05f ? 10 : roll<.085f ? 6 : 7,px,pz,.44f+Next()*.32f);
                    Place(3,px,pz,.31f+Next()*.35f);
                    Place(5,px+Next()-.5f,pz+Next()-.5f,.19f+Next()*.21f);
                }
            }

            replaced=false;
            sourceTile=-1;
            Texture2D bandTexture=null;
            void UpdateShade()
            {
                for(int k=0;k<bands.Length;k++)bands[k].a=(byte)(255*Mathf.Clamp01(1-shade[k]));
                if(!bandTexture)return;
                bandTexture.SetPixels32(bands);
                bandTexture.Apply(false,false);
            }
            if(EditableDetails)
            {
                var naturalShade=(float[])shade.Clone();
                RepaintDetails=edited=>{
                    naturalShade.CopyTo(shade,0);
                    manualParent=layer.Reset(edited);painted=0;
                    for(int i=0;i<eligible.Length;i++)
                        if(eligible[i]&&OzPortfolioMap.DetailAt(edited,i) is {} item)
                        {
                            shade[(h-1-i/w)*w+i%w]=0;
                            Place(item.Plant,2*(i%w)+1,2*(i/w)+1,item.Scale,manual:true);
                        }
                    UpdateShade();
                    Debug.Log($"[Portfolio refresh] {mapId}: {painted} painted tiles");
                };
                RepaintDetails(map);
            }
            if(painted>0)Debug.Log($"[Portfolio details] {mapId}: {painted} painted tiles");
            // Continue the L16 canopy beyond the playable rectangle. Never write to the
            // interior shade field for trees that sit on the exterior apron.
            if (kit)
                for(int j=-9;j<h+9;j++)
                for(int i=-9;i<w+9;i++)
                {
                    if(i>=0 && j>=0 && i<w && j<h) continue;
                    float x=2*i+.4f+Next()*1.2f, z=2*j+.4f+Next()*1.2f;
                    float grove=Mathf.PerlinNoise(x*.064f+17,z*.073f+6);
                    // Leave breaks in the skyline so the bank and the forest floor stay visible.
                    if(Next()<grove*.28f) Place(random.Next(9,13),x,z,.52f+.42f*Next());
                    else if(Next()<grove*.31f) Place(7,x,z,.47f+.34f*Next());
                }
            UpdateShade();
            bandTexture=NewTexture(w,h,bands,true,"Jungle shore V7",EditableDetails);
            groundLook.SetTexture("_OzJungleBands",bandTexture);
            var library = Resources.Load<OzBiomeV7Assets>(OzBiomeV7Assets.Resource);
            bool textured = library && library.jungleWall && library.jungleFloor;
            if (textured)
            {
                groundLook.SetTexture("_OzV7Forest",library.jungleFloor);
                groundLook.SetTexture("_OzV7JungleWall",library.jungleWall);
            }
            groundLook.SetFloat("_OzJungleV7",textured ? 2 : 1);
            // The converted material is created at runtime. Bind the same clock
            // that sets the authored ground's daylight and night smoothness.
            groundLook.SetFloat("_Smoothness",OzJungleAir.GroundSmoothDay);
            foreach(var root in gameObject.scene.GetRootGameObjects())
            foreach(var air in root.GetComponentsInChildren<Atmosphere>(true))
                if(air.preset==Atmosphere.Preset.Jungle) air.groundMaterial=groundLook;
            Debug.Log($"[Jungle V7] {mapId}: {instances} decorative meshes");

            void Place(int type,float x,float z,float size,bool floating=false,bool manual=false)
            {
                var plant = kit.plants[type];
                float gx = (x+Apron)/step, gz = (z+Apron)/step;
                int a = (int)gz*stride+(int)gx;
                float u = gx-(int)gx, v = gz-(int)gz;
                float height = u+v<=1
                    ? vertices[a].y*(1-u-v)+vertices[a+1].y*u+vertices[a+stride].y*v
                    : vertices[a+stride+1].y*(u+v-1)+vertices[a+stride].y*(1-u)+vertices[a+1].y*(1-v);
                if (floating && height > WaterLevel-.12f || !floating && type!=2 && type!=13 && height < WaterLevel-.06f) return;
                if (type==2 && height<WaterLevel-.8f) return;
                if (type>=9 && Mathf.Max(Mathf.Abs(vertices[a].y-height),Mathf.Abs(vertices[a+stride+1].y-height))>1.15f) return;
                float yaw=manual?0:360*Next();
                if(replaced&&!manual)return;
                if(manual)painted++;
                if (!floating && x>=0 && z>=0 && x<2*w && z<2*h)
                {
                    int cell=(h-1-(int)(z/2))*w+(int)(x/2);
                    shade[cell]=Mathf.Max(shade[cell],Mathf.Min(.68f,size*(type>=6 ? .85f : .45f)));
                }
                var go = new GameObject(plant.mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                go.layer=decor.gameObject.layer;
                go.transform.SetParent(manual?manualParent:decor,false);
                if(sourceTile>=0)layer?.Register(sourceTile,go);
                go.transform.localPosition = new Vector3(x,floating ? WaterLevel+.035f : type==13 ? WaterLevel-.08f : height-(type>=9 ? .46f*size : .045f),-z);
                go.transform.localRotation = Quaternion.Euler(0,yaw,0)*plant.rotation;
                go.transform.localScale = plant.scale*size;
                go.GetComponent<MeshFilter>().sharedMesh = plant.mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials = plant.materials;
                if (profileV8 != null)
                {
                    var variant = manual ? OzTerrainV8.Brush(type) : type switch
                    {
                        0 or 1 => profileV8.Variant(a,7,2),
                        2 => profileV8.Variant(a,2,1),
                        13 => profileV8.Variant(a,10,1),
                        >=9 => profileV8.Variant(a,4,3),
                        3 or 5 => profileV8.Variant(a,11,4),
                        _ => profileV8.Variant(a,0,2)
                    };
                    if (variant != null)
                    {
                        var bounds = Vector3.Scale(plant.mesh.bounds.size,plant.scale);
                        float fit = OzTerrainV8.Profile.Fit(variant,new Vector3(Mathf.Abs(bounds.x),Mathf.Abs(bounds.y),Mathf.Abs(bounds.z))) * size;
                        var spin = Quaternion.Euler(0,yaw,0);
                        go.transform.localPosition += spin * (variant.offset*fit);
                        go.transform.localRotation = spin * variant.rotation;
                        go.transform.localScale = variant.factor*fit;
                        go.GetComponent<MeshFilter>().sharedMesh = variant.mesh;
                        go.GetComponent<MeshRenderer>().sharedMaterials = variant.materials;
                    }
                }
                instances++;
            }
        }
    }
}

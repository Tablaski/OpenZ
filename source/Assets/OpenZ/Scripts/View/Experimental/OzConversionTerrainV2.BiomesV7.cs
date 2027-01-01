// OpenZ-VK (GPL-3.0).
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Experimental
{
    public partial class OzConversionTerrainV2
    {
        // Reference road and dry-ground medians from survey.py, in sRGB bytes.
        // City pools L17 and L18. L19 is a draft conversion and is not a paint source.
        static (Color32 road, Color32 soil) V7Palette(string world) => world switch
        {
            "desert" => (new Color32(131,126,129,255), new Color32(159,124,97,255)),
            "volcanic" => (new Color32(71,68,71,255), new Color32(87,79,76,255)),
            "arctic" => (new Color32(218,217,216,255), new Color32(232,237,244,255)),
            _ => (new Color32(85,84,84,255), new Color32(97,93,86,255))
        };

        // Encode the water shader's virtual depth, signed shore distance, actual ground
        // elevation and channel weight. Recompute from the current map, including spans.
        void BindDesertBed(ZMapData map, Material waterLook, List<Vector3> bed, int stride, int step)
        {
            int samples = Mathf.Clamp(1536 / (2 * Mathf.Max(map.width,map.height)), 1, 4);
            int width = 2*map.width*samples, height = 2*map.height*samples;
            var elevations = new float[width*height];
            var distances = new float[width*height];
            float unit = 1f/samples;
            for (int j=0;j<height;j++)
            for (int i=0;i<width;i++)
            {
                float x=(Apron+(i+.5f)*unit)/step, y=(Apron+(height-j-.5f)*unit)/step;
                int k=(int)y*stride+(int)x;
                float u=x-(int)x, v=y-(int)y;
                elevations[j*width+i]=Mathf.Lerp(
                    Mathf.Lerp(bed[k].y,bed[k+1].y,u),
                    Mathf.Lerp(bed[k+stride].y,bed[k+stride+1].y,u),v);
                distances[j*width+i]=4;
            }
            // Two chamfer passes with the shoreline interpolated between samples.
            void Visit(int k, int n, float length)
            {
                float a=elevations[k]-WaterLevel, b=elevations[n]-WaterLevel;
                float distance=(a<0)!=(b<0) ? length*Mathf.Abs(a/(a-b)) : distances[n]+length;
                distances[k]=Mathf.Min(distances[k],distance);
            }
            for (int dir=1;dir>=-1;dir-=2)
            for (int j=dir>0?0:height-1;j>=0 && j<height;j+=dir)
            for (int i=dir>0?0:width-1;i>=0 && i<width;i+=dir)
            {
                int k=j*width+i;
                if (i-dir>=0 && i-dir<width) Visit(k,k-dir,unit);
                if (j-dir<0 || j-dir>=height) continue;
                int n=k-dir*width;
                Visit(k,n,unit);
                if(i>0) Visit(k,n-1,unit*1.414214f);
                if(i+1<width) Visit(k,n+1,unit*1.414214f);
            }
            var pixels=new Color32[distances.Length];
            for (int k=0;k<pixels.Length;k++)
            {
                float sd=elevations[k]<WaterLevel ? distances[k] : -distances[k];
                float across=Mathf.SmoothStep(0,1,sd/2.5f);
                pixels[k]=new Color(across,(sd+2)/6,(elevations[k]+1.6f)/2.2f,across);
            }
            waterLook.SetTexture("_BedMap",NewTexture(width,height,pixels,true,"V7 river bed"));
            waterLook.SetVector("_BedRect",new Vector4(0,-2*map.height,2*map.width,2*map.height));
            waterLook.SetVector("_BedEncode",new Vector4(1.2f,-2,6,-1.6f));
            waterLook.SetVector("_BedEncodeY",new Vector4(2.2f,0,0,0));
            waterLook.SetFloat("_UseBedMap",1);
            waterLook.EnableKeyword("_WATER_BEDMAP");
        }

        // Only a live retouch preview retains the optional redraw callback.
        internal bool EditableDetails;
        internal System.Action<ZMapData> RepaintDetails;
        sealed class DetailLayer
        {
            readonly Transform parent;
            Transform painted;
            readonly Dictionary<int,List<GameObject>> original=new();
            internal DetailLayer(Transform parent){this.parent=parent;}
            internal void Register(int tile,GameObject part)
            {
                if(!original.TryGetValue(tile,out var parts))original[tile]=parts=new List<GameObject>();
                parts.Add(part);
            }
            internal Transform Reset(ZMapData grid)
            {
                foreach(var pair in original)
                    foreach(var part in pair.Value)part.SetActive(OzPortfolioMap.DetailAt(grid,pair.Key)==null);
                if(painted){painted.gameObject.SetActive(false);UnityEngine.Object.Destroy(painted.gameObject);}
                painted=new GameObject("Painted details").transform;
                painted.SetParent(parent,false);
                return painted;
            }
        }
        void BiomeDetailsV7(ZMapData map, Material surface, Mesh display, OzAiTerrainV4.Bridge[] bridges,
            OzArcticV6Assets winter)
        {
            var library = Resources.Load<OzBiomeV7Assets>(OzBiomeV7Assets.Resource);
            if (!library) { Debug.LogWarning("V7 biome library unavailable"); return; }
            var profileV8 = OzTerrainV8.For(map.planet);
            var models = new Dictionary<string,OzBiomeV7Assets.Part[]>();
            foreach (var model in library.models) models[model.key] = model.parts;
            int width = map.width, height = map.height;
            var zones = new Color32[width*height];
            var reserved = new bool[zones.Length];
            // Only the material uses these anchors. The scar stays on the ground
            // after a rock breaks, independently of its collider and intact model.
            var rockBeds = map.planet == "city" ? new bool[zones.Length] : null;
            foreach (var obj in map.objects)
            {
                int anchor = obj.y + 2;
                if (rockBeds != null && obj.Type == "rock" && obj.x >= 0 && obj.x < width &&
                    anchor >= 0 && anchor < height)
                    rockBeds[anchor * width + obj.x] = true;
                int span = obj.ot == 2 ? (obj.Type.StartsWith("fort_") ? 8 : 5) : 2;
                for (int j=Mathf.Max(0,obj.y-1);j<Mathf.Min(height,obj.y+span);j++)
                for (int i=Mathf.Max(0,obj.x-1);i<Mathf.Min(width,obj.x+span);i++)
                    reserved[j*width+i] = true;
            }
            var parent = new GameObject("Biome V7 details").transform;
            parent.SetParent(transform,false);
            var layer=EditableDetails?new DetailLayer(parent):null;
            var drawParent=parent;
            var eligible=EditableDetails?new bool[zones.Length]:null;
            int sourceTile=-1;
            var rng = new System.Random(701+width*31+height);
            float Next() => (float)rng.NextDouble();
            var vertices = display.vertices;
            // Snow banks and concrete aprons may have their own topology. Sample
            // the actual visible triangles in the neighbourhood of each prop.
            var cells = new List<int>[width*height];
            var indices = display.triangles;
            for (int t=0;t<indices.Length;t+=3)
            {
                var a=vertices[indices[t]];
                var b=vertices[indices[t+1]];
                var c=vertices[indices[t+2]];
                int left=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))*.5f));
                int top=Mathf.Max(0,Mathf.FloorToInt(-Mathf.Max(a.z,Mathf.Max(b.z,c.z))*.5f));
                int right=Mathf.Min(width-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))*.5f));
                int bottom=Mathf.Min(height-1,Mathf.FloorToInt(-Mathf.Min(a.z,Mathf.Min(b.z,c.z))*.5f));
                for (int j=top;j<=bottom;j++)
                for (int i=left;i<=right;i++) (cells[j*width+i] ??= new List<int>(12)).Add(t);
            }
            bool town=map.planet=="city", hot=map.planet=="volcanic", snow=map.planet=="arctic";
            var slabs=new List<Vector3>();
            var faces=new List<int>();
            var slabUV=new List<Vector2>();
            OzArcticV6Assets snowPalette=winter;
            int painted=0;
            void PaintDetail(OzPortfolioMap.Detail item,float x,float z)
            {
                float y=SurfaceHeight(x,z);
                if(float.IsInfinity(y))return;
                float scale=item.Scale;
                var origin=new Vector3(x,y-(town?.025f:.07f)*scale,-z);
                var rotation=Quaternion.identity;
                if(item.Model=="slab")
                {
                    int start=slabs.Count;
                    void Corner(int u,int v)
                    {
                        float px=x+(u*2-1)*.99f,pz=z+(v*2-1)*.99f;
                        float level=SurfaceHeight(px,pz);
                        slabs.Add(new Vector3(px,(float.IsInfinity(level)?y:level)+.025f,-pz));
                        slabUV.Add(new Vector2(u,v));
                    }
                    Corner(0,0);Corner(1,0);Corner(1,1);Corner(0,1);
                    faces.Add(start);faces.Add(start+1);faces.Add(start+2);
                    faces.Add(start);faces.Add(start+2);faces.Add(start+3);
                }
                else if(snow)
                {
                    if(!snowPalette)snowPalette=Resources.Load<OzArcticV6Assets>(OzArcticV6Assets.Resource);
                    if(!snowPalette)return;
                    bool stone=item.Model=="boulder", tall=item.Model=="pine";
                    var mesh = stone ? snowPalette.rimBoulder : tall ? snowPalette.rimTall : snowPalette.rimSmall;
                    var brush = OzTerrainV8.Brush(item.Plant,item.Model);
                    if (brush != null)
                    {
                        float fit = OzTerrainV8.Profile.Fit(brush,mesh.bounds.size)*scale;
                        Draw(brush.mesh,brush.materials[0],origin+brush.offset*fit,brush.rotation,brush.factor*fit);
                    }
                    else Draw(mesh,stone?snowPalette.boulderMaterial:tall?snowPalette.tallMaterial:snowPalette.smallMaterial,
                        origin,rotation,Vector3.one*scale);
                }
                else foreach(var part in models[item.Model])
                    Draw(part.mesh,part.material,origin+part.position*scale,part.rotation,part.scale*scale);
                painted++;
            }
            StreetLights.Clear();
            if (town && library.quay) QuayPosts(map,library.quay,bridges,SurfaceHeight);
            float SurfaceHeight(float px,float pz)
            {
                if(px<0 || pz<0 || px>=2*width || pz>=2*height) return float.NegativeInfinity;
                var cell=cells[(int)(pz*.5f)*width+(int)(px*.5f)];
                if(cell==null) return float.NegativeInfinity;
                float elevation=float.NegativeInfinity;
                foreach(int tri in cell)
                {
                    var a=vertices[indices[tri]];
                    var u=vertices[indices[tri+1]]-a;
                    var v=vertices[indices[tri+2]]-a;
                    float det=u.x*v.z-u.z*v.x;
                    if(Mathf.Abs(det)<.00001f) continue;
                    float s=((px-a.x)*v.z+(pz+a.z)*v.x)/det;
                    float t=(-u.x*(pz+a.z)-u.z*(px-a.x))/det;
                    if(s<-.001f || t<-.001f || s+t>1.001f) continue;
                    elevation=Mathf.Max(elevation,a.y+s*u.y+t*v.y);
                }
                return elevation;
            }
            for (int j=0;j<height;j++)
            for (int i=0;i<width;i++)
            {
                int k=j*width+i;
                float px=2*i+1, pz=2*j+1;
                float patch=Mathf.PerlinNoise(px*.085f+4,pz*.085f+11);
                int coast=16, lane=16, rock=16, bed=16;
                Vector2Int roadDirection=default;
                for (int y=Mathf.Max(0,j-3);y<=Mathf.Min(height-1,j+3);y++)
                for (int x=Mathf.Max(0,i-3);x<=Mathf.Min(width-1,i+3);x++)
                {
                    int n=y*width+x;
                    int d=(x-i)*(x-i)+(y-j)*(y-j);
                    if (Wet(map,n)) coast=Mathf.Min(coast,d);
                    if (Solid(map,n)) rock=Mathf.Min(rock,d);
                    if (rockBeds != null && rockBeds[n]) bed=Mathf.Min(bed,d);
                    if (Road(map,n) && d<lane) {lane=d;roadDirection=new Vector2Int(x-i,y-j);}
                }
                int texel=(height-1-j)*width+i;
                float dust = 1 - Mathf.Sqrt(rock) * .25f;
                if (bed < 9 && coast > 0 && lane > 0)
                {
                    bool approach = false;
                    foreach (var bridge in bridges)
                        if (bridge.DistanceOutsideApproaches(px,pz) < 1.5f) { approach = true; break; }
                    if (!approach) dust = Mathf.Max(dust, 1 - Mathf.Sqrt(bed) * .29f);
                }
                zones[texel]=new Color(1-Mathf.Sqrt(coast)*.25f,dust,patch,1);
                if (reserved[k] || lane==0 || coast==0) continue;
                bool clear=true;
                foreach (var bridge in bridges)
                    if (bridge.DistanceOutsideApproaches(px,pz)<2) {clear=false;break;}
                if (!clear) continue;
                // Keep consuming the original random stream so one stamp cannot move distant scenery.
                var detail=OzPortfolioMap.DetailAt(map,k);
                sourceTile=k;
                if(EditableDetails)eligible[k]=true;
                else if(detail!=null)PaintDetail(detail,px,pz);
                float roll=Next(), yaw=360*Next();
                string key=null;
                float size=.72f+.42f*Next();
                if (town)
                {
                    bool curb=lane==1 && rock>1 && coast>1;
                    bool quay=coast==1 && rock>1;
                    if (!curb && !quay) continue;
                    // The authored round lamp extends along local +X.
                    yaw=Mathf.Atan2(roadDirection.x,-roadDirection.y)*Mathf.Rad2Deg-90;
                    bool spaced=true;
                    foreach(var lamp in StreetLights)
                    {
                        float dx=lamp.x-px, dz=lamp.z+pz;
                        if(dx*dx+dz*dz<110) { spaced=false; break; }
                    }
                    if (spaced && roll<.45f)
                    {
                        zones[texel].a=129;
                        StreetLights.Add(new NightLampPlacement { id=$"v7_{i}_{j}",x=px,z=-pz,yaw=yaw });
                        continue;
                    }
                    if (!curb || roll>.061f) continue;
                    key=roll<.013f ? "C04" : roll<.031f ? "C09" : "C06";
                    if (key=="C04") yaw+=90;
                    size=.86f;
                }
                else if (snow)
                {
                    if (!winter || lane<2 || patch<.46f) continue;
                    if (rock<=1 && roll<.18f) key=roll<.06f ? "pine" : "boulder";
                    else if (roll<.047f && coast>=2) key="small";
                    else continue;
                    size*=key=="pine" ? .75f : .57f;
                }
                else if (hot)
                {
                    if (rock==0 && roll<.11f) {key=roll<.03f ? "L07_GreyPillars_1" : "L07_BrownCone_1";size*=.39f;}
                    else if (rock<=2 && roll<.14f && lane>1) {key=Next()<.5f ? "V01" : "V02";size*=.56f;}
                    else if (coast<=2 && roll<.22f) {key="L07_BrownCone_1";size*=.19f;}
                    else continue;
                }
                else
                {
                    if (patch>.57f && roll<.12f && lane>1) key=roll<.04f ? "SD1_CactusA" : "SD1_CactusB";
                    else if (roll<.06f && patch>.41f) key="SD1_Shrub";
                    else if (roll<.15f && (rock<3 || coast<3)) key=roll<.095f ? "SD1_StoneA" : "SD1_StoneB";
                    else continue;
                }
                if (!town) {px+=Next()*1.1f-.55f;pz+=Next()*1.1f-.55f;}
                if(!EditableDetails&&detail!=null)continue;
                float elevation=SurfaceHeight(px,pz);
                if (elevation<-.27f || (town && elevation>.45f)) continue;
                var origin=new Vector3(px,elevation-(town ? .025f : rock==0 ? .24f : .07f)*size,-pz);
                var rotation=Quaternion.Euler(0,yaw,0);
                var variant = town ? profileV8?.Variant(k,0,4) : snow ? key switch
                {
                    "pine" => profileV8?.Variant(k,0,2),
                    "boulder" => profileV8?.Variant(k,3,2),
                    _ => profileV8?.Variant(k,5,1)
                } : null;
                if (variant != null)
                {
                    var bounds = snow ? (key=="pine" ? winter.rimTall : key=="boulder" ? winter.rimBoulder : winter.rimSmall).bounds.size
                        : Vector3.one * 2;
                    float fit = OzTerrainV8.Profile.Fit(variant,bounds) * size;
                    Draw(variant.mesh,variant.materials[0],origin+rotation*(variant.offset*fit),
                        rotation*variant.rotation,variant.factor*fit);
                }
                else if (snow)
                {
                    bool stone=key=="boulder", tall=key=="pine";
                    Draw(stone ? winter.rimBoulder : tall ? winter.rimTall : winter.rimSmall,
                        stone ? winter.boulderMaterial : tall ? winter.tallMaterial : winter.smallMaterial,
                        origin,rotation,Vector3.one*size);
                }
                else foreach (var part in models[key])
                    Draw(part.mesh,part.material,origin+rotation*(part.position*size),rotation*part.rotation,part.scale*size);
                zones[texel].a=(byte)(town?184:148);
            }
            Mesh concrete=null;
            Material slabMaterial=null;
            void FinishDetails()
            {
                if(slabs.Count==0)return;
                if(!concrete)concrete=NewMesh("Painted concrete",slabs);
                else
                {
                    concrete.Clear();
                    concrete.indexFormat=slabs.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
                    concrete.SetVertices(slabs);
                }
                var mesh=concrete;
                mesh.SetUVs(0,slabUV);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();
                var material=slabMaterial??=CityBorderConcrete();
                if(library.cityPanel)material.SetTexture("_BaseMap",library.cityPanel);
                material.SetFloat("_TopBlend",0);
                material.SetFloat("_TriScale",.224f);
                material.SetColor("_BaseColor",new Color(.79f,.79f,.78f));
                Draw(mesh,material,Vector3.zero,Quaternion.identity,Vector3.one);
            }
            sourceTile=-1;
            Texture2D zoneTexture=null;
            // Keep the original lamp spacing independent of stamps. Hide a lamp
            // and its baked shadow when a painted item takes its place.
            void RemoveCoveredLights(ZMapData edited)
            {
                if(!town)return;
                StreetLights.RemoveAll(lamp=>{
                    int x=(int)(lamp.x/2),y=(int)(-lamp.z/2);
                    if(OzPortfolioMap.DetailAt(edited,y*width+x)==null)return false;
                    zones[(height-1-y)*width+x].a=255;
                    return true;
                });
            }
            if(EditableDetails)
            {
                var original=(Color32[])zones.Clone();
                var lights=StreetLights.ToArray();
                RepaintDetails=edited=>{
                    original.CopyTo(zones,0);
                    StreetLights.Clear();
                    StreetLights.AddRange(lights);
                    RemoveCoveredLights(edited);
                    drawParent=layer.Reset(edited);
                    painted=0;slabs.Clear();faces.Clear();slabUV.Clear();
                    for(int i=0;i<eligible.Length;i++)
                        if(eligible[i]&&OzPortfolioMap.DetailAt(edited,i) is {} item)
                        {
                            zones[(height-1-i/width)*width+i%width].a=255;
                            PaintDetail(item,2*(i%width)+1,2*(i/width)+1);
                        }
                    if(zoneTexture)
                    {
                        zoneTexture.SetPixels32(zones);
                        zoneTexture.Apply(false,false);
                    }
                    FinishDetails();
                    drawParent=parent;
                    Debug.Log($"[Portfolio refresh] {mapId}: {painted} painted tiles");
                };
                RepaintDetails(map);
            }
            else { RemoveCoveredLights(map); FinishDetails(); }
            if(painted>0)Debug.Log($"[Portfolio details] {mapId}: {painted} painted tiles");
            if (town || hot) BankDetails(map,bridges,reserved,models,parent,SurfaceHeight);
            if (map.planet=="desert") ShadePalms(map,bridges);
            var palette=V7Palette(map.planet);
            surface.SetColor("_OzV7Road",palette.road);
            surface.SetColor("_OzV7Soil",palette.soil);
            if(town && library.cityTop)
            {
                surface.SetTexture("_OzV7Ledge",library.cityTop);
                surface.SetFloat("_ShadowLift",.20f);
            }
            surface.SetFloat("_OzBiomeV7",1);
            zoneTexture=NewTexture(width,height,zones,true,"V7 terrain zones",EditableDetails);
            surface.SetTexture("_OzV7Zones",zoneTexture);
            Debug.Log($"[Biome V7] {mapId}: {parent.childCount} decorative parts, {surface.shader.name}");

            void Draw(Mesh mesh,Material mat,Vector3 position,Quaternion orientation,Vector3 scale)
            {
                var item=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                item.layer=parent.gameObject.layer;
                item.transform.SetParent(drawParent,false);
                if(sourceTile>=0)layer?.Register(sourceTile,item);
                item.transform.SetLocalPositionAndRotation(position,orientation);
                item.transform.localScale=scale;
                item.GetComponent<MeshFilter>().sharedMesh=mesh;
                item.GetComponent<MeshRenderer>().sharedMaterial=mat;
            }
        }
    }
}

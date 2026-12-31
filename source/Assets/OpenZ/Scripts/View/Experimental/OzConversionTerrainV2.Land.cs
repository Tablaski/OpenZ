// OpenZ-VK (GPL-3.0).
using OpenZ.Sim;
using UnityEngine;

namespace OpenZ.Experimental
{
    public partial class OzConversionTerrainV2
    {
        Material LandGround(ZMapData map, PaletteV3 palette, bool useV4)
        {
            bool jungle = map.planet == "jungle", city = map.planet == "city";
            bool lanes = IsPaletteV7 && (city || map.planet == "desert");
            bool plates = city && lanes;
            int resolution = city || lanes ? 12 : 6;
            if (palette != null) resolution = Mathf.Min(resolution, 1536 / Mathf.Max(map.width, map.height));
            int w = map.width * resolution, h = map.height * resolution;
            var paint = new Color32[w * h];
            var weightsA = new Color32[w * h];
            var weightsB = jungle ? new Color32[w * h] : null;
            var weightsC = jungle ? new Color32[w * h] : null;
            var leaves = jungle && palette != null ? new Color32[w * h] : null;
            var approaches = city && IsPaletteV5 ? OzAiTerrainV5.CityBridgeApproachRoads(map) : null;
            TileRole surfaceRoad = approaches == null ? Road : (data, index) => Road(data, index) || approaches[index];
            if (plates) surfaceRoad = CityRoadSurface(map, surfaceRoad);
            var roadEdges = plates ? null : RoadEdges(map, surfaceRoad);
            var groundColor = jungle ? new Color32(71, 105, 45, 255)
                : city ? new Color32(141, 139, 130, 255) : new Color32(212, 158, 100, 255);
            var roadColor = jungle ? new Color32(110, 103, 74, 255)
                : city ? new Color32(73, 78, 83, 255) : new Color32(128, 122, 109, 255);
            var bankColor = jungle ? new Color32(81, 69, 42, 255)
                : city ? new Color32(134, 127, 106, 255) : new Color32(175, 125, 79, 255);
            PaintGroundRows(h, row =>
            {
                for (int col = 0; col < w; col++)
                {
                    float x = (col + .5f) * 2 / resolution, z = (h - row - .5f) * 2 / resolution;
                    float noise = Mathf.PerlinNoise(x * .12f, z * .12f);
                    float coarse = Mathf.PerlinNoise(z * .048f + 29, x * .048f);
                    float warp = plates ? 0 : (noise - .5f) * (city ? .06f : .16f);
                    float rawRoad = plates ? CityRoadField(map, surfaceRoad, x, z)
                        : Mask(map, x + warp, z - warp, surfaceRoad);
                    float road = RoadBlend(rawRoad, useV4, .21f, .58f);
                    if (plates)
                    {
                        // Both City scenes use 2 m beveled plates. Keep road distance,
                        // plate coverage and lane paint separate as in the authored field.
                        int tile=row*w+col;
                        float pavement=1-Mathf.SmoothStep(0,1,(rawRoad-.45f)*9);
                        float ink=road>.65f ? LanePaint(map,surfaceRoad,x,z,true) : 0;
                        weightsA[tile]=new Color(rawRoad,pavement,ink,0);
                        Color paving=new Color32(94,93,95,255);
                        Color asphalt=new Color32(65,64,67,255);
                        float patch=Mathf.PerlinNoise(x*.37f+4,z*.37f+13);
                        Color baseTone=Color.Lerp(paving,asphalt,Mathf.SmoothStep(0,1,(rawRoad-.445f)*9));
                        baseTone*=.77f+.21f*noise+.15f*coarse+.10f*patch;
                        baseTone.a=1;
                        paint[tile]=baseTone;
                        continue;
                    }
                    float wet = Mask(map, x, z, Wet);
                    float solid = Mask(map, x, z, Solid);
                    float bank = Mathf.Clamp01(wet * 2.15f);
                    int index = row * w + col;
                    var terrainRoles = palette?.Sample(map, x, z, noise) ?? Vector2.zero;
                    Color color = Color.Lerp(Color.Lerp(groundColor, bankColor, bank), roadColor, road);
                    float shade = .89f + noise * .12f + coarse * .13f;
                    if (city)
                    {
                        // The offset concrete joints are independent of the gameplay tile edges.
                        float slabX = x + (Mathf.Floor(z / 6) % 2) * 4;
                        float joints = Mathf.Min(GridDistance(slabX, 8), GridDistance(z, 6));
                        shade *= Mathf.Lerp(.82f, 1, Mathf.Lerp(Mathf.SmoothStep(0, 1, joints / .12f), 1, road));
                    }
                    color *= shade;
                    if (palette != null)
                        color = PaletteV3.LandPaint(map.planet, terrainRoles, wet, solid, rawRoad, road, noise, coarse, x, z, IsPaletteV5);
                    float mark = !jungle && road > .65f ? RoadMark(map, roadEdges, x, z, city) : -.5f;
                    color = Color.Lerp(color, city ? new Color(.73f, .67f, .43f) : new Color(.84f, .76f, .56f),
                        Mathf.SmoothStep(0, 1, (mark + .035f) * 12) * .8f);
                    color.a = 1;
                    paint[index] = color;
                    if (jungle)
                    {
                        float grass = (1 - road) * (1 - bank) * (1 - solid);
                        float verge = (1 - road) * Mathf.Max(bank * (1 - wet), solid * .48f);
                        weightsA[index] = new Color(grass, verge, bank * (1 - road) * .55f, solid * (1 - road));
                        weightsB[index] = new Color(wet * .30f, road, wet, solid * (1 - road) * .45f);
                        weightsC[index] = new Color(0, Mathf.Lerp(.84f, 1, coarse), wet * .34f, 0);
                        if (leaves != null)
                        {
                            float mud = Mathf.Max(bank * .86f, terrainRoles.y * (.72f + noise * .28f)) * (1 - road) * (1 - solid);
                            float moss = terrainRoles.x * (.57f + coarse * .4f);
                            float vergeBlend = Mathf.Max(verge, moss * grass * .66f);
                            weightsA[index] = new Color(grass * (1 - mud) * (1 - moss * .58f), vergeBlend * (1 - mud * .68f),
                                mud, solid * (1 - road));
                            weightsB[index] = new Color(wet * .4f, road, wet * 1.1f, solid * (1 - road) * (.45f + moss * .55f));
                            weightsC[index] = new Color(0, Mathf.Lerp(.78f, 1, coarse), Mathf.Max(wet, mud * .6f) * .5f, 0);
                            leaves[index] = new Color(moss, 0, 0, 1);
                        }
                    }
                    else weightsA[index] = new Color(rawRoad, city ? 0 : .5f + mark * .5f,
                        city ? .5f + mark * .5f : 0, IsPaletteV5 ? terrainRoles.x : 0);
                    if (lanes)
                        weightsA[index].g = road > .65f ? (byte)(255 * LanePaint(map, surfaceRoad, x, z, city)) : (byte)0;
                }
            });

            var look = new Material(ground) { name = palette == null ? "Converted " + map.planet + " ground" : map.planet + " palette V3" };
            generated.Add(look);
            look.SetTexture("_BaseMap", NewTexture(w, h, paint, false, "Converted ground albedo"));
            if (jungle)
            {
                look.SetTexture("_SplatA", NewTexture(w, h, weightsA, true, "Jungle grass and banks"));
                look.SetTexture("_SplatB", NewTexture(w, h, weightsB, true, "Jungle road and swamp"));
                look.SetTexture("_SplatC", NewTexture(w, h, weightsC, true, "Jungle shading and wetness"));
                var studs = NewTexture(map.width, map.height, roadEdges, true, "Jungle road studs");
                studs.filterMode = FilterMode.Point;
                look.SetTexture("_RoadStuds", studs);
                look.SetVector("_GroundRect", new Vector4(0, -map.height * 2, .5f / map.width, .5f / map.height));
                look.SetVector("_MapTiles", new Vector4(map.width, map.height));
                look.SetVector("_FarPx", new Vector4(.16f, .34f));
                look.SetVector("_StudRule", new Vector4(.22f, .37f, 1.333f, .85f));
                look.SetFloat("_RimCutOn", 0);
                look.SetTexture("_LeafyMask", leaves == null ? Texture2D.blackTexture
                    : NewTexture(w, h, leaves, true, "Jungle moss and foliage cover"));
                look.SetVector("_CrackRule", Vector4.zero);
            }
            else
            {
                look.SetTexture("_GroundSdf", NewTexture(w, h, weightsA, true, "Converted road field"));
                look.SetVector("_GroundSize", new Vector4(map.width * 2, map.height * 2));
                if (plates)
                {
                    // Mode 2 resolves the road and plate bevels. The blue channel
                    // already carries coverage rather than a second distance.
                    look.SetFloat("_SdfMode",2);
                    return look;
                }
                look.SetVector("_DetailStr", city ? new Vector4(.76f, .60f, .4f, .42f) : new Vector4(.7f, .62f, .56f, .34f));
                if (palette != null)
                {
                    look.SetVector("_DetailStr", city ? new Vector4(.93f, .69f, .4f, .53f) : new Vector4(.88f, .7f, .74f, .4f));
                    look.SetFloat("_DetailNormalStr", city ? 1.05f : 1.22f);
                    if (!city) look.SetFloat("_Grade", .32f);
                }
            }
            return look;
        }

        // Both transitions are centred on the same native road boundary.
        static float RoadBlend(float sample, bool useV4, float start, float width)
        {
            float inset = useV4 ? .1f : 0;
            return Mathf.SmoothStep(0, 1, (sample - start - inset) / (width - 2 * inset));
        }

        static float GridDistance(float value, float period) =>
            Mathf.Abs(Mathf.Repeat(value + period * .5f, period) - period * .5f);

        static Color32[] RoadEdges(ZMapData map, TileRole road)
        {
            var edge = new Color32[map.width * map.height];
            bool At(int x, int y) => x >= 0 && x < map.width && y >= 0 && y < map.height && road(map, y * map.width + x);
            for (int y = 0; y < map.height; y++)
            for (int x = 0; x < map.width; x++)
            {
                if (!At(x, y)) continue;
                edge[(map.height - y - 1) * map.width + x] =
                    new Color(At(x, y - 1) ? 0 : 1, At(x, y + 1) ? 0 : 1,
                        At(x - 1, y) ? 0 : 1, At(x + 1, y) ? 0 : 1);
            }
            return edge;
        }

        // Measure the entire cross section, including even-width roads. Leave junctions clear.
        // A single ground sample surrounded by asphalt must not draw a little
        // traffic island. This is a material mask only. Leave map.classes intact.
        static TileRole CityRoadSurface(ZMapData map, TileRole road)
        {
            int w = map.width, h = map.height;
            var paved = new bool[w * h];
            for (int i = 0; i < paved.Length; i++)
                paved[i] = road(map, i) || (map.classes[i] == (int)ZClass.Ground &&
                    i % w > 0 && i % w < w - 1 && i >= w && i < w * (h - 1) &&
                    road(map, i - 1) && road(map, i + 1) && road(map, i - w) && road(map, i + w));
            foreach (var span in OzAiTerrainV5.FixedCrossings(map))
            {
                int step = span.vertical ? w : 1;
                int origin = span.y*w+span.x;
                if (span.vertical ? span.y<2 || span.y+span.tiles+1>=h : span.x<2 || span.x+span.tiles+1>=w) continue;
                for (int lane = 1; lane <= 2; lane++)
                {
                    int first = origin + lane*(span.vertical ? 1 : w);
                    int last = first + (span.tiles-1)*step;
                    if (map.classes[first-step] == (int)ZClass.Ground && paved[first-2*step]) paved[first-step] = true;
                    if (map.classes[last+step] == (int)ZClass.Ground && paved[last+2*step]) paved[last+step] = true;
                }
            }
            return (_, index) => paved[index];
        }

        // Distance to the nearest exposed segment within one metre. Bilinear
        // interpolation of occupancy would scallop each step at a junction.
        static float CityRoadField(ZMapData map, TileRole road, float x, float z)
        {
            int col = (int)(x * .5f), row = (int)(z * .5f);
            float a = x - (2 * col + 1), b = z - (2 * row + 1);
            int i = col + (a < 0 ? -1 : 1), j = row + (b < 0 ? -1 : 1);
            bool At(int u, int v) => u >= 0 && v >= 0 && u < map.width && v < map.height &&
                road(map, v * map.width + u);
            bool inside = At(col, row);
            float dx = 1 - Mathf.Abs(a), dz = 1 - Mathf.Abs(b);
            float dist = Mathf.Min(At(i, row) == inside ? 1 : dx, At(col, j) == inside ? 1 : dz);
            if (dist == 1 && At(i, j) != inside) dist = Mathf.Min(1, Mathf.Sqrt(dx * dx + dz * dz));
            return .5f + (inside ? .5f : -.5f) * dist;
        }

        static float LanePaint(ZMapData map, TileRole road, float x, float z, bool city)
        {
            int col=(int)(x*.5f), row=(int)(z*.5f);
            int Count(int dx, int dy)
            {
                for (int n=1;n<=4;n++)
                {
                    int i=col+n*dx, j=row+n*dy;
                    if (i<0 || j<0 || i>=map.width || j>=map.height || !road(map,j*map.width+i)) return n-1;
                }
                return 4;
            }
            int l=Count(-1,0), r=Count(1,0), u=Count(0,-1), d=Count(0,1);
            bool vertical=l+r<u+d;
            int half=1+Mathf.Min(l+r,u+d);
            if (half>4 || l+r==u+d) return 0;
            int low=vertical ? col-l : row-u, high=vertical ? col+r : row+d;
            int axis=vertical ? row : col;
            bool At(int a,int b)
            {
                int i=vertical ? a : b, j=vertical ? b : a;
                return i>=0 && j>=0 && i<map.width && j<map.height && road(map,j*map.width+i);
            }
            // Keep the center line aligned through a shallow parking bay.
            if (city && half == 3)
            {
                bool Shoulder(int side) => !At(side, axis - 4) && !At(side, axis + 4)
                    && At(low + 1, axis - 4) && At(low + 1, axis + 4);
                if (Shoulder(low) && !Shoulder(high)) { low++; half--; }
                else if (Shoulder(high) && !Shoulder(low)) { high--; half--; }
            }
            bool SameSpan(int b) => At(low,b) && At(high,b) && !At(low-1,b) && !At(high+1,b);
            bool prev=SameSpan(axis-1), next=SameSpan(axis+1);
            if (!prev && !next) return 0;
            float across=Mathf.Abs((vertical ? x : z) - (low+high+1));
            float along=vertical ? z : x;
            if (!prev || !next)
            {
                int junction=axis+(prev ? 1 : -1);
                if (!city || half<2 || !At(low,junction) || !At(high,junction)) return 0;
                // A kerb extension or a one-tile parking bay is not a side road.
                bool Arm(int end,int sign) => At(end+sign,junction) &&
                    At(end+2*sign,junction) && At(end+3*sign,junction);
                if (Arm(low,-1) || Arm(high,1))
                {
                    float stop=Mathf.Min(.56f-Mathf.Abs(along-2*axis-1),.16f-GridDistance(across,.72f));
                    return Mathf.Clamp01(.5f+Mathf.Min(stop,half-.39f-across)*5);
                }
            }
            float stripe=Mathf.Min((city?.10f:.155f)-across,(city?.75f:.71f)-GridDistance(along,city?3f:3.2f));
            return Mathf.Clamp01(.5f+stripe*5);
        }

        static float RoadMark(ZMapData map, Color32[] edges, float x, float z, bool city)
        {
            int col = (int)(x * .5f), row = (int)(z * .5f);
            var side = edges[(map.height - row - 1) * map.width + col];
            float atX = Mathf.Repeat(x, 2), atZ = Mathf.Repeat(z, 2);
            float dx = Mathf.Min(side.b > 0 ? Mathf.Abs(atX - .43f) : 3, side.a > 0 ? Mathf.Abs(atX - 1.57f) : 3);
            float dz = Mathf.Min(side.r > 0 ? Mathf.Abs(atZ - .43f) : 3, side.g > 0 ? Mathf.Abs(atZ - 1.57f) : 3);
            float dashes = dx < dz ? GridDistance(z + .3f, city ? 3.6f : 2.6f) : GridDistance(x + .3f, city ? 3.6f : 2.6f);
            return Mathf.Min((city ? .13f : .08f) - Mathf.Min(dx, dz), (city ? .91f : .32f) - dashes);
        }
    }
}

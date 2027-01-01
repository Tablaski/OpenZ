// OpenZ-VK (GPL-3.0).
using UnityEngine;

namespace OpenZ.Experimental
{
    public sealed class OzTerrainV8 : ScriptableObject
    {
        public Texture2D grain;
        public Profile[] profiles;
        static OzTerrainV8 library;

        internal static string BattleBiome(Component owner)
        {
            var game = ZGame.I;
            if (!game || game.gameObject.scene != owner.gameObject.scene) return null;
            var biome = game.ConvertedV5Biome;
            return biome != null && OzAiTerrainV5.ForV8(biome) ? biome : null;
        }

        internal static Profile For(string planet)
        {
            if (!OzAiTerrainV5.ForV8(planet)) return null;
            if (!library) library = Resources.Load<OzTerrainV8>("OpenZ/AiMaps/TerrainV8");
            if (library)
                foreach (var profile in library.profiles)
                    if (profile.planet == planet) return profile;
            return null;
        }

        internal static OzFrontier.Prop Brush(int plant,string model = null)
        {
            string key = plant switch
            {
                2 => "rush", 3 => "fern", 4 => "fan", 7 => "bush", 9 => "banyan", 10 => "kapok",
                _ => model switch { "pine" => "pineA", "small" => "small", "boulder" => "boulders", _ => null }
            };
            if (key == null) return null;
            var profile = For(plant >= 0 ? "jungle" : "arctic");
            if (profile == null) return null;
            foreach (var prop in profile.models)
                if (prop.name == key && prop.mesh && prop.materials.Length == 1 && prop.materials[0]) return prop;
            return null;
        }

        [System.Serializable]
        public sealed class Profile
        {
            public string planet;
            public Texture2D surface, strata, page, shoulder, overgrowth, noise, breeze;
            public OzFrontier.Prop[] models;
            [System.NonSerialized] Texture2D scoria, clinker;
            const int Edge = 64;
            [System.NonSerialized] sbyte[] relief;
            internal Texture2D ReliefSource => planet is "volcanic" or "desert" ? strata : surface;

            internal Material CreateSky()
            {
                var sky = new Material(Shader.Find(planet == "volcanic" ? "OpenZ/CalderaSky" : "OpenZ/FrontierSky"));
                sky.SetTexture("_Cloud",noise);
                sky.SetFloat("_Scene",planet switch { "arctic" => 10, "jungle" => 13, "city" => 19, _ => 0 });
                return sky;
            }

            internal void Bind(Material ground)
            {
                if (planet == "volcanic")
                {
                    if (!scoria) scoria = OzCaldera.ReadProfile("Scoria",768,768,TextureWrapMode.Repeat,out _);
                    if (!clinker) clinker = OzCaldera.ReadProfile("Clinker",768,768,TextureWrapMode.Repeat,out _);
                }
                ground.SetFloat("_OzTerrainV8",1);
                ground.SetTexture("_V8Grain",library.grain);
                ground.SetTexture("_V8Surface",surface);
                ground.SetTexture("_V8Rock",strata);
                ground.SetTexture("_V8Soil",scoria ? scoria : page);
                ground.SetTexture("_V8Dust",shoulder);
                ground.SetTexture("_V8Grass",clinker ? clinker : overgrowth);
                ground.SetTexture("_V8Noise",noise);
                ground.SetTexture("_V8Wind",breeze);
            }

            internal OzFrontier.Prop Variant(int cell, int start, int count)
            {
                // Preserve the placement stream and keep the original as one of the alternatives.
                int choice = (int)(((uint)cell * 2654435761u) % (count + 1));
                if (choice == count) return null;
                var prop = models[start + choice];
                return prop.mesh && prop.materials.Length == 1 && prop.materials[0] ? prop : null;
            }

            internal static float Fit(OzFrontier.Prop prop,Vector3 size)
            {
                var bounds = prop.bounds.size;
                return Mathf.Min(Mathf.Max(size.x,size.z) / Mathf.Max(bounds.x,bounds.z),size.y / bounds.y);
            }

            internal sbyte[] Relief()
            {
                if (relief != null) return relief;
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
                var previous = RenderTexture.active;
                var target = RenderTexture.GetTemporary(Edge,Edge,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                var image = new Texture2D(Edge,Edge,TextureFormat.RGBA32,false,true);
                try
                {
                    Graphics.Blit(ReliefSource,target);
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0,0,Edge,Edge),0,0,false);
                    var colors = image.GetPixels32();
                    int total = 0;
                    foreach (var color in colors) total += color.g;
                    int mean = total / colors.Length;
                    relief = new sbyte[colors.Length];
                    for (int i=0;i<colors.Length;i++)
                        relief[i] = (sbyte)Mathf.Clamp(colors[i].g - mean,-8,8);
                    return relief;
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(target);
                    if (Application.isPlaying) Destroy(image);
                    else DestroyImmediate(image);
                }
            }

            internal static int Shade(sbyte[] values,int x,int y,int scale)
            {
                if (values == null) return 0;
                int u = x * Edge / (scale * 8);
                int v = y * Edge / (scale * 8);
                return values[(v % Edge)*Edge + u % Edge];
            }
        }
    }
}

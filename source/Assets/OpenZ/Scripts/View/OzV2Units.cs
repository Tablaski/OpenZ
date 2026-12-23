using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                           
                                                                                                                                            
                                                     
                                                                                                
                                                                                                                                  
                                                                                                                                                                 
                                                                                                                                        
                                                                                                                                          
                                                                                               
                  
    public sealed class OzUnitModels
    {
        public readonly string Type, V1Key, V2Key, Dir, FrameNode, HatchPrefix, ArtName, FaceName, Label, MatPrefix, PanelKey;
        readonly System.Func<int> version;

                                                                                                                              
                                                                                                                                                
                                                                                                                                              
                                                                                                          
        public OzUnitModels(string type, string v1Key, string v2Key, string dir, string frameNode, string hatchPrefix, string artName, string faceName,
                            string label, string matPrefix, string panelKey, System.Func<int> version)
        {
            Type = type; V1Key = v1Key; V2Key = v2Key; Dir = dir; FrameNode = frameNode; HatchPrefix = hatchPrefix; ArtName = artName; FaceName = faceName; Label = label;
            MatPrefix = matPrefix; PanelKey = panelKey; this.version = version;
        }

        /// <summary>The unit's switch: 2 = v2, 1 = v1.</summary>
        public int Version => version != null ? version() : 1;
        /// <summary>The testing overlay's two tiles of this unit (their drop spawns the sim type drawn as that model).</summary>
        public string TileV1 => Type + "@v1";
        public string TileV2 => Type + "@v2";
                                                                                                                                         
        public string LightsKey => Type + "@v2";

        GameObject prefabV2; bool looked;
        /// <summary>The v2 view prefab, or null while it is not built.</summary>
        public GameObject PrefabV2
        {
            get
            {
                if (!prefabV2 && !looked) { looked = true; prefabV2 = Resources.Load<GameObject>(Dir + V2Key); }
                return prefabV2;
            }
        }
                                                                                                                    
        public void Forget() { prefabV2 = null; looked = false; art.Clear(); }

                                                                                                                          
        bool HasV3 => Type == OzLightTank.Type && OzLightTank.Preview;
        public int Drawn => Version == 3 && HasV3 ? 3 : Version >= 2 && PrefabV2 ? 2 : 1;

        // ---------------------------------------------------------------- per unit (the testing overlay)
        // Scene IDs restart at one. Binding the next scene can run before sceneLoaded
        // clears the editor pins, so the object itself owns the override.
        readonly Dictionary<ZObject, int> pinned = new Dictionary<ZObject, int>();
        internal void ClearPins() => pinned.Clear();
                                                                                                                              
        public void Pin(ZObject o, int v) { if (o != null && o.Type == Type && (v == 1 || v == 2 || (v == 3 && Type == OzLightTank.Type))) pinned[o] = v; }
        /// <summary>The model this unit is drawn as: its pin, else the switch.</summary>
        public int VersionOf(ZObject o) => o == null ? 0 : pinned.TryGetValue(o, out var v) ? v : Version;

        /// <summary>ZGame.SpawnUnitView: the view prefab of this unit (v2 when it is drawn as v2 and the v2 prefab exists; else the level's own).</summary>
        public GameObject ForUnit(ZObject o, GameObject found)
        {
            if (o == null || o.Type != Type) return found;
            int v = VersionOf(o);
            if (v == 3 && Type == OzLightTank.Type && OzLightTank.Preview) return OzLightTank.Preview;
            return v >= 2 && PrefabV2 ? PrefabV2 : found;
        }

                                                                                                                               
        public GameObject PrefabFor(string key, GameObject found)
        {
            if (key == V2Key) return PrefabV2 ? PrefabV2 : found;
            if (key == OzLightTank.V3Key && HasV3) return OzLightTank.Preview;
            if (key == V1Key)
            {
                if (Version == 3 && HasV3) return OzLightTank.Preview;
                if (Version >= 2 && PrefabV2) return PrefabV2;
            }
            return found;
        }

                                                                                                                                                    
        public int SceneSwaps;

        /// <summary>ZGame.BindViews: a unit placed in the level scene is an instance of v1's prefab, bound as it is (it never passes
        /// SpawnUnitView). While this unit is drawn as v2, a v2 view takes its place: the same parent, sibling place, name, position, turn,
        /// scale and team as the scene's one, which is hidden and removed. Version = 1: the scene's own view, as before.</summary>
        public Transform SceneView(Transform t, ZObject o)
        {
            if (!t || o == null || o.Type != Type || VersionOf(o) < 2) return t;
            var prefab = ForUnit(o, null);
            if (!prefab) return t;
            // Both recent Light rigs have the V2 hatch node. A scene may still contain V2.
            if (IsV2(t))
            {
                if (Type != OzLightTank.Type) return t;
                bool v3 = false;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial && r.sharedMaterial.name.StartsWith("light_tank_v3_", System.StringComparison.Ordinal))
                    { v3 = true; break; }
                if (v3 == (prefab == OzLightTank.Preview)) return t;
            }
            var go = UnityEngine.Object.Instantiate(prefab, t.parent);
            var n = go.transform;
            n.SetSiblingIndex(t.GetSiblingIndex());
            n.localPosition = t.localPosition; n.localRotation = t.localRotation; n.localScale = t.localScale;
            go.name = t.name; go.layer = t.gameObject.layer;
            var tp = go.GetComponent<TeamPaint>(); var tp0 = t.GetComponent<TeamPaint>(); if (tp) tp.Team = tp0 ? tp0.Team : o.Owner;
            t.name += "_v1"; t.gameObject.SetActive(false); UnityEngine.Object.Destroy(t.gameObject);
            SceneSwaps++;
            return n;
        }

        /// <summary>A view made from the v2 model (it has the v2 hatch frame node).</summary>
        public bool IsV2(Transform root)
        {
            if (!root) return false;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == FrameNode) return true;
            return false;
        }

        /// <summary>TeamPaint.PanelFor: v1's turret roof gets a team panel; v2 takes the team colour only in its paint mask (the red block), so
        /// its renderers with the v2 materials get none.</summary>
        public bool NoRoofPanel(string key, Material m) => key == PanelKey && m && (m.name.StartsWith(MatPrefix, System.StringComparison.Ordinal)
            || (Type == OzLightTank.Type && m.name.StartsWith("light_tank_v3_", System.StringComparison.Ordinal)));

        // ---------------------------------------------------------------- pictures (UnitArt, OzBadgeArt, the testing overlay)
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        int artAsk;                                                                                      // a testing overlay tile asks for one model's picture (0 = the switch)
        Texture2D Load(string name)
        {
            if (art.TryGetValue(name, out var t)) return t;                                             // a missing picture is looked up once too
            t = Resources.Load<Texture2D>(Dir + name); art[name] = t;
            return t;
        }
        static string Paint(Team team) { var k = TeamColors.Key(team); return k == "red" || k == "blue" ? k : UnitArt.HumanDrawnBlue ? "blue" : "red"; }

                                                                                                                                           
                                                                                                
        public Texture2D Art(string kind, string type, Team team)
        {
            if (type != Type) return null;
            int v = artAsk != 0 ? artAsk : Drawn;
            if (v == 3 && Type == OzLightTank.Type)
            {
                var art3 = OzLightTank.PreviewArt(team);
                if (art3) return art3;
                v = 2;
            }
            return v == 2 ? Load(kind + "_" + ArtName + "_v2_" + Paint(team)) : null;
        }

                                                                                                                                          
        public string FaceUnit(string unit)
        {
            if (unit != Type || Drawn < 2) return unit;
            if (Drawn == 3 && OzBadgeArt.Get(1, "face_" + FaceName + "_v3_red") != null) return FaceName + "_v3";
            string k = "face_" + FaceName + "_v2_red";
            return OzBadgeArt.Get(1, k) != null || OzBadgeArt.Get(2, k) != null ? FaceName + "_v2" : unit;
        }

        /// <summary>The testing overlay: 1 / 2 for this unit's two tiles, 0 for every other tile.</summary>
        public int TileVersion(string tile) => tile == TileV1 ? 1 : tile == TileV2 ? 2 : Type == OzLightTank.Type && tile == OzLightTank.TileV3 ? 3 : 0;
        /// <summary>The tile's picture: that model's own art (the crewed portrait for a team, the icon for an empty one); null for other tiles.</summary>
        public Texture TileArt(string tile, Team team)
        {
            int v = TileVersion(tile); if (v == 0) return null;
            if (v == 3) return OzLightTank.PreviewArt(team);
            artAsk = v;
            try { return team == Team.Neutral ? (Texture)UnitArt.Icon(Type, Team.Red) : ((Texture)UnitArt.VehiclePortrait(Type, team) ?? UnitArt.Icon(Type, team)); }
            finally { artAsk = 0; }
        }
    }

                 
                                                                                                                                      
                                                                                                                                         
                  
    public static class OzV2Units
    {
        static OzUnitModels[] all;
        /// <summary>Every two-model unit (the heavy tank keeps View/OzHeavyTank.cs).</summary>
        public static OzUnitModels[] All => all ??= new[] { OzLightTank.Models, OzMediumTank.Models, OzMlrs.Models, OzMech.Models, OzGun.Models, OzBigTanks.MammothModels, OzBigTanks.BizonModels };   /* 1.5 DV180 / DV181: the Mammoth and the Bizon (one model each: View/OzBigTanks.cs) */   // DV145: + the medium tank (one model: View/OzMediumTank.cs); 1.2 v2 units: + the MLRS v1 / v2 (View/OzMlrs.cs); + the mech v1 / v2 (View/OzMech.cs); + the gun v1 / v2 (View/OzGun.cs)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            foreach (var u in All) { u.ClearPins(); u.SceneSwaps = 0; }
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
        }
        static void Loaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) foreach (var u in All) u.ClearPins(); }

        /// <summary>The two-model unit of this sim type, or null.</summary>
        public static OzUnitModels Of(string type)
        {
            if (type == null) return null;
            foreach (var u in All) if (u.Type == type) return u;
            return null;
        }

        /// <summary>ZGame.SpawnUnitView.</summary>
        public static GameObject ForUnit(ZObject o, GameObject found) { var u = o != null ? Of(o.Type) : null; return u != null ? u.ForUnit(o, found) : found; }
        /// <summary>ZGame.Prefab.</summary>
        public static GameObject PrefabFor(string key, GameObject found) { foreach (var u in All) found = u.PrefabFor(key, found); return found; }
        /// <summary>ZGame.BindViews.</summary>
        public static Transform SceneView(Transform t, ZObject o) { var u = o != null ? Of(o.Type) : null; return u != null ? u.SceneView(t, o) : t; }
        /// <summary>UnitArt.Icon / UnitArt.VehiclePortrait.</summary>
        public static Texture2D Art(string kind, string type, Team team) { var u = Of(type); return u != null ? u.Art(kind, type, team) : null; }
        /// <summary>OzBadgeArt.FaceFor.</summary>
        public static string FaceUnit(string unit) { var u = Of(unit); return u != null ? u.FaceUnit(unit) : unit; }
        /// <summary>TeamPaint.PanelFor.</summary>
        public static bool NoRoofPanel(string key, Material m) { foreach (var u in All) if (u.NoRoofPanel(key, m)) return true; return false; }
        /// <summary>A view drawn as a v2 model (any two-model unit).</summary>
        public static bool IsV2(UnitView v) { var u = v && v.Obj != null ? Of(v.Obj.Type) : null; return u != null && u.IsV2(v.transform); }
                                                                                                                                                  
        public static string FrameNodeFor(string prefix)
        {
            if (prefix == null) return null;
            foreach (var u in All) if (u.HatchPrefix == prefix) return u.FrameNode;
            return null;
        }
                                                                                                                                                               
        public static string LightsKey(UnitView v, System.Func<string, bool> has)
        {
            if (!v || v.Obj == null) return null;
            var u = Of(v.Obj.Type);
            if (u != null && has != null && has(u.LightsKey) && u.IsV2(v.transform)) return u.LightsKey;
            return v.Obj.Type;
        }

                                                                                                   
                                                                                               
        public static string TileLabel(string tile)
        {
            foreach (var u in All) { int v = u.TileVersion(tile); if (v != 0) return u.Label + " v" + v; }
            return null;
        }
        /// <summary>The tile's picture, null for other tiles.</summary>
        public static Texture TileArt(string tile, Team team)
        {
            foreach (var u in All) if (u.TileVersion(tile) != 0) return u.TileArt(tile, team);
            return null;
        }
        /// <summary>The drop: a two-model tile becomes its sim type.</summary>
        public static void FromTile(ref string type)
        {
            foreach (var u in All) if (u.TileVersion(type) != 0) { type = u.Type; return; }
        }
                                                                                                                                   
        public static void PinTile(ZObject o, string tile)
        {
            foreach (var u in All) { int v = u.TileVersion(tile); if (v != 0) { u.Pin(o, v); return; } }
        }
    }
}

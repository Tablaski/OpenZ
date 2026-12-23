// OpenZ (GPL-3.0). Each desert scene owns its V2 resources. V1 renderers, meshes,
// material slots and waterfall transforms stay available during play.
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OpenZ
{
    [DefaultExecutionOrder(390)]
    internal sealed class OzDesertStyle : MonoBehaviour
    {
        public const string Label = "DESERT STYLE";
        public const string Tip = "V2 adds layered sand, weathered bridges, moving brush and new water and light. Choose V1 to see the original desert. Switch during a match to compare.";
        const string Pref = "oz_desert_style";
        static OzDesertStyle live;
        ZGame game;
        bool built, failed, showing;
        readonly List<Object> owned = new List<Object>();
        readonly List<GameObject> additions = new List<GameObject>();
        readonly List<Action<bool>> swaps = new List<Action<bool>>();
        readonly Dictionary<Renderer,SlotSet> materials = new Dictionary<Renderer,SlotSet>();
        internal static bool Visible => live && live.showing;
        internal static bool Enabled => PlayerPrefs.GetInt(Pref,2) != 1;
        public static string Name => Enabled ? "V2" : "V1";
        public static void Step(int direction)
        {
            bool next = !Enabled;
            if (live && !live.Show(next)) return;
            PlayerPrefs.SetInt(Pref, next ? 2 : 1);
            PlayerPrefs.Save();
        }

        // Do not touch the sandbox, the menu backdrop, or any of the other biomes.
        internal static void Attach(ZGame owner)
        {
            var scene = owner.gameObject.scene;
            if (!Application.isPlaying || !OzDesert.Is(owner.level) ||
                !(scene.name=="L01_VirginSoldiers" || scene.name=="L02_Desert" || OzDesert.IsNewScene(scene.name))) return;
            owner.gameObject.AddComponent<OzDesertStyle>().game = owner;
        }

        void Start()
        {
            live = this;
            if (Enabled && !Show(true)) Debug.LogWarning("[OpenZ] The original desert remains active.");
        }

        internal static bool InScene(Component c) => live && c && c.gameObject.scene == live.gameObject.scene;

        internal static T Own<T>(T obj) where T:Object
        {
            if (obj) live.owned.Add(obj);
            return obj;
        }
        internal static GameObject Add(GameObject go) { live.additions.Add(go); return go; }
        sealed class SlotSet
        {
            internal Material[] v1,v2;
            internal SlotSet(Renderer r) { v1=r.sharedMaterials; }
        }
        internal static void Slots(Renderer r, Material[] next)
        {
            if(!live.materials.TryGetValue(r,out var s)) live.materials.Add(r,s=new SlotSet(r));
            s.v2=next;
            r.sharedMaterials=next;
        }
        internal static void MeshSwap(MeshFilter f,Mesh mesh)
        {
            Mesh prior=f.sharedMesh;
            Own(mesh);
            live.swaps.Add(on=>{ if(f && (f.sharedMesh==mesh || f.sharedMesh==prior)) f.sharedMesh=on?mesh:prior; });
            f.sharedMesh=mesh;
        }
        internal static void Move(Transform t, Vector3 shift,float scale=1f)
        {
            Vector3 p=t.localPosition, s=t.localScale;
            t.position+=shift;
            Vector3 q=t.localPosition;
            t.localScale=scale*s;
            live.swaps.Add(on=>{if(t){t.localPosition=on?q:p; if(scale!=1f)t.localScale=on?s*scale:s;}});
        }
        internal static void BoundsSwap(Renderer r,Bounds after)
        {
            var before=r.localBounds;
            r.localBounds=after;
            live.swaps.Add(on=>{if(r)r.localBounds=on?after:before;});
        }

        void Switch(bool on)
        {
            showing=on;
            // Keep unrelated replacements, e.g. a bridge destroyed since creation.
            foreach (var kv in materials)
            {
                if(!kv.Key)continue;
                var now=kv.Key.sharedMaterials;
                var pair=kv.Value;
                var from=on?pair.v1:pair.v2;
                var to=on?pair.v2:pair.v1;
                if(now.Length!=to.Length || now.Length!=from.Length)continue;
                for(int i=0;i<now.Length;++i)
                    if(now[i]==from[i])now[i]=to[i];
                kv.Key.sharedMaterials=now;
            }
            foreach (var a in swaps) a(on);
            foreach (var go in additions) if(go)go.SetActive(on);
            DesertLightingV2.Refresh();
        }
        bool Show(bool on)
        {
            if(showing==on)return true;
            if(failed)return false;
            if(built)Switch(on);
            else
            {
                var state=UnityEngine.Random.state;
                try
                {
                    showing=true;
                    DesertSandV2.Apply();
                    DesertRockV2.Apply();
                    DesertWaterV2.Apply();
                    DesertLightingV2.Apply();
                    built=true;
                }
                catch(Exception e)
                {
                    failed=true;
                    Switch(false);
                    Debug.LogError("[OpenZ] Desert V2 initialization: "+e);
                    return false;
                }
                finally{UnityEngine.Random.state=state;}
            }
            Debug.Log($"[OpenZ] {game.level} desert style V{(on?2:1)}, {materials.Count} surfaces, {swaps.Count} visual overrides");
            return true;
        }

        void OnDestroy()
        {
            if(live==this){live=null;DesertLightingV2.Release();}
            foreach(var obj in owned) if(obj) Destroy(obj);
            materials.Clear(); swaps.Clear(); additions.Clear(); owned.Clear();
        }
    }
}

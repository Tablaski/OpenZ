using System.Collections.Generic;
using UnityEngine;

namespace OpenZ
{
    // Paint the actual parts and their cut rail
    // sections so fracture, sag and repair always take the detail with them.
    [DefaultExecutionOrder(284)]
    public sealed class DesertBridgeV2 : MonoBehaviour
    {
        readonly Dictionary<(Material,int),Material> variants = new Dictionary<(Material,int),Material>();
        readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        readonly List<Material> slots = new List<Material>();
        Shader finish;
        Texture2D grain;
        Transform parent;
        int previous = -1;

        internal void Install(Texture2D tex)
        {
            finish=Resources.Load<Shader>("DesertSpanV2");
            if(!finish || !finish.isSupported)
                throw new System.InvalidOperationException("Missing V2 deck shader");
            grain=tex;
            var root=OzViewScans.ZodRoot();
            if(!root) return;
            parent=root.transform;
            Refresh();
        }

        void OnEnable() { if(parent) Refresh(); }

        void LateUpdate()
        {
            // RulesView lazily instantiates the damaged and replacement decks
            // under the same holder. No hierarchy search during steady play.
            if(parent && parent.childCount!=previous) Refresh();
        }

        void Refresh()
        {
            previous=parent.childCount;
            int touched=0;
            for(int i=0;i<previous;i++)
            {
                Transform holder=parent.GetChild(i);
                string key=holder.name;
                bool vertical=key.StartsWith("bridge_vert_",System.StringComparison.Ordinal);
                if(!vertical && !key.StartsWith("bridge_horz_",System.StringComparison.Ordinal)) continue;
                holder.GetComponentsInChildren<MeshRenderer>(true,renderers);
                foreach(var r in renderers)
                {
                    bool whole=r.name.Contains("desert_intact_");
                    if(!whole && !r.name.Contains("desert_damaged_")) continue;
                    r.GetSharedMaterials(slots);
                    bool changed=false;
                    for(int j=0;j<slots.Count;j++)
                    {
                        var src=slots[j];
                        if(!src || src.shader==finish) continue;
                        string m=src.name;
                        int k=m.StartsWith("M_BRGZ_Desert_Plate_VC")?1
                            :m.StartsWith("M_BRGZ_Desert_Steel_VC")?2
                            :m.StartsWith("M_BRGZ_Desert_Stone_VC")?3:0;
                        if(k==0) continue;
                        int id=k+(whole?0:4)+(vertical?8:0);
                        if(!variants.TryGetValue((src,id),out var copy))
                        {
                            copy=new Material(finish) { name=m+" [Span V2]", hideFlags=HideFlags.DontSave };
                            copy.SetTexture("_StoneGrain",grain);
                            copy.SetVector("_SpanV2",new Vector4(k,vertical?1f:0f,whole?1f:0f,0f));
                            variants.Add((src,id),copy);
                        }
                        slots[j]=copy;
                        changed=true;
                        touched++;
                    }
                    if(changed) OzDesertStyle.Slots(r,slots.ToArray());
                }
            }
            if(touched>0 || variants.Count==0)
                Debug.Log($"[DesertBridgeV2] updated {touched} surface slots, shared finishes {variants.Count}");
        }

        void OnDestroy()
        {
            foreach(var m in variants.Values) if(m) Destroy(m);
        }
    }
}

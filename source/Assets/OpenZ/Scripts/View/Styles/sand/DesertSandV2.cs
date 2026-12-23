using UnityEngine;
using System.Collections.Generic;
namespace OpenZ
{
    internal static class DesertSandV2
    {
        static Texture2D Load(string id,int width,int height,bool repeat)
        {
            var data=Resources.Load<TextAsset>(id);
            if(!data)throw new System.InvalidOperationException("Missing desert field "+id);
            try
            {
                var bytes=data.GetData<byte>();
                if(bytes.Length!=width*height*(repeat ? 4 : 2))
                    throw new System.InvalidOperationException("Unexpected desert field size "+id);
                var tex=OzDesertStyle.Own(new Texture2D(width,height,repeat?TextureFormat.RGBA32:TextureFormat.RG16,true,true));
                tex.name=id;
                tex.wrapMode=repeat?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
                tex.filterMode=FilterMode.Trilinear;
                tex.anisoLevel=4;
                tex.SetPixelData(bytes,0);
                tex.Apply(true,true);
                return tex;
            }
            finally{ Resources.UnloadAsset(data); }
        }
        internal static void Apply()
        {
            var shader=Resources.Load<Shader>("DesertSandV2");
            if(!shader||!shader.isSupported)throw new System.InvalidOperationException("Missing desert ground shader");
            string id=ZGame.I.level;
            int w=id=="L03"?2000:id=="L04"?2200:2048;
            int h=id=="L01"?2560:id=="L02"?2432:id=="L03"?2440:2680;
            var gravel=Load("OzGravelV2",2048,2048,true);
            var strata=Load("OzStrataV2"+id,w,h,false);
            var clones=new Dictionary<Material, Material>();
            string prefix="M_"+id+"_Ground";
            foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(!OzDesertStyle.InScene(r)) continue;
                var slots=r.sharedMaterials;
                bool changed=false;
                for(int i=0;i<slots.Length;i++)
                {
                    var src=slots[i];
                    if(!src||!src.shader||src.shader.name!="OpenZ/Sand"||!src.name.StartsWith(prefix))continue;
                    if(!clones.TryGetValue(src,out var clone))
                    {
                        clone=OzDesertStyle.Own(new Material(src){shader=shader,name=src.name+" Desert V2",hideFlags=HideFlags.DontSave});
                        clone.SetTexture("_GravelV2",gravel);
                        clone.SetTexture("_StrataV2",strata);
                        clone.SetFloat("_ShadowLift",.095f);
                        clone.SetFloat("_DetailNormalStr",.84f);
                        clone.SetVector("_DetailStr",new Vector4(.73f,.61f,.41f,.59f));
                        clone.SetVector("_DetailTiles",new Vector4(5.71f,13.42f,0,0));
                        clones.Add(src,clone);
                    }
                    slots[i]=clone;
                    changed=true;
                }
                if(changed)OzDesertStyle.Slots(r,slots);
            }
            if(clones.Count==0) throw new System.InvalidOperationException("Missing desert ground material "+prefix);
        }
    }
}

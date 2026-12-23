#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;

namespace OpenZ
{
    // Perimeter backdrops from the original scenes use joined, metre-space
    // shelves. Seat the external set dressing on those same shelves before
    // Unity statically batches it. Never touch gameplay geometry.
    public static class OzLegacyRelief
    {
        // Keep the head of each spring on its own terrace as it drops.
        // Adjust the sheet and its top spray only. The pool, foam, sound
        // and the ring at the water's surface retain their original height.
        static void SettleSpring(WaterfallFx source,float k)
        {
            // WaterfallFx may still be disabled during ZGame.Awake or build
            // preprocessing. Its sheet is visible with the biome material.
            if(!source)return;
            foreach(var t in source.GetComponentsInChildren<Transform>(true))
            {
                if(t==source.transform||t.GetComponentInChildren<Collider>(true))continue;
                string n=t.name;
                bool sheet=n.StartsWith("WATER_Upper_Sheet_",StringComparison.Ordinal)
                       || n.StartsWith("BODY_LipRocks_",StringComparison.Ordinal);
                bool perch=n.StartsWith("SpringRock_",StringComparison.Ordinal)
                       || n.StartsWith("WATER_Pond",StringComparison.Ordinal)
                       || n.StartsWith("FX_Spray_Top",StringComparison.Ordinal);
                if(!sheet && !perch)continue;
                var p=t.position;
                if(sheet)
                {
                    var axis=t.InverseTransformDirection(Vector3.up);
                    var scale=t.localScale;
                    if(Abs(axis.z)>.999f)scale.z*=k;
                    else if(Abs(axis.y)>.999f)scale.y*=k;
                    else if(Abs(axis.x)>.999f)scale.x*=k;
                    else continue;
                    t.localScale=scale;
                    p.y=p.y*k;
                }
                else if(p.y>5f)
                {
                    bool rock=n.StartsWith("SpringRock_",StringComparison.Ordinal);
                    if(rock)t.localScale*=.81f;
                    p.y=p.y*k+(rock?-.107f:.016f);
                    // At the head of the first spring the broad eleventh slab
                    // used to span the chute. Seat it on the south shoulder
                    // beside stone 10, leaving the central spillway open.
                    if(n=="SpringRock_11" && source.gameObject.scene.name.StartsWith("L01_",StringComparison.Ordinal))
                    {
                        t.localScale=Vector3.Scale(t.localScale,new Vector3(.74f,.74f,.91f));
                        p+=new Vector3(.356f,.009f,-.574f);
                    }
                }
                else continue;
                t.position=p;
            }
        }

        // The older exterior plates compressed 43 m of the east ledge
        // into 5.375 m but left the pump, panel and tower on their previous
        // coordinates. Unfold the shelf outside the board. Ease into the
        // adjacent corners and recover the original texel density.
        static float Spread(float x,float z)
        {
            if(x<=131f || x>=182f || z>=-12f || z<=-138f)return 0f;
            // Expand only the first ledge. Carry progressively less of the
            // shift into the next ridges or their north faces stretch flat.
            float near=SmoothStep(0f,1f,InverseLerp(-41f,-55f,z));
            float far=SmoothStep(0f,1f,InverseLerp(-138f,-106f,z));
            float span=Max(0f,x-133.42f);
            float rim=SmoothStep(0f,1f,span/36f);
            float spread=Min((x-131f)*7f,16.9f);
            float flank=SmoothStep(0f,1f,InverseLerp(-12f,-97f,z));
            float factor=Lerp(near,.27f*flank,rim);
            return spread*factor*far*SmoothStep(1f,0f,InverseLerp(169.5f,182f,x));
        }
        static void UnfoldEasternShelf(Transform t)
        {
            if(!t.TryGetComponent<MeshFilter>(out var filter))return;
            var src=filter.sharedMesh;
            if(!src || !src.name.StartsWith("L01_OUT3_",StringComparison.Ordinal) || !src.isReadable)return;
            var vertices=src.vertices;var uv=src.uv;var normals=src.normals;
            bool dunes=t.name.StartsWith("OUT3_Dunes_",StringComparison.Ordinal);
            bool face=t.name.StartsWith("OUT3_Rock_",StringComparison.Ordinal);
            var toWorld=t.localToWorldMatrix;var toLocal=t.worldToLocalMatrix;
            bool changed=false;
            for(int i=0;i<vertices.Length;i++)
            {
                var old=toWorld.MultiplyPoint3x4(vertices[i]);
                float move=Spread(old.x,old.z);
                if(move<=0)continue;
                changed=true;
                var next=old;next.x+=move;
                vertices[i]=toLocal.MultiplyPoint3x4(next);
                if(uv.Length==vertices.Length)
                {
                    if(dunes || (face && Abs(uv[i].x-old.x*.125f)<.003f && Abs(uv[i].y-old.z*.125f)<.003f))
                        uv[i].x+=move*.125f;
                    else if(Abs(Abs(uv[i].x)-old.x/16f)<.003f && Abs(Abs(uv[i].x)-Abs(old.z)/16f)>.003f)
                        uv[i].x+=Sign(uv[i].x)*move/16f;
                }
                if(normals.Length!=vertices.Length)continue;
                var n=toLocal.transpose.MultiplyVector(normals[i]);
                n.x/=1f+50f*(Spread(old.x+.01f,old.z)-Spread(old.x-.01f,old.z));
                n.z-=n.x*50f*(Spread(old.x,old.z+.01f)-Spread(old.x,old.z-.01f));
                normals[i]=toWorld.transpose.MultiplyVector(n).normalized;
            }
            if(!changed)return;
            var mesh=UnityEngine.Object.Instantiate(src);
            mesh.name=src.name+"_EastShelf";mesh.vertices=vertices;mesh.uv=uv;
            mesh.normals=normals;mesh.RecalculateBounds();
            if(src.tangents.Length==vertices.Length && uv.Length==vertices.Length)mesh.RecalculateTangents();
            filter.sharedMesh=mesh;
        }

        public static int Settle(Scene scene)
        {
            if(!scene.IsValid()||scene.name.Length<4||scene.name[3]!='_')return 0;
            string lv=scene.name.Substring(0,3);
            bool city=lv=="L17"||lv=="L20";
            if(!city && lv!="L01"&&lv!="L02"&&lv!="L03"&&lv!="L04")return 0;
            if(!city)OzSaguaro.Settle(scene);
            var moved=new HashSet<Transform>();
            float k=lv=="L17"?.239f:lv=="L20"?.209f:.188f;
            foreach(var root in scene.GetRootGameObjects())
            {
                if(lv=="L01" || lv=="L02")
                    foreach(var spring in root.GetComponentsInChildren<WaterfallFx>(true))SettleSpring(spring,k);
                bool exterior=root.name==lv+"_OuterOases" || root.name=="L01_AirService" || root.name=="L20_OuterDistricts";
                if(!exterior && root.name!="Environment")continue;
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(renderer.GetComponent<Collider>())continue;
                    var t=renderer.transform;
                    string s=t.name;
                    bool plate=s.StartsWith("OUT3_",StringComparison.Ordinal) || s.StartsWith("CLF3_",StringComparison.Ordinal);
                    bool tall=!city && s.StartsWith("d0",StringComparison.Ordinal) &&
                        (s.Contains("_Settlement_")||s.Contains("_Supply_crate_")||s.Contains("_Solar_array_"));
                    if(!plate&&!tall&&!exterior)continue;
                    if(!plate)
                    {
                        if(tall)
                        {
                            while(t.parent && t.parent!=root.transform &&
                                t.parent.name.StartsWith("d0",StringComparison.Ordinal))t=t.parent;
                        }
                        else if(lv=="L20" && exterior)
                        {
                            // The district is an empty transform at the origin. Its sites
                            // have distinct local datums for piers, freight and wrecks.
                            while(t.parent && t.parent!=root.transform && t.parent.parent!=root.transform)
                                t=t.parent;
                        }
                        else while(t.parent && t.parent!=root.transform)t=t.parent;
                    }
                    if(moved.Contains(t)||t.GetComponentInChildren<Collider>(true))continue;
                    var p=t.position;
                    if(plate || p.sqrMagnitude<.0004f)
                    {
                        if(t.childCount!=0)continue;
                        if(lv=="L01" && plate)UnfoldEasternShelf(t);
                        var axis=t.InverseTransformDirection(Vector3.up);
                        var scale=t.localScale;
                        if(Abs(axis.z)>.999f)scale.z*=k;
                        else if(Abs(axis.y)>.999f)scale.y*=k;
                        else if(Abs(axis.x)>.999f)scale.x*=k;
                        else continue;
                        t.localScale=scale;
                        p.y*=k;
                    }
                    else
                    {
                        if(p.y<.52f || tall&&p.y<2f)continue;
                        // Keep trees, props and LOD groups upright. Lower the one
                        // shared root, never move pieces of one assembly separately.
                        p.y=p.y*k-.06f;
                        if(lv=="L01" && tall)
                        {
                            // Stay clear of the crumbling lip at z -54.
                            if(s.StartsWith("d037_",StringComparison.Ordinal))p.z-=2.2f;
                            else if(s.StartsWith("d038_",StringComparison.Ordinal)){p.x-=.67f;p.z-=1.62f;}
                            else if(s.StartsWith("d039_",StringComparison.Ordinal)){p.x+=.66f;p.z-=1.90f;}
                        }
                        if(tall && s.Contains("_Settlement_"))t.localScale*=.77f;
                        else if(lv=="L20" && t.name.StartsWith("L18R_",StringComparison.Ordinal))t.localScale*=.80f;
                    }
                    t.position=p;
                    moved.Add(t);
                }
            }
            Debug.Log($"[OpenZ] {lv} seated {moved.Count} external meshes");
            return moved.Count;
        }
    }
}
#endif

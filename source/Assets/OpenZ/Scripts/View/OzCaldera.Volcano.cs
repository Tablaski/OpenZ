using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using OpenZ.Sim;

namespace OpenZ
{
    // L07 is a lighting and surface kit. No scene save, collider replacement, height or map edits.
    public sealed partial class OzCaldera
    {
        bool stratovolcano => level == OzVolcanic.Level;
        static readonly bool original = Array.Exists(Environment.GetCommandLineArgs(),arg =>
            string.Equals(arg,"-oz-l07-v1",StringComparison.OrdinalIgnoreCase));
#if UNITY_EDITOR
        public static bool ProofV1;
        public static bool UseOriginal => original || ProofV1;
#else
        public static bool UseOriginal => original;
#endif
        public static void AttachVolcano(ZGame g)
        {
            if (UseOriginal || g.level!=OzVolcanic.Level || Active) return;
            var kit=Resources.Load<GameObject>("OpenZ/Maps/VolcanoV2");
            if (!kit) {Debug.LogError("Missing Volcano V2 kit. Using V1.");return;}
            var root=Instantiate(kit);
            root.name="Volcano V2";
            if(root.scene!=g.gameObject.scene) SceneManager.MoveGameObjectToScene(root,g.gameObject.scene);
            root.SetActive(true);
        }

        void VolcanoSurface()
        {
            var sc=gameObject.scene;
            var found=false;
            var shell=Surface("basalt mantle",1.3f);
            foreach(var root in sc.GetRootGameObjects())
            {
                if(root.name!="Environment" && root.name!="L07_Rim")continue;
                foreach(var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(!mr.sharedMaterial)continue;
                    var id=mr.sharedMaterial.name;
                    if(id=="M_L07_Ground" && mr.name.StartsWith("TER_Ground",StringComparison.Ordinal))
                    {
                        mr.sharedMaterial=ground;found=true;
                    }
                    else if(id=="M_Cliff_VolcanicRock" || id=="M_L07_Bank" || id=="M_L07_RockDecor") mr.sharedMaterial=shell;
                }
            }
            if(!found) throw new InvalidOperationException("Volcano V2: expected L07 ground material");
        }

        void Shoulders()
        {
            // Alternating spurs and steep scarps between the working volcanoes.
            // Keep all added topography well outside the playable rectangle.
            for(int side=0;side<4;side++)
            {
                var m=new Batch();
                float n=side%2==0?W:H;
                Vector3 lateral=Side(side,1,0)-Side(side,0,0);
                Vector3 back=Side(side,0,1)-Side(side,0,0);
                for(float s=-17;s<n+34;s+=R(11,26))
                {
                    float d=R(95,114);
                    float group=R(.71f,1.34f)*(.83f+.29f*Mathf.Sin(.122f*s+side));
                    int k=R()>.6f?6:3;
                    for(int i=0;i<k;i++)
                    {
                        float r=R(4.5f,8.7f);
                        var p=Side(side,s+R(-6,7),d+R(-6,10),-3);
                        Spire(m,p,r,R(12,24)*group,R(0,3),back*R(1,8)+lateral*(R(-3,4)+group));
                    }
                }
                Flush(m,"Eroded slopes "+side,stone);
            }
        }

        void Blackwood(Batch m, Vector3 o,float scale)
        {
            // Splintered trunks with buttressed, fire-scarred roots draped down the basalt.
            var warm=C(0x584433);var coal=C(0x2d2723);var charred=C(0x423930);
            var tilt=Axis(R()*tau);
            var knee=o+scale*(Up(R(.72f,1.12f))+tilt*.23f);
            var top=knee+scale*(Up(R(.32f,.92f))+tilt*.51f);
            m.Rail(o,knee,.255f*scale,.19f*scale,coal);
            m.Rail(knee,top,.172f*scale,.144f*scale,charred);
            for(int i=0;i<5;i++)
            {
                Vector3 d=Axis(i*tau*.2f+R(-.15f,.15f));
                var p=o+scale*(d*R(.25f,.53f)+Up(.23f));
                var q=o+scale*(d*R(.65f,1.08f)-Up(.17f));
                m.Rail(o+Up(scale*.49f),p,.128f*scale,.09f*scale,charred);
                m.Rail(p,q,.075f*scale,.07f*scale,coal);
                if (i<3)
                {
                    var elbow=knee+d*(.57f*scale)+Up(R(-.18f,.59f)*scale);
                    var tip=elbow+scale*(d*.27f+Up(R(.47f,.84f)));
                    m.Rail(knee,elbow,.128f*scale,.111f*scale,charred);
                    m.Rail(elbow,tip,.06f*scale,.061f*scale,warm);
                    m.Rail(elbow,elbow+(d*.455f+Up(.2f))*scale,.046f*scale,.05f*scale,coal);
                }
            }
        }
        void Talus()
        {
            for(int q=0;q<4;q++)
            {
                var m=new Batch();var stems=new Batch();
                foreach(var b in map.objects)
                {
                    if(b.kind!="map_item:rock" || (b.x<map.width/2?0:1)+(b.y<map.height/2?0:2)!=q) continue;
                    if(R()>.225f) continue;
                    var o=P(b.x*2+1,-.28f,-b.y*2-5);
                    for(int j=0;j<4;j++)
                    {
                        var v=o+Axis(R()*tau)*R(.41f,1.17f);
                        Pebble(m,v,R(.29f,.95f),R(.68f,1.45f),Tint(C(0x5c5140),R(.55f,1.23f)));
                    }
                    if(R()<.31f)Blackwood(stems,o+Axis(R()*tau)*1.32f,R(1.31f,2.1f));
                }
                Flush(m,"Basalt talus "+q,stone);
                Flush(stems,"Petrified grove "+q,metal);
            }
        }
    }
}

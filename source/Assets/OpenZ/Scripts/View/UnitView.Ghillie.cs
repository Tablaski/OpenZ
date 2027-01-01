using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OpenZ
{
    public partial class UnitView
    {
        Material ghillieCoat, ghillieFibre;
        GameObject ghillieShell;
        Mesh ghillieMesh;
        bool coatVisible;
        readonly List<(Renderer renderer, Material[] original, Material[] camo)> uniform = new List<(Renderer,Material[],Material[])>();
        static readonly Vector3[] Ribbon = new Vector3[5];
        static byte[] ribbonFaces;
        static int users;
        static UniversalAdditionalCameraData sceneCamera;
        static CameraOverrideOption oldColor;

        void WearGhillie()
        {
            var shader = Resources.Load<Shader>("SniperGhillie");
            var camera = Camera.main;
            if (!camera || !shader) return;
            if (ribbonFaces == null)
            {
                var asset = Resources.Load<TextAsset>("GhillieRibbon");
                if (!asset || asset.bytes.Length != 69) return;
                using var input = new BinaryReader(new MemoryStream(asset.bytes));
                for (int i=0;i<5;i++) Ribbon[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                ribbonFaces=input.ReadBytes(9);
            }
            if (stance && Obj.GhillieHidden) stance.PrepareGhilliePose();
            if (users++ == 0 || !sceneCamera)
            {
                sceneCamera = camera.GetUniversalAdditionalCameraData();
                oldColor = sceneCamera.requiresColorOption;
                sceneCamera.requiresColorTexture = true;
            }
            ghillieCoat = new Material(shader);
            ghillieCoat.SetFloat("_Snow",game.World.Map.planet=="arctic" ? 1f : 0f);
            if (game.World.UnitTesting != null) ghillieCoat.SetFloat("_Playground",1f);
            ghillieFibre = new Material(ghillieCoat);
            ghillieFibre.SetFloat("_Fiber",1f);
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var random = new System.Random(348);
            float Sample() => (float)random.NextDouble();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                var original = r.sharedMaterials;
                var coat = new Material[original.Length];
                for(int i=0;i<coat.Length;i++) coat[i]=ghillieCoat;
                uniform.Add((r,original,coat));
                r.sharedMaterials=coat;
                Mesh mesh;
                if (r is SkinnedMeshRenderer sk)
                {
                    mesh = new Mesh();
                    sk.BakeMesh(mesh);
                }
                else mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var points = mesh.vertices;
                var ids = mesh.triangles;
                if (r is SkinnedMeshRenderer) Destroy(mesh);
                for (int i=0;i<points.Length;i++) points[i]=r.transform.TransformPoint(points[i]);
                bool weapon=r.name.Contains("Weapon");
                for (int k=0;k+2<ids.Length;k+=3)
                {
                    var a=points[ids[k]];
                    var b=points[ids[k+1]];
                    var c=points[ids[k+2]];
                    var cross=Vector3.Cross(b-a,c-a);
                    var normal=cross.normalized;
                    if (normal.y<-.4f) continue;
                    int count=Mathf.FloorToInt(cross.magnitude*(weapon?1100:300)+Sample());
                    for (int j=0;j<count;j++)
                    {
                        float u=Sample(),v=Sample();
                        if (u+v>1) { u=1-u; v=1-v; }
                        var root=a+(b-a)*u+(c-a)*v;
                        float angle=Sample()*Mathf.PI*2;
                        var ray=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                        float len=weapon ? .04f+.06f*Sample() : .08f+.14f*Sample();
                        var side=new Vector3(-ray.z,0,ray.x)*len*(.045f+.14f*Sample());
                        var color=new Color(Sample(),Sample(),Sample(),0);
                        int first=vertices.Count;
                        for(int i=0;i<Ribbon.Length;i++)
                        {
                            var p=Ribbon[i];
                            var point=root+side*p.x+(ray*p.y+Vector3.up*p.z+(i<2?Vector3.zero:normal*.42f))*len;
                            vertices.Add(transform.InverseTransformPoint(point));
                            color.a=i<2?0:i<4?1:.4f;
                            colors.Add(color);
                        }
                        foreach(var index in ribbonFaces) triangles.Add(first+index);
                    }
                }
            }
            ghillieMesh=new Mesh { indexFormat=IndexFormat.UInt32, name="Ghillie fibres" };
            ghillieMesh.SetVertices(vertices);
            ghillieMesh.SetColors(colors);
            ghillieMesh.SetTriangles(triangles,0);
            ghillieMesh.RecalculateNormals();
            ghillieShell=new GameObject("Ghillie fibres") { layer=gameObject.layer };
            ghillieShell.transform.SetParent(transform,false);
            ghillieShell.AddComponent<MeshFilter>().sharedMesh=ghillieMesh;
            ghillieShell.AddComponent<MeshRenderer>().sharedMaterial=ghillieFibre;
            coatVisible = true;
        }

        // Reuse the mesh and materials throughout the reveal, without touching the unit's pose or gameplay.
        void ShowCoat(bool visible)
        {
            if (!ghillieCoat || visible == coatVisible) return;
            foreach (var entry in uniform)
                if (entry.renderer) entry.renderer.sharedMaterials = visible ? entry.camo : entry.original;
            if (ghillieShell) ghillieShell.SetActive(visible);
            coatVisible = visible;
        }

        // Test the prone meshes rather than the padded standing selection rectangle.
        internal bool GhillieUnderPointer(Ray ray)
        {
            if (!ghillieCoat) return false;
            if (ghillieShell && ghillieShell.GetComponent<MeshRenderer>().bounds.IntersectRay(ray)) return true;
            foreach (var entry in uniform)
                if (entry.renderer && entry.renderer.enabled && entry.renderer.bounds.IntersectRay(ray)) return true;
            return false;
        }

        void ClearGhillie()
        {
            if (!ghillieCoat) return;
            foreach (var entry in uniform)
                if (entry.renderer) entry.renderer.sharedMaterials=entry.original;
            uniform.Clear();
            if (ghillieShell) ghillieShell.SetActive(false);
            Destroy(ghillieShell);
            Destroy(ghillieMesh);
            Destroy(ghillieCoat);
            Destroy(ghillieFibre);
            ghillieCoat=null;
            coatVisible=false;
            if (--users==0 && sceneCamera) sceneCamera.requiresColorOption=oldColor;
        }
    }
}

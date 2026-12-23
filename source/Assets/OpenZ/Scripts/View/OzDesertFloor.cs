// OpenZ (GPL-3.0). Replace the missing floor under the cut-away desert cliffs.
// Projected one-metre cells match the authored terrain and retain the whole
// river bed. This visual mesh has no collision, pathfinding or decal role.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OpenZ
{
    internal sealed class OzDesertFloor : MonoBehaviour
    {
        const int Pad = 24;
        Mesh shoe;
        void OnDestroy() { if (shoe) Destroy(shoe); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (!Application.isPlaying || !OzDesert.IsNewScene(scene.name)) return;
            var ground = GameObject.Find("TER_Ground");
            var bed = GameObject.Find("TER_RiverBed");
            if (!ground || !bed || ground.scene != scene || bed.scene != scene) return;
            var src = ground.GetComponent<MeshRenderer>();
            if (!src || !src.sharedMaterial || !src.sharedMaterial.HasProperty("_GroundSize")) return;
            var spans = src.sharedMaterial.GetVector("_GroundSize");
            var mesh = BedMesh(ground, bed, Mathf.RoundToInt(spans.x), Mathf.RoundToInt(spans.y));
            if (!mesh) return;
            var go = new GameObject("Desert cliff backing") { layer = ground.layer };
            if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<OzDesertFloor>().shoe = mesh;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = src.sharedMaterial;
            r.renderingLayerMask = src.renderingLayerMask;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = src.receiveShadows;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.lightProbeUsage = LightProbeUsage.Off;
        }

        // Match the exact imported terrain instead of relying on the simulation
        // grid, which has twice the cell size and no surface heights.
        static Mesh BedMesh(GameObject ground, GameObject bed, int w, int h)
        {
            int pitch = w + 1, n = pitch * (h + 1);
            if (w < 80 || h < 80 || n >= 65535) return null;
            var full = new bool[w * h];
            var fixedEdge = new bool[n];
            var height = new float[n];
            int coverage = 0;
            bool Read(GameObject source)
            {
                var filter = source.GetComponent<MeshFilter>();
                var m = filter ? filter.sharedMesh : null;
                if (!m || !m.isReadable) return false;
                Vector3[] p = m.vertices;
                var matrix = source.transform.localToWorldMatrix;
                var ids = new int[p.Length];
                for (int i = 0; i < p.Length; i++)
                {
                    Vector3 a = matrix.MultiplyPoint3x4(p[i]);
                    int x = Mathf.RoundToInt(a.x), y = Mathf.RoundToInt(-a.z);
                    if (Mathf.Abs(a.x-x) > .05f || Mathf.Abs(-a.z-y) > .05f) return false;
                    x += Pad; y += Pad;
                    if ((uint)x > w || (uint)y > h) return false;
                    int id = ids[i] = y*pitch+x;
                    height[id] = a.y; fixedEdge[id] = true;
                }
                var tris = m.triangles;
                for (int i=0;i<tris.Length;i+=3)
                {
                    int a = ids[tris[i]], b = ids[tris[i+1]], c = ids[tris[i+2]];
                    int x = Mathf.Min(a%pitch, Mathf.Min(b%pitch,c%pitch));
                    int y = Mathf.Min(a/pitch, Mathf.Min(b/pitch,c/pitch));
                    if (x>=w || y>=h) return false;
                    if (!full[y*w+x]) { full[y*w+x]=true; ++coverage; }
                }
                return true;
            }
            if (!Read(ground) || !Read(bed) || coverage < w*h/4) return null;

            // Soften the join around low water and the folds of the adjacent
            // sand without moving any original boundary vertex.
            for (int i = 0; i < n; i++)
                if (!fixedEdge[i]) height[i] = -.083f;
            for (int pass=0; pass<4; pass++)
                for (int i=pitch+1; i<n-pitch-1; i++)
                {
                    if (fixedEdge[i] || i%pitch==0 || i%pitch==w) continue;
                    height[i] = .25f*(height[i-1]+height[i+1]+height[i-pitch]+height[i+pitch]);
                }
            var vertices = new System.Collections.Generic.List<Vector3>(12288);
            var uvs = new System.Collections.Generic.List<Vector2>(vertices.Capacity);
            var faces = new System.Collections.Generic.List<int>(55296);
            var index = new int[n];
            int Emit(int x, int y)
            {
                int i = y*pitch+x;
                if (index[i] != 0) return index[i]-1;
                vertices.Add(new Vector3(x-Pad,height[i],Pad-y));
                index[i] = vertices.Count;
                // The outer strip of the ground paint contains uninterrupted
                // sand. Do not fetch the old block-shaped cliff guide marks.
                float u = 3.2f + Mathf.PingPong(x + .24f*y + 2.8f*Mathf.Sin(.142f*y), 9.5f);
                uvs.Add(new Vector2(u/w,1f-(.5f+(h-1f)*y/h)/h));
                return index[i]-1;
            }
            int Span(int x,int y)
            {
                // Collapse large flat patches. Leave every shared border
                // sample alone, including isolated slivers under the rock.
                for (int k=4; k>1; k/=2)
                {
                    if (x%k!=0 || y%k!=0 || x+k>w || y+k>h) continue;
                    bool clear=true;
                    for (int j=y; j<=y+k && clear;j++)
                        for (int i=x; i<=x+k;i++)
                            if (fixedEdge[j*pitch+i] || Mathf.Abs(height[j*pitch+i]+.083f) > .00001f)
                            { clear=false; break; }
                    if(clear) return k;
                }
                return 1;
            }
            for (int y=0;y<h;y++)
                for (int x=0;x<w;x++)
                {
                    if (full[y*w+x]) continue;
                    int k=Span(x,y);
                    if(k>1)
                        for (int j=0; j<k; j++)
                            for (int i=0; i<k; i++) full[(y+j)*w+x+i]=true;
                    int a=Emit(x,y), b=Emit(x+k,y), c=Emit(x,y+k), d=Emit(x+k,y+k);
                    faces.Add(a); faces.Add(b); faces.Add(c);
                    faces.Add(c); faces.Add(b); faces.Add(d);
                }
            if (vertices.Count==0) return null;
            var mesh = new Mesh { name="Desert cliff backing" };
            mesh.SetVertices(vertices); mesh.SetUVs(0,uvs); mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}

using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ.EditorTools
{
    // After the source-layout guard, before static batching. The build copy
    // gets the same scenery placement as the editor's live match.
    public sealed class OzPrepareBackdrop : IProcessSceneWithReport
    {
        public int callbackOrder => -11000;
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            if(report==null)return;
            int n=OzLegacyRelief.Settle(scene);
            if(!scene.name.StartsWith("L10_",StringComparison.Ordinal))return;
            // Both versions share one scene. Preserve the original positions
            // until the in-game variant is selected.
            foreach(var root in scene.GetRootGameObjects())
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name=r.name;
                if(!(root.name=="L10_Outer"||name.StartsWith("L10_NorthDrift_",StringComparison.Ordinal)||
                    name.StartsWith("CLF3_",StringComparison.Ordinal)||name.StartsWith("OUT3_",StringComparison.Ordinal)||
                    name=="EastSaddles"||name.StartsWith("RID",StringComparison.Ordinal)||name.StartsWith("BER",StringComparison.Ordinal)))continue;
                if(r.GetComponent<Collider>())continue;
                var flags=GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if((flags&StaticEditorFlags.BatchingStatic)==0)continue;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,flags & ~StaticEditorFlags.BatchingStatic);
                n++;
            }
            Debug.Log($"[OpenZ] L10 outer scenery outside static batches {n}");
        }
    }
}

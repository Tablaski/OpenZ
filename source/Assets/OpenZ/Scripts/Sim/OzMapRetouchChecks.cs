// OpenZ-VK (GPL-3.0).
#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using P = UnityEngine.Vector2Int;

namespace OpenZ.Sim
{
    // Run in Unity from Tools/OpenZ or -executeMethod OpenZ.Sim.OzMapRetouchChecks.Run.
    // In-memory fixtures only. Does not write portfolio maps or tutorial preferences.
    public static class OzMapRetouchChecks
    {
        static void Check(bool success,string what)
        {
            if(!success)throw new InvalidOperationException("Map editor regression: "+what);
        }

        [UnityEditor.MenuItem("Tools/OpenZ/Check Maps Portfolio editor")]
        public static void Run()
        {
            for(int biome=0;biome<5;biome++)
            {
                var source=OzPortfolioGenerator.ReserveDraw("RetouchFixture",0,
                    new OzPortfolioGenerator.DrawOptions{Planet=biome});
                var src=JsonUtility.ToJson(source);
                var editor=new OzMapRetouch(source);
                void Apply(Action change)
                {
                    var before=JsonUtility.ToJson(editor.Map);
                    editor.Change(change);
                    string after=JsonUtility.ToJson(editor.Map);
                    Check(before!=after&&OzPortfolioMap.ValidGrid(editor.Grid),"valid transaction");
                    editor.History(false);
                    Check(JsonUtility.ToJson(editor.Map)==before,"undo");
                    editor.History(true);
                    Check(JsonUtility.ToJson(editor.Map)==after,"redo");
                }
                Check(editor.Access=="Open","connected reference map");
                Apply(()=>editor.Shift(new P(31,40),new P(36,40)));
                Check(editor.Grid.ClassAt(36,40)==ZClass.Road&&editor.Grid.ClassAt(37,40)==ZClass.Road
                    &&editor.Grid.ClassAt(31,40)==ZClass.Ground,"two-tile section");
                Apply(()=>editor.Patch(new P(13,25),new P(16,26),"Add rocks"));
                Apply(()=>editor.Patch(new P(22,25),new P(23,26),"Slow water"));
                Apply(()=>editor.Move(new P(13,25),new P(20,25),false));
                Check(editor.Grid.objects.Count(o=>o.Type=="rock")==4,"shoreline clip");
                Apply(()=>editor.Place(new P(25,27),"howitzer","neutral"));
                Apply(()=>editor.Move(new P(25,27),new P(24,22),false));
                var snapshot=JsonUtility.ToJson(editor.Map);
                try{editor.Change(()=>editor.Place(new P(24,22),"jeep","neutral"));}
                catch(InvalidOperationException){}
                Check(snapshot==JsonUtility.ToJson(editor.Map),"collision rollback");
                Apply(()=>editor.Move(new P(24,22),new P(24,22),true));
                Apply(()=>editor.Place(new P(14,39),"grenades","neutral"));
                Apply(()=>editor.Move(new P(7,8),new P(10,9),false));
                Apply(()=>editor.Move(new P(43,6),new P(43,5),false));
                Check(JsonUtility.ToJson(source)==src,"library source unchanged");
                Check(editor.Map.MatchGrid()!=null,"match grid");

                Apply(()=>editor.PlacePair(new P(24,35),"gun","neutral",true));
                Check(editor.Grid.objects.Any(v=>v.Type=="gun"&&v.x==70&&v.y==59),"mirrored two-tile weapon");
                var fork=OzMapRetouch.Copy(editor.Map);
                fork.id=fork.grid.file="PM00000000000000000001";
                fork.title="Editor fork";
                editor.Saved(fork);
                Check(!editor.Dirty&&editor.CanUndo,"save preserves undo");
                editor.History(false);
                Check(editor.Dirty&&editor.Map.id==fork.id&&editor.Grid.file==fork.id,"undo stays on fork");
                editor.History(true);
                Check(!editor.Dirty&&editor.Map.title=="Editor fork","redo to checkpoint");
                var grid=source.grid;
                // Keep randomized flags outside the synthetic double lane.
                foreach(var obj in grid.objects.Where(v=>v.Type=="flag"&&v.y==18&&v.x<30))obj.x=26;
                void Road(int x,int y)=>grid.classes[x+y*grid.width]=(int)ZClass.Road;
                Road(12,12);Road(50,13);
                for(int y=15;y<=24;y++)
                {
                    Road(15,y);Road(16,y);Road(21,y);Road(22,y);
                    if(y<=16||y>=23)for(int x=17;x<=20;x++)Road(x,y);
                }
                editor=new OzMapRetouch(source);
                var selection=editor.Scan(new P(10,10),new P(24,25),false);
                Check(selection.Contains(new P(12,12))&&!selection.Contains(new P(50,13)),"bounded scan");
                Check(selection.Contains(new P(21,19))&&!selection.Contains(new P(15,19)),"parallel road");
                Apply(()=>editor.Clear(selection));
                Check(editor.Grid.ClassAt(50,13)==ZClass.Road,"outside rectangle untouched");

                for(int x=0;x<grid.width;x++)for(int y=40;y<45;y++)
                    grid.classes[x+y*grid.width]=(int)ZClass.Impassable;
                for(int y=40;y<45;y++){Road(48,y);Road(49,y);}
                grid.objects.Add(new ZMapData.Obj{ot=2,oid=6,kind="building:bridge_vert",
                    owner="neutral",x=47,y=40,health_percent=100});
                editor=new OzMapRetouch(source);
                Apply(()=>editor.Toggle(new P(48,41)));
                Check(editor.Access=="Repair required","last bridge may start destroyed");
                Apply(()=>editor.Toggle(new P(48,41)));
                Check(editor.Access=="Open","bridge restored");
            }
            Debug.Log("[OpenZ] Portfolio editor checks passed on five planets.");
        }
    }
}
#endif

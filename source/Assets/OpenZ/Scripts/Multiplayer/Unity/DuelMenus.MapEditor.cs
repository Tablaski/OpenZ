// OpenZ-VK (GPL-3.0).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OpenZ.Experimental;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using P = UnityEngine.Vector2Int;

namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        static string TutorialSeen => OzForkPreferences.MapEditorTutorialKey;
        static readonly (string title,string message)[] Lessons =
        {
            ("Quick fixes","Drag a box to scan roads in one area, or scan the whole map. Use Locate to inspect each suggestion. Uncheck roads to keep them. Apply a subset and return to Scan area for the rest. Select section picks a complete stretch between turns. Click it again to deselect."),
            ("Roads and terrain","Drag a straight road sideways to keep square corners. Draw a rectangle to add rocks or slow water. Move a rock with Move group to carry its neighbours. Only dry, free tiles are kept."),
            ("Bridges and forts","Click a bridge to destroy or restore it. Repair required means there is a route if the bridges are repaired. Auto repair only means no crane route was found. Move object carries fort guns with the fort."),
            ("Opening forces","Use Owner to reassign units. Use Place for supplies, scenery, neutral weapons and units. Choose an owner before placing. Starting slots and Fort turrets override the deployment for each team. Check the technology rules before play."),
            ("Paint","Choose Paint for water, rocks or erasing. Drag a stroke or resize the brush in tiles. Wand selects connected areas. Box selects a rectangle. Combine picks with Multiple, then drag, rotate, grow or erase."),
            ("Territories","Choose Grid and drag a divider across the map. Its opposite follows. Rebuild grid replaces every boundary and redistributes flags. Undo reverses the entire change."),
            ("Camera","Use the wheel to zoom, middle drag to pan, and right drag to orbit in 3D. Click the minimap to navigate. Hide tools to enlarge the battlefield. Switch to 2D for a precise selection."),
            ("Balance","Use Balance and the arrow buttons to inspect paths to flags and pickups. Flag cost averages the three nearest flags from each fort in weighted tiles. Army, fort guns and likely pickups have separate estimated values. Warnings begin above 12.5% travel or 10% power difference."),
            ("Save your work","Ctrl Z undoes one gesture. Ctrl Y redoes it. Compare shows the last save. Save updates the selected portfolio map. Save As creates an independent map. Rebuild 3D in Maps Portfolio after changing terrain.")
        };
        static readonly string[] Categories={"Quick fixes","Roads","Robots","Rocks","Territories",
            "Water","Bridges","Forts","Flags","Buildings","Cannons","Vehicles","Supplies","Decor","Forest"};
        string Category=>Categories[editTab];
        bool Painting=>editTab is 3 or 5 or 14;
        bool chooseCategory;
        static readonly string[][] EditTools = {
            new[]{"Scan area","Select section"},
            new[]{"Move road","Draw road","Select section","Scan area"},
            new[]{"Place","Move object","Remove","Owner","Starting slots"},
            new[]{"Rocks","Eraser","Box","Wand","Add rocks","Move group"},
            new[]{"Borders"},
            new[]{"Slow water","Eraser","Box","Wand","Fill water","Dry ground"},
            new[]{"Bridge","Span"},
            new[]{"Move object","Fort turrets"},
            new[]{"Move object"},
            new[]{"Place","Move object","Remove"},
            new[]{"Place","Move object","Remove","Owner"},
            new[]{"Place","Move object","Remove","Owner","Starting slots"},
            new[]{"Place","Move object","Remove"},
            new[]{"Place","Move object","Remove"},
            new[]{"Forest","Thin forest"}
        };
        static readonly string[] CategoryTips={
            "Inspect and fix short roads and duplicate lanes.",
            "Draw, shift, select and remove complete road sections.",
            "Place squads, move them and set their team or starting slot.",
            "Paint, erase, move or reshape rock groups. Water stays protected.",
            "Drag symmetric dividers or rebuild the territory grid.",
            "Paint shallow water, resize a pool or restore dry ground.",
            "Move, extend or restore bridges over water or lava.",
            "Move a fort with its turrets or edit its four mounts. Orientation is fixed.",
            "Move a flag within its own territory on clear dry terrain.",
            "Place and move factories, radars and repair facilities.",
            "Place or move field cannons. Four per territory including fort turrets.",
            "Place, move or assign vehicles and set starting equipment.",
            "Place grenades and rockets or move existing pickups.",
            "Add, move or remove huts on clear ground.",
            "Paint Jungle vegetation. Existing roads, riverbanks and buildings guide the canopy."
        };

        static readonly string[] Owners={"neutral","red","blue"};
        OzMapRetouch retouch;
        string editTool,editMessage,editDialog,editTitle,editCamera;
        int editTab,editType,editKind,editTeam,editSlot,lesson;
        bool showDifferences;
        bool prepareEditView,edit3D,editWide,editCompare,editNavigation,editPaths,editMirror;
        Texture2D editTexture;
        OzPortfolioKit.Preview editView;
        IEnumerator editWork;
        readonly HashSet<P> editCells=new();
        OzMapRetouch.RoadReport roadReport;
        int reportPage;
        float editZoom=1;
        Vector2 editCenter=Vector2.one*.5f;

        void BeginEdit(OzPortfolioMap active)
        {
            retouch=new OzMapRetouch(active);
            chooseCategory=false;terrainPick.Clear();multiple=false;brushWidth=brushHeight=3;
            prepareEditView=true;
            InputSystem.onEvent-=EditorKeyEvent;
            InputSystem.onEvent+=EditorKeyEvent;
            editTab=editType=editKind=editTeam=editSlot=0;
            editTool="Scan area";editTitle=active.title;
            edit3D=editWide=editCompare=editPaths=editMirror=false;
            editNavigation=false;showDifferences=false;editZoom=1;editCenter=Vector2.one*.5f;
            editMessage=editCamera=editDialog="";
            ScanAll();
            if(PlayerPrefs.GetInt(TutorialSeen,0)==0)StartLessons();
        }
        void StartLessons(){lesson=0;editDialog="Tutorial";}
        void FinishLessons()
        {
            PlayerPrefs.SetInt(TutorialSeen,1);PlayerPrefs.Save();editDialog="";
        }
        RenderTexture lastEditFrame;
        void DropEditFrame()
        {
            if(lastEditFrame)RenderTexture.ReleaseTemporary(lastEditFrame);
            lastEditFrame=null;
        }
        void RefreshEditView()
        {
            if(edit3D&&editView!=null&&editWork==null&&editView.Texture)
            {
                DropEditFrame();
                lastEditFrame=RenderTexture.GetTemporary(editView.Texture.descriptor);
                Graphics.Blit(editView.Texture,lastEditFrame);
            }
            ReleaseEditView();
        }
        void ReleaseEditView()
        {
            (editWork as IDisposable)?.Dispose();editWork=null;
            if(editView!=null)
            {
                if(editView.ViewRevision>0)editCamera=editView.SaveCamera();
                editView.Dispose();editView=null;
            }
            if(editTexture)Destroy(editTexture);
            editTexture=null;
        }
        void EndEdit()
        {
            StopEditorKeys();DropEditFrame();ReleaseEditView();roadReport=null;retouch=null;ClearRoads();editDialog="";
            PortfolioRefresh();
        }
        void EditorBack()
        {
            if(editDialog=="Tutorial")FinishLessons();
            else if(editDialog!="")editDialog="";
            else if(editCompare){editCompare=false;ReleaseEditView();}
            else if(retouch.Dirty)editDialog="Discard changes?";
            else EndEdit();
            PortfolioRefresh();
        }
        enum EditKey { None, Undo, Redo, Save, SaveAs, Water, Stone, Eraser, Box, Wand, Rotate, Grow, Erase, Smaller, Larger }
        EditKey pendingKey;
        void StopEditorKeys()
        {
            InputSystem.onEvent-=EditorKeyEvent;
            pendingKey=EditKey.None;
        }
        void EditorKeyEvent(InputEventPtr evt,InputDevice device)
        {
            if(device is not Keyboard kb||retouch==null||editDialog!=""||editCompare||
                (!evt.IsA<StateEvent>()&&!evt.IsA<DeltaStateEvent>()))return;
            bool Down(UnityEngine.InputSystem.Controls.KeyControl key)=>
                key.ReadValueFromEvent(evt,out float value)?value>0:key.isPressed;
            bool Pressed(UnityEngine.InputSystem.Controls.KeyControl key)=>!key.isPressed&&Down(key);
            if(!Down(kb.leftCtrlKey)&&!Down(kb.rightCtrlKey))
            {
                if(Down(kb.leftAltKey)||Down(kb.rightAltKey))return;
                bool Letter(string key,UnityEngine.InputSystem.Controls.KeyControl fallback)=>
                    Pressed(kb.FindKeyOnCurrentKeyboardLayout(key)??fallback);
                if(Letter("b",kb.bKey))pendingKey=EditKey.Water;
                else if(Letter("k",kb.kKey))pendingKey=EditKey.Stone;
                else if(Letter("e",kb.eKey))pendingKey=EditKey.Eraser;
                else if(Letter("m",kb.mKey))pendingKey=EditKey.Box;
                else if(Letter("w",kb.wKey))pendingKey=EditKey.Wand;
                else if(Painting)
                {
                    if(Letter("r",kb.rKey))pendingKey=EditKey.Rotate;
                    else if(Letter("g",kb.gKey))pendingKey=EditKey.Grow;
                    else if(Pressed(kb.deleteKey))pendingKey=EditKey.Erase;
                    else if(Pressed(kb.leftBracketKey))pendingKey=EditKey.Smaller;
                    else if(Pressed(kb.rightBracketKey))pendingKey=EditKey.Larger;
                }
                return;
            }
            bool shift=Down(kb.leftShiftKey)||Down(kb.rightShiftKey);
            if(Pressed(kb.FindKeyOnCurrentKeyboardLayout("z")??kb.zKey))
                pendingKey=shift?EditKey.Redo:EditKey.Undo;
            else if(Pressed(kb.FindKeyOnCurrentKeyboardLayout("y")??kb.yKey))pendingKey=EditKey.Redo;
            else if(Pressed(kb.FindKeyOnCurrentKeyboardLayout("s")??kb.sKey))
                pendingKey=shift?EditKey.SaveAs:EditKey.Save;
        }
        #if UNITY_EDITOR
        internal static void CheckEditorKeys(OzPortfolioMap source)
        {
            var host=new GameObject("Editor keyboard fixture");
            host.SetActive(false);
            var kb=InputSystem.AddDevice<Keyboard>();
            var menus=host.AddComponent<DuelMenus>();
            try
            {

                menus.page=Page.Portfolio;
                menus.BeginEdit(source);
                menus.editDialog="";
                menus.ApplyEdit(()=>menus.retouch.Patch(new P(13,25),new P(16,26),"Add rocks"));
                void Chord(params Key[] keys)
                {
                    InputSystem.QueueStateEvent(kb,new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));
                    InputSystem.Update();
                    menus.TickEdit();
                    InputSystem.QueueStateEvent(kb,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                    InputSystem.Update();
                    menus.TickEdit();
                }
                if(!menus.retouch.CanUndo)throw new InvalidOperationException("Keyboard fixture: "+menus.editMessage);
                Chord(Key.LeftCtrl,kb.FindKeyOnCurrentKeyboardLayout("z")?.keyCode??Key.Z);
                if(menus.retouch.Dirty||!menus.retouch.CanRedo)throw new InvalidOperationException("Ctrl Z failed");
                Chord(Key.LeftCtrl,kb.FindKeyOnCurrentKeyboardLayout("y")?.keyCode??Key.Y);
                if(!menus.retouch.Dirty||!menus.retouch.CanUndo)throw new InvalidOperationException("Ctrl Y failed");
                Chord(Key.LeftCtrl,Key.LeftShift,Key.S);
                if(menus.editDialog!="Save As")throw new InvalidOperationException("Ctrl Shift S failed");
                Debug.Log("[Retouch] Unity keyboard undo, redo and Save As passed.");
            }
            finally
            {
                menus.StopEditorKeys();
                InputSystem.RemoveDevice(kb);
                DestroyImmediate(host);
            }
        }
        #endif
        void TickEdit()
        {
            if(retouch==null)return;
            if(page!=Page.Portfolio){EndEdit();return;}
            var key=pendingKey;
            pendingKey=EditKey.None;
            if(editDialog==""&&!editCompare)
            {
                if((int)key>=(int)EditKey.Water&&(int)key<=(int)EditKey.Wand)
                {
                    ChangeTab(key==EditKey.Water?5:key==EditKey.Stone?3:editTab is 3 or 5?editTab:3);
                    editTool=key switch {EditKey.Water=>"Slow water",EditKey.Stone=>"Rocks",_=>key.ToString()};PortfolioRefresh();
                }
                if(key is EditKey.Rotate or EditKey.Grow or EditKey.Erase)Shape(key.ToString());
                if(key is EditKey.Smaller or EditKey.Larger)
                {
                    int d=key==EditKey.Smaller?-1:1;
                    brushWidth=Mathf.Clamp(brushWidth+d,1,retouch.Grid.width);
                    brushHeight=Mathf.Clamp(brushHeight+d,1,retouch.Grid.height);PortfolioRefresh();
                }
                if(key is EditKey.Undo or EditKey.Redo)StepEdit(key==EditKey.Redo);
                if(key is EditKey.Save or EditKey.SaveAs){AskSave(key==EditKey.SaveAs);PortfolioRefresh();}
            }
            if(editWork==null||editDialog!="")return;
            try
            {
                if(editWork.MoveNext())return;
                (editWork as IDisposable)?.Dispose();editWork=null;
                editView.Reset();editView.Move(0,-25,0,Vector2.zero);
                editView.RestoreCamera(editCamera);editView.Render();DropEditFrame();if(!edit3D)return;
                PortfolioRefresh();
            }
            catch(Exception e)
            {
                editMessage="3D unavailable: "+e.Message;edit3D=false;DropEditFrame();
                ReleaseEditView();PortfolioRefresh();
            }
        }
        void AskSave(bool variant)
        {
            editTitle=retouch.Map.title+(variant?" copy":"");
            if(editTitle.Length>48)editTitle=editTitle.Substring(0,48);
            editDialog=variant?"Save As":"Save";
            editMessage="";
        }
        void SaveEdit()
        {
            try
            {
                var m=OzMapRetouch.Copy(retouch.Map);
                string title=editTitle.Trim();
                bool variant=editDialog=="Save As";
                if(title.Length==0||title.Any(char.IsControl))throw new InvalidOperationException("Enter a name.");
                if(OzPortfolioLibrary.Entries.Any(v=>(variant||v.id!=m.id)&&string.Equals(v.title,title,StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Choose a different name.");
                if(editDialog=="Rename")
                {
                    if(title!=m.title)retouch.Change(()=>retouch.Map.title=title);
                    editDialog="";editMessage="Draft name updated. Save to keep it.";return;
                }
                retouch.ValidateSave();
                if(variant)
                {
                    m.id=m.grid.file="PM"+Guid.NewGuid().ToString("N").Substring(0,20);
                    m.matches=0;m.scores=new int[3];m.favorite=false;
                }
                m.title=title;
                if(retouch.Dirty||variant)m.builtWith=0;
                OzPortfolioLibrary.Save(m);
                retouch.Saved(m);portfolioActive=m.id;editDialog="";
                ForgetPortfolioPoster(m.id);ForgetPortfolioHD(m.id);ForgetPortfolioMinimaps(m.id);
                if(roomTechMap==m.id)roomTechMap=null;
                ClearMapCards();
                if(!m.Playable)OzPortfolioLibrary.InvalidatePreview(m);
                editMessage=m.Playable?"Saved.":"Saved. Choose Build 3D in Maps Portfolio to play.";
            }
            catch(Exception e){editMessage=e.Message;}
        }
        void ClearRoads()
        {
            editCells.Clear();
        }
        void ToggleGroup(HashSet<P> group)
        {
            if(group.IsSubsetOf(editCells))editCells.ExceptWith(group);
            else editCells.UnionWith(group);
            editMessage=editCells.Count+" road tiles selected";
        }
        void ScanAll()=>ScanArea(P.zero,new P(retouch.Grid.width-1,retouch.Grid.height-1));
        void ScanArea(P a,P b)
        {
            roadReport=new OzMapRetouch.RoadReport(retouch,a,b);
            reportPage=0;
            editTool="Scan area";
            ShowReportSelection();
            editMessage=roadReport.Total==0?"No obvious defects. Use Select section for manual edits.":
                (roadReport.Total==1?"1 suggestion":roadReport.Total+" suggestions")+". Review the amber tiles before applying.";
        }
        void ShowReportSelection()
        {
            ClearRoads();
            if(editTool=="Scan area")
                editCells.UnionWith(roadReport.Remaining.Where(s=>s.Selected).SelectMany(s=>s.Cells));
        }
        void AfterLayoutChange()
        {
            roadReport.Refresh(retouch);
            ShowReportSelection();
            RefreshEditView();
        }
        void BuildRoadReport(RectTransform panel)
        {
            var rows=roadReport.Remaining.ToArray();
            int chosen=rows.Count(s=>s.Selected);
            const int perPage=4;
            int pages=Math.Max(1,(rows.Length+perPage-1)/perPage);
            reportPage=Mathf.Clamp(reportPage,0,pages-1);
            bool whole=roadReport.Start==P.zero&&roadReport.End==new P(retouch.Grid.width-1,retouch.Grid.height-1);
            EditButton(panel,"Whole map",15,245,181,ScanAll);
            EditButton(panel,whole?"Scan again":"Rescan area",202,245,181,
                ()=>ScanArea(roadReport.Start,roadReport.End));
            Label(panel,(whole?"Map":"Area")+" report    "+rows.Length+" of "+roadReport.Total+" remaining",15,307,369,20,OzUi.Ink);
            if(rows.Length==0)
            {
                Hud.Label(panel,"No suggestions",roadReport.Total==0?
                    "No short ends or double roads found. Use Select section to remove a road by hand.":
                    "No suggestions still match this layout. Scan again to check for new issues.",19,OzUi.Ink2).Body(16,365,364);
            }
            int y=349;
            foreach(var row in rows.Skip(reportPage*perPage).Take(perPage))
            {
                EditButton(panel,(row.Selected?"[x] ":"[ ] ")+row.Kind+"  ("+row.Cells.Length+")",15,y,198,
                    ()=>{row.Selected=!row.Selected;ShowReportSelection();},selectedChoice:row.Selected);
                EditButton(panel,"Locate",218,y,92,()=>{
                    var p=(Vector2)(row.Cells[0]+row.Cells.Last()+P.one)*.5f;
                    editCenter=new Vector2(p.x/retouch.Grid.width,1-p.y/retouch.Grid.height);
                    var span=row.Cells.Last()-row.Cells[0]+P.one;
                    editZoom=Mathf.Clamp(.75f/Mathf.Max((float)span.x/retouch.Grid.width,(float)span.y/retouch.Grid.height),1,8);
                    edit3D=false;DropEditFrame();
                    editMessage=row.Kind+" at "+row.Cells[0]+"   /   "+row.Cells.Length+" tiles";
                });
                EditButton(panel,"Fix",315,y,69,()=>ApplyEdit(()=>Surface(()=>roadReport.Apply(retouch,row))),true);
                y+=52;
            }
            if(pages>1)
            {
                EditButton(panel,"<",15,560,76,()=>reportPage--,enabled:reportPage>0);
                Label(panel,"Page "+(reportPage+1)+" / "+pages,135,572,164,18,OzUi.Ink);
                EditButton(panel,">",308,560,76,()=>reportPage++,enabled:reportPage+1<pages);
            }
            void SelectAll(bool value)
            {
                foreach(var row in rows)row.Selected=value;
                ShowReportSelection();
            }
            EditButton(panel,"Select all",15,616,181,()=>SelectAll(true),enabled:chosen<rows.Length);
            EditButton(panel,"Select none",202,616,181,()=>SelectAll(false),enabled:chosen>0);
            EditButton(panel,"REMOVE "+chosen+" SELECTED  /  "+editCells.Count+" TILES",15,670,369,
                ()=>ApplyEdit(()=>Surface(()=>roadReport.Apply(retouch))),true,chosen>0);
            Label(panel,"Drag on the map to scan a new area.",15,732,369,17,OzUi.Ink2);
        }
        void StepEdit(bool redo)
        {
            if(redo ? !retouch.CanRedo : !retouch.CanUndo)return;
            terrainPick.Clear();retouch.History(redo);AfterLayoutChange();
            editMessage=redo?"Redone":"Undone";PortfolioRefresh();
        }
        void ApplyEdit(Action edit)
        {
            try
            {
                retouch.Change(edit);AfterLayoutChange();
                editMessage="Applied. Ctrl Z to undo.";
            }
            catch(Exception e){editMessage=e.Message;}
            PortfolioRefresh();
        }
        string[] Choices()=>editTool=="Fort turrets"?OzPortfolioMap.CannonTypes.Prepend("").ToArray():
            editTool=="Starting slots"?OzPortfolioMap.StartingArmyTypes.Prepend("").ToArray():Category=="Supplies"?new[]{"grenades","rockets"}:Category=="Decor"?new[]{"hut"}:OzMapRetouch.Types[editType];

        void Gesture(P a,P b)
        {
            if(retouch==null||editCompare||editDialog!=""||(edit3D&&editWork!=null))return;
            if(editMirror&&!retouch.North(a)&&editTool!="Scan area")
            {editMessage="Mirror mode: work in the upper half.";PortfolioRefresh();return;}
            if(editTab==4){ApplyEdit(()=>retouch.ResizeBorder(a,b));return;}
            if(Painting&&editTool is "Box" or "Wand")
            {
                if(terrainPick.Contains(a)&&a!=b){Shape("Move",b-a);return;}
                var region=retouch.PickTerrain(a,b,editTool=="Wand",Category);
                if(editMirror)region.RemoveWhere(p=>!retouch.North(p));
                if(!multiple&&Keyboard.current?.shiftKey.isPressed!=true)terrainPick.Clear();
                if(region.IsSubsetOf(terrainPick))terrainPick.ExceptWith(region);else terrainPick.UnionWith(region);
                editMessage=terrainPick.Count+" tiles selected";PortfolioRefresh();return;
            }
            if(editTool=="Scan area"||editTool=="Select section")
            {
                if(editTool=="Scan area")ScanArea(a,b);
                else ToggleGroup(retouch.Scan(a,b,true));
                PortfolioRefresh();return;
            }
            ApplyEdit(()=>Modify(a,b));
        }
        void Surface(Action edit)
        {
            if(editMirror)retouch.PairSurface(edit);else edit();
        }
        void Modify(P a,P b)
        {
            if(editMirror)
            {
                if(!retouch.North(editTool=="Place"?b:a))throw new InvalidOperationException("Mirror mode: work in the upper half.");
                if(editTool is "Move object" or "Owner" or "Remove" or "Bridge")
                {
                    retouch.PairObject(a,b,Category,editTool,Owners[editTeam]);return;
                }
                if(editTool=="Span")
                {
                    retouch.Span(a,b);
                    var shift=Math.Abs(a.x-b.x)>Math.Abs(a.y-b.y)?P.up:P.right;
                    retouch.Span(retouch.Opposite(a)-shift,retouch.Opposite(b)-shift);
                    return;
                }
                if(editTool!="Place"){retouch.PairSurface(()=>ModifyOne(a,b));return;}
            }
            ModifyOne(a,b);
        }
        void ModifyOne(P a,P b)
        {
                switch(editTool)
                {
                    case "Span":retouch.Span(a,b);break;
                    case "Bridge":
                        if(retouch.Pick(a,"Bridges")==null)throw new InvalidOperationException("Start on the bridge.");
                        if((a-b).sqrMagnitude<9)retouch.Toggle(a);
                        else
                        {
                            var deck=retouch.At(a);
                            if(deck==null||!OzMapRetouch.Bridge(deck))throw new InvalidOperationException("Drag from a bridge.");
                            retouch.Move(a,b,false);
                        }
                        break;
                    case "Move object":case "Move group":case "Remove":retouch.Move(a,b,editTool=="Remove",Category);break;
                    case "Owner":retouch.ChangeOwner(a,Owners[editTeam],Category);break;
                    case "Draw road":retouch.DrawRoad(a,b);break;
                    case "Move road":retouch.Shift(a,b);break;
                    case "Add rocks":case "Fill water":case "Dry ground":retouch.PatchPair(a,b,editTool=="Fill water"?"Slow water":editTool,false);break;
                    case "Place":
                        var kind=Choices()[editKind];
                        retouch.PlacePair(b,kind,Owners[editTeam],editMirror);
                        break;
                    default:throw new InvalidOperationException("Use Apply slot on the left.");
                }
        }
        OzEditPointer activePointer;
        (RectInt footprint,string error) DropTest(P a,P b,bool moving)
        {
            var box=new RectInt(b,P.one);
            try
            {
                if(editMirror&&!retouch.North(a))return (box,"Mirror mode: work in the upper half.");
                if(editTool=="Place")box=OzMapRetouch.PlacementBounds(b,Choices()[editKind]);
                if(editTool is "Move object" or "Move group" or "Remove" or "Owner" or "Bridge")
                {
                    var picked=retouch.Pick(a,Category);
                    if(picked==null)return (box,"Select "+Category.ToLowerInvariant()+" only.");
                    box=OzMapRetouch.Bounds(picked);
                    if(!moving)return (box,null);
                    box.position+=b-a;
                }
                else if(editTool=="Move road"&&!moving)
                    return (box,retouch.Section(a)==null?"Choose a straight road section.":null);
                else if(editTool is "Draw road" or "Span"&&!moving)return (box,null);
                retouch.Preview(()=>Modify(a,b));
                return (box,null);
            }
            catch(Exception e){return (box,e.Message);}
        }

        void BuildEditor()
        {
            var help=Hud.Img(root,"Tool description",new Color32(27,24,33,249));
            help.raycastTarget=false;help.rectTransform.TL(492,761,1090,106);
            hoverBox=help.gameObject;
            hoverText=Hud.Label(help.transform,"Explanation","",24,OzUi.Ink).Body(22,16,1045);
            hoverText.graphic.raycastTarget=false;hoverBox.SetActive(false);
            var map=editCompare?retouch.Baseline:retouch.Map;
            var grid=map.grid;
            if(!editTexture)
            {
                try { editTexture=OzPortfolioMinimap.Build(PortfolioMinimapGrid(map),2304); }
                catch(Exception error)
                {
                    editMessage="Deployment preview unavailable: "+error.Message;
                    editTexture=OzPortfolioMinimap.Build(grid,2304);
                }
            }
            if((edit3D||prepareEditView)&&editView==null)
            {
                try
                {
                    prepareEditView=false;editView=new OzPortfolioKit.Preview(PortfolioMinimapGrid(map));
                    editWork=editView.Build();
                }
                catch(Exception e){editMessage=e.Message;edit3D=false;DropEditFrame();editView?.Dispose();editView=null;}
            }
            var differences=showDifferences?retouch.Differences():null;
            EditButton(root,"CATEGORIES",1008,25,206,()=>{chooseCategory=!chooseCategory;editWide=false;},selectedChoice:chooseCategory,enabled:!editCompare,
                tip:"Filter picks by category. Switch tools without losing the scan report.");
            EditButton(root,"SCAN REPORT",1226,25,201,()=>{ChangeTab(0);editWide=false;},enabled:!editCompare,
                tip:"Return to the remaining suggestions. Scan again to replace the report.");
            EditButton(root,editMirror?"MIRROR  /  NORTH":"MIRROR",1439,25,202,()=>{editMirror=!editMirror;terrainPick.Clear();},editMirror,!editCompare,
                tip:"Edit the upper half. Repeat each gesture after a 180 degree turn and swap the two teams.");
            EditButton(root,showDifferences?"DIFF  /  "+differences.Count:"DIFFERENCES",1653,25,215,()=>showDifferences=!showDifferences,
                showDifferences,!editCompare,tip:"Pink marks show terrain, objects, teams and territory edges that differ after rotation.");
            EditButton(root,"PORTFOLIO",52,98,160,EditorBack);
            string caption=map.title.Length>31?map.title.Substring(0,30)+"…":map.title;
            Label(root,(retouch.Dirty?"* ":"")+caption,228,106,441,21,OzUi.Ink);
            EditButton(root,"RENAME",676,98,125,()=>{AskSave(false);editDialog="Rename";},enabled:!editCompare);
            EditButton(root,"UNDO",813,98,100,()=>StepEdit(false),enabled:!editCompare&&retouch.CanUndo);
            EditButton(root,"REDO",921,98,100,()=>StepEdit(true),enabled:!editCompare&&retouch.CanRedo);
            EditButton(root,editCompare?"RESUME":"COMPARE",1030,98,150,()=>{editCompare=!editCompare;ReleaseEditView();},editCompare);
            EditButton(root,"TUTORIAL",1190,98,150,StartLessons);
            EditButton(root,"SAVE",1350,98,125,()=>AskSave(false),enabled:!editCompare);
            EditButton(root,"SAVE AS",1485,98,149,()=>AskSave(true),true,!editCompare);
            EditButton(root,editWide?"SHOW TOOLS":"HIDE TOOLS",1644,98,224,()=>editWide=!editWide);
            bool full=editWide;
            float left=full?52:470,w=1868-left;
            if(!full&&!editCompare)BuildEditTools();
            if(!full&&editCompare)
            {
                var panel=PortfolioPanel("Last saved version",52,162,400,850);
                Hud.Label(panel,"Compare hint","Read only. The camera stays in place so you can compare the same area.",20,OzUi.Ink2).Body(18,76,364);
                EditButton(panel,"RESUME EDITING",16,213,368,EditorBack,true);
            }
            var board=PortfolioMat(root,"Editor viewport",left,162,w,735).rectTransform;
            bool live=edit3D&&editWork==null;
            bool frozen=edit3D&&!live&&lastEditFrame;
            var image=DrawPortfolioImage(board,live?(Texture)editView.Texture:frozen?lastEditFrame:editTexture,0,0,w,735);
            image.raycastTarget=true;
            var input=image.gameObject.AddComponent<OzEditPointer>();
            input.width=grid.width;input.height=grid.height;
            input.view=live?editView:null;input.apply=Gesture;
            activePointer=input;
            input.readOnly=chooseCategory||editDialog!=""||editCompare||(edit3D&&editWork!=null);
            if(editTool is "Move object" or "Move group" or "Place" or "Owner" or "Remove" or "Bridge" or "Span" or "Move road" or "Draw road")
            {
                input.inspect=DropTest;
                var reason=Hud.Label(root,"Drop feedback","",20,new Color32(255,152,125,255)).Body(left+694,917,w-700);
                reason.graphic.raycastTarget=false;
                input.explain=message=>{
                    reason.Set(message??"");
                    if(statusText!=null)statusText.graphic.enabled=string.IsNullOrEmpty(message);
                };
            }
            input.roadPreview=editTool=="Move road"?retouch:null;
            if(Painting&&!input.readOnly&&editTool is "Slow water" or "Rocks" or "Eraser" or "Forest" or "Thin forest")
            {
                input.mask=retouch.BrushMask(editTool,Category);input.mirror=editMirror;
                input.dry=editTool is "Eraser" or "Thin forest";input.brushWidth=brushWidth;input.brushHeight=brushHeight;
                input.finish=cells=>ApplyEdit(()=>Surface(()=>retouch.Stroke(
                    editMirror?cells.Where(retouch.North):cells,editTool)));
            }
            input.pan=(v)=>{editCenter=v;};
            input.zoom=(v)=>{editZoom=v;};
            var marks=Hud.Node("Retouch marks",image.transform).gameObject.AddComponent<OzEditMarks>();
            marks.rectTransform.Fill();marks.raycastTarget=false;marks.pointer=input;input.marks=marks;
            if(!live&&!frozen)input.Frame(editCenter,editZoom);
            input.enabled=!frozen;
            if(!editCompare&&!frozen){marks.selection=Painting?terrainPick:editCells;marks.routes=editPaths?retouch.Routes:null;}
            input.differences=editCompare?null:differences;input.mirror=editMirror&&!editCompare;
            {
                int edge=editNavigation?298:170;
                var inset=PortfolioMat(board,"Navigator",w-edge-20,12,edge+8,edge+8).rectTransform;
                var nav=DrawPortfolioImage(inset,editTexture,4,4,edge,edge);
                var overview=Hud.Node("Live changes",nav.transform).gameObject.AddComponent<OzEditMarks>();
                overview.rectTransform.Fill();overview.raycastTarget=false;overview.pointer=input;
                overview.overview=true;overview.selection=marks.selection;input.overview=overview;
                nav.raycastTarget=!frozen;
                var control=nav.gameObject.AddComponent<PortfolioMinimapNavigation>();
                if(live)
                {
                    control.CameraView=editView;
                    var frame=Hud.Node("Camera area",nav.transform).gameObject.AddComponent<PortfolioObserverMinimap>();
                    frame.rectTransform.Fill();frame.raycastTarget=false;frame.CameraView=editView;
                }
                else
                {
                    input.navigator=control;
                    control.ShowArea(image.uvRect);
                    control.Navigate=uv=>input.Frame(uv,Mathf.Max(2,editZoom));
                }
            }
            EditButton(root,"2D",left,909,80,()=>{edit3D=false;DropEditFrame();},!edit3D);
            EditButton(root,"3D",left+87,909,80,()=>edit3D=true,edit3D);
            EditButton(root,"MINIMAP",left+174,909,135,()=>editNavigation=!editNavigation,editNavigation);
            EditButton(root,"FIT",left+316,909,80,()=>{if(live)editView.Reset();else input.Frame(Vector2.one*.5f,1);});
            EditButton(root,"BALANCE",left+403,909,142,()=>editPaths=!editPaths,editPaths,!editCompare);
            for(int i=0;i<2;i++)
            {
                int offset=i==0?-1:1;
                EditButton(root,i==0?"<":">",left+553+i*65,909,58,()=>{
                    retouch.Focus+=offset;retouch.Analyze();editPaths=true;
                },enabled:!editCompare);
            }
            statusText=Hud.Label(root,"Status",edit3D&&editWork!=null?"Building 3D preview...":editCompare?"LAST SAVED VERSION":editMessage,19,OzUi.Amber).Body(left+694,919,w-700);
            statusText.graphic.raycastTarget=false;
            Label(root,editCompare?"":retouch.Access+"    |    "+retouch.Report,left,979,w,18,retouch.Warning?OzUi.Amber:OzUi.Ink2);
            hoverBox.transform.SetAsLastSibling();
            if(editDialog!="")EditModal();
        }

        OzText hoverText,statusText;
        GameObject hoverBox;
        void EditButton(Transform parent,string title,float x,float y,float width,Action action,
            bool primary=false,bool enabled=true,bool selectedChoice=false,string tip=null)
        {
            var rect=PortfolioButton(parent,title,x,y,width,action,primary,enabled,selectedChoice:selectedChoice);
            tip??=title switch
            {
                "FIX" or "Scan area"=>"Drag a rectangle to find complete short ends and duplicate roads inside it.",
                "Whole map"=>"Scan the entire map again. This replaces the report without changing any road.",
                "Scan again" or "Rescan area"=>"Update the report for the same area. You decide which changes to apply.",
                "Locate"=>"Frame this road in 2D without applying or selecting it.",
                "Fix"=>"Remove only this suggestion. Other selections stay available.",
                "Select section"=>"Click a route between turns or intersections. Click again to deselect it.",
                "Select all" or "Select none"=>"Update checkboxes on every page. The map stays unchanged.",
                "Bridge"=>"Click a bridge to change its condition. Drag along the bank to move the crossing.",
                "Move road"=>"Drag a straight section sideways. Amber shows its old position, mint its destination.",
                "Draw road"=>"Drag between two points to lay a two-tile road with a square turn.",
                "Move object" or "Remove" or "Place"=>CategoryTips[editTab],
                "Move group"=>"Drag any rock to move its entire connected group. Water and occupied cells are skipped.",
                "Add rocks"=>"Drag a rectangle. Rocks fill free ground and follow existing shores.",
                "Slow water" when Painting=>"B   Paint shallow water. Shorelines follow your stroke automatically.",
                "Slow water"=>"Fill a rectangle with shallow water. Use Paint for freehand strokes.",
                "Dry ground"=>"Drain shallow water inside a rectangle. Deep water remains.",
                "PAINT"=>"Freehand water and rocks, eraser, multiple selection, wand and rotation.",
                "GRID" or "Borders"=>"Move a border and its opposite or rebuild all territories at once.",
                "LAND"=>"Draw and move roads, fill rectangles, move rocks or edit bridges.",
                "PLACE"=>"Choose an item and owner, then click a clear tile. Mirror places the opposite team too.",
                "Rocks"=>"K   Paint rocks on clear ground. Roads, water and occupied tiles are protected.",
                "Eraser"=>"E   Restore ground in this category only.",
                "Forest" or "Thin forest"=>CategoryTips[14],
                "Box"=>"M   Drag around rocks or water. Drag inside your selection to move it.",
                "Wand"=>"W   Click one rock or shallow tile to select the whole connected area.",
                "Multiple"=>"Combine several areas. Click an already selected group to subtract it.",
                "Deselect"=>"Clear the terrain selection without changing the map.",
                "Grow"=>"G   Expand by one tile on free ground. Obstacles and shores stay in place.",
                "Rotate"=>"R   Turn the selection clockwise by 90 degrees around its centre.",
                "Erase"=>"Delete   Restore ground beneath the selection.",
                "Mirror both sides" or "MIRROR BOTH SIDES"=>"Repeat this action on the opposite side, rotated through 180 degrees.",
                "Owner"=>"Select a team and click a deployed unit or cannon to transfer it.",
                "Starting slots" or "Fort turrets"=>"Select a numbered position and a unit. Empty clears the chosen position.",
                "BALANCE"=>"Trace both routes. Compare army, fort defence, neutral resources and flag travel costs.",
                "FIT"=>"Return to a full view of the map.",
                "2D"=>"Flat map for precise tile editing and road inspection.",
                "3D"=>"Edit the terrain in perspective. Right drag to orbit, wheel to zoom.",
                "MINIMAP"=>"Enlarge or shrink the live minimap. Click it to move the camera.",
                "COMPARE"=>"View the last save without losing your edits. Resume to keep working.",
                "UNDO"=>"Ctrl Z   Reverse one complete gesture.",
                "REDO"=>"Ctrl Y   Reapply the last undone gesture.",
                "SAVE"=>"Ctrl S   Update this portfolio entry after confirmation.",
                "SAVE AS"=>"Ctrl Shift S   Keep both versions with independent names.",
                "RENAME"=>"Change the draft name. Save to update the portfolio.",
                "TUTORIAL"=>"Replay the editor walkthrough. Skip at any time.",
                "PORTFOLIO"=>"Return to saved maps. Unsaved edits require confirmation.",
                "HIDE TOOLS" or "SHOW TOOLS"=>"Toggle the side panel to change the workspace size.",
                _ when title.StartsWith("[")=>"Include or exclude this suggestion. Amber marks show the selected tiles.",
                _ when title.StartsWith("REMOVE")=>"Apply only the highlighted corrections as a single undoable change.",
                _ when title.StartsWith("Slot ")=>"Inspect this deployment slot before replacing its contents.",
                _=>null
            };
            if(tip!=null&&hoverBox)AddLobbyTip(rect,hoverText,tip,hoverBox);
        }
        int brushWidth=3,brushHeight=3,columns=3,rows=3;
        bool multiple;
        HashSet<P> terrainPick=new();
        void ChangeTab(int tab)
        {
            chooseCategory=false;editTab=tab;editTool=EditTools[tab][0];editTeam=editKind=0;
            editType=Category switch{"Cannons"=>1,"Vehicles"=>2,"Robots"=>3,"Buildings"=>4,_=>0};
            ClearRoads();terrainPick.Clear();editMessage="";
            if(tab==0)ShowReportSelection();
        }
        void Shape(string operation,P delta=default)
        {
            HashSet<P> updated=null;
            ApplyEdit(()=>Surface(()=>updated=retouch.Reshape(terrainPick,operation,delta)));
            if(updated!=null&&editMessage.StartsWith("Applied",StringComparison.Ordinal))terrainPick=updated;
        }
        void SizeRow(RectTransform panel,int top,string name,int value,int max,Action<int> set)
        {
            EditButton(panel,"-",15,top,60,()=>set(value-1),enabled:value>1,tip:"Decrease "+name.ToLowerInvariant()+" by one.");
            Label(panel,name+"   "+value,95,top+9,212,21,OzUi.Ink);
            EditButton(panel,"+",324,top,60,()=>set(value+1),enabled:value<max,tip:"Increase "+name.ToLowerInvariant()+" by one.");
        }
        void PaintTools(RectTransform panel)
        {
            if(editTab==4)
            {
                SizeRow(panel,218,"Columns",columns,64,n=>columns=n);
                SizeRow(panel,277,"Rows",rows,64,n=>rows=n);
                EditButton(panel,"Rebuild grid  /  "+(columns*rows)+" zones",15,344,369,
                    ()=>ApplyEdit(()=>retouch.Regrid(columns,rows)),true,columns*rows is >=3 and <=64,
                    tip:"Replace all boundaries. Keep one flag per non-fort zone. Undo restores the previous grid.");
                Hud.Label(panel,"Grid hint","Drag across a divider to move it and its opposite. Fort footprints must stay inside one zone.\n\nRebuild replaces the entire grid. Missing flags move to free, reachable ground.",21,OzUi.Ink2).Body(16,419,364);
                return;
            }
            if(editTool is "Rocks" or "Slow water" or "Eraser" or "Forest" or "Thin forest")
            {
                SizeRow(panel,325,"Width",brushWidth,retouch.Grid.width,n=>brushWidth=n);
                SizeRow(panel,382,"Height",brushHeight,retouch.Grid.height,n=>brushHeight=n);
                int i=0;
                foreach(int n in new[]{1,3,5,9})
                    EditButton(panel,n+" x "+n,15+94*i++,440,87,()=>brushWidth=brushHeight=n,
                        selectedChoice:brushWidth==n&&brushHeight==n,tip:"Set both brush dimensions in tiles.");
                EditButton(panel,"Mirror both sides",15,503,369,()=>editMirror=!editMirror,editMirror);
                Hud.Label(panel,"Stroke hint",editTab==14?CategoryTips[14]:"Drag to paint. Release to commit one stroke. Eraser restores ground.\n\nB  Water     K  Rocks     E  Eraser\n[  Smaller     ]  Larger",20,OzUi.Ink2).Body(17,580,364);
            }
            else
            {
                EditButton(panel,"Multiple",15,322,181,()=>multiple=!multiple,multiple);
                EditButton(panel,"Deselect",202,322,181,terrainPick.Clear);
                Label(panel,terrainPick.Count+" tiles selected",16,391,366,21,OzUi.Ink);
                int i=0;
                foreach(string action in new[]{"Grow","Rotate","Erase"})
                    EditButton(panel,action,15+i++*125,430,119,()=>Shape(action),enabled:terrainPick.Count!=0);
                Hud.Label(panel,"Select hint","Box selects only "+Category.ToLowerInvariant()+". Wand picks one connected area. Use Multiple to combine picks.\n\nDrag a selection to move it.\nW  Wand     M  Box     R  Rotate\nG  Grow     Del  Erase",20,OzUi.Ink2).Body(17,514,364);
            }
        }
        void BuildEditTools()
        {
            var panel=PortfolioPanel(chooseCategory?"What to retouch?":Category,52,162,400,850);
            EditButton(panel,chooseCategory?"Back to tools":"Categories   >",15,61,218,()=>chooseCategory=!chooseCategory,
                selectedChoice:chooseCategory,tip:"Choose what to retouch. Other categories cannot be picked by accident.");
            EditButton(panel,"Scan",241,61,143,()=>ChangeTab(0),editTab==0,
                tip:"Return to the existing road report. Use Scan again to refresh it.");
            if(chooseCategory)
            {
                for(int i=0;i<Categories.Length;i++)
                {
                    int tab=i;
                    if(tab==14&&retouch.Grid.planet!="jungle")continue;
                    EditButton(panel,Categories[i],15+i%2*187,137+i/2*72,181,()=>ChangeTab(tab),selectedChoice:editTab==tab,
                        tip:CategoryTips[i]);
                }
                Hud.Label(panel,"Filter","Choose a category to see its tools. Everything else stays protected.",22,OzUi.Ink2).Body(17,708,365);
                return;
            }

            var options=EditTools[editTab];
            for(int i=0;i<options.Length;i++)
            {
                string name=options[i];
                EditButton(panel,name,15+i%2*187,129+i/2*57,181,()=>{
                    if(Painting&&name is "Slow water" or "Rocks" or "Eraser" or "Forest" or "Thin forest")terrainPick.Clear();
                    editTool=name;ClearRoads();editKind=0;editMessage="";
                    if(name=="Scan area")ShowReportSelection();
                    if(name=="Place")editTeam=0;
                    if(name=="Starting slots"||name=="Fort turrets")editTeam=1;
                },selectedChoice:editTool==name);
            }
            if(editTab==4||Painting&&editTool is "Rocks" or "Slow water" or "Eraser" or "Forest" or "Thin forest" or "Box" or "Wand"){PaintTools(panel);return;}
            string hint=editTool switch{
                "Scan area"=>"Drag a box to find stubs and double roads. Only highlighted tiles will be removed.",
                "Select section"=>"Click one or more straight sections. Click again to deselect. Intersections stay in place.",
                "Bridge"=>"Click to destroy or restore. Drag sideways to a matching span. Check crane access.",
                "Span"=>"Drag from bank to bank to build a bridge. Start on a deck and drag along it to extend. Maximum 34 tiles.",
                "Fill water"=>"Drag a rectangle to fill clear ground with shallow water.",
                "Move object"=>CategoryTips[editTab],
                "Move group"=>"Drag rocks to a new location. Water and obstacles trim the group.",
                "Remove"=>"Remove only "+Category.ToLowerInvariant()+". Other categories stay protected.",
                "Draw road"=>"Drag from start to finish. The road is two tiles wide with a square turn.",
                "Move road"=>"Drag a straight section sideways. Connections use square corners.",
                "Add rocks"=>"Draw a box. Rocks adapt to water, roads and occupied tiles.",
                "Slow water"=>"Draw shallow water on unused ground. Vehicles cannot cross it.",
                "Dry ground"=>"Draw a box to drain shallow water.",
                _=>"Drag an object or connected rock group. Keep forts and flags in their territory."
            };
            if(editTool is "Add rocks" or "Fill water" or "Dry ground")
                EditButton(panel,"MIRROR BOTH SIDES",15,393,369,()=>editMirror=!editMirror,editMirror);
            if(editTool=="Owner")
            {
                for(int i=0;i<Owners.Length;i++)
                {
                    int team=i;
                    EditButton(panel,Owners[i].ToUpperInvariant(),15+i*125,320,119,()=>editTeam=team,editTeam==team);
                }
                hint="Choose an owner, then click an item in "+Category+". Fort guns use Fort turrets.";
            }
            if(editTool=="Scan area")BuildRoadReport(panel);
            if(editTool=="Select section")
            {
                EditButton(panel,"REMOVE SELECTED ("+editCells.Count+")",15,335,369,
                    ()=>ApplyEdit(()=>Surface(()=>retouch.Clear(editCells))),true,editCells.Count!=0);
                EditButton(panel,"CLEAR SELECTION",15,396,369,()=>{ClearRoads();editMessage="";});
            }
            if(editTool is "Place" or "Starting slots" or "Fort turrets")
            {
                bool slots=editTool!="Place";
                if(!slots)
                {
                    Label(panel,"Place  /  "+Category,16,329,360,22,OzUi.Ink);
                }
                else for(int i=0;i<4;i++)
                {
                    int slot=i;
                    EditButton(panel,"Slot "+(i+1),15+i*94,320,87,()=>editSlot=slot,editSlot==slot);
                }
                var choices=Choices();
                var choice=choices[editKind];
                EditButton(panel,"<",15,383,51,()=>editKind=(editKind+choices.Length-1)%choices.Length);
                if(slots)Label(panel,choice==""?"Empty":choice.Replace('_',' '),78,395,247,19,OzUi.Ink);
                else
                {
                    var item=Hud.Img(panel,"Drag item",new Color32(70,49,82,255));
                    item.rectTransform.TL(73,383,252,46);item.raycastTarget=true;
                    var name=Hud.Label(item.transform,"Item","Drag  /  "+choice.Replace('_',' '),19,OzUi.Ink);
                    name.FillParent(OzH.C,4,0,4,0);name.graphic.raycastTarget=false;
                    item.gameObject.AddComponent<OzDragItem>().target=()=>activePointer;
                    AddLobbyTip(item.rectTransform,hoverText,"Drag onto the map or click a clear tile. A red cross means the drop is blocked.",hoverBox);
                }
                EditButton(panel,">",332,383,52,()=>editKind=(editKind+1)%choices.Length);
                for(int i=0;i<3;i++)
                {
                    int team=i;
                    EditButton(panel,Owners[i].ToUpperInvariant(),15+i*125,446,119,()=>editTeam=team,
                        editTeam==team,slots?team!=0:team==0||editType is 1 or 2 or 3);
                }
                EditButton(panel,"MIRROR BOTH SIDES",15,507,369,()=>editMirror=!editMirror,editMirror);
                if(slots)
                {
                    bool gun=editTool=="Fort turrets";
                    var current=gun?retouch.Map.FortTurretChoices(editTeam==2):retouch.Map.StartingVehicleChoices(editTeam==2);
                    string item=current.ElementAtOrDefault(editSlot);
                    Label(panel,"Slot "+(editSlot+1)+" now holds "+(string.IsNullOrEmpty(item)?"nothing":item.Replace('_',' ')),
                        15,574,367,18,OzUi.Ink2);
                    EditButton(panel,(choice==""?"CLEAR ":"SET ")+(editMirror?"BOTH":Owners[editTeam].ToUpperInvariant())+"  /  SLOT "+(editSlot+1),15,614,369,()=>ApplyEdit(()=>{
                        retouch.Slot(gun,editTeam==2,editSlot,choice);
                        if(editMirror)retouch.Slot(gun,editTeam!=2,editSlot,choice);
                    }),true);
                }
                hint=slots?"Custom slots replace original deployment. Empty clears the selected slot.":CategoryTips[editTab]+" Click on clear ground.";
            }
            if(editTool!="Scan area")Hud.Label(panel,"Tool hint",hint,18,OzUi.Ink2).Body(18,editTool is "Place" or "Starting slots" or "Fort turrets"?682:486,362);
            Hud.Label(panel,"Camera keys","Wheel: zoom    Space + drag: pan\nRight drag: orbit in 3D",16,OzUi.Muted).Body(18,776,362);
        }
        void EditModal()
        {
            bool tutorial=editDialog=="Tutorial";
            var panel=PortfolioPanel(tutorial?$"Tutorial   {lesson+1}/{Lessons.Length}    {Lessons[lesson].title}":editDialog,
                460,333,1000,386,true);
            if(tutorial)
            {
                Hud.Label(panel,"Lesson",Lessons[lesson].message,23,OzUi.Ink).Body(35,90,928);
                EditButton(panel,"SKIP",35,302,176,FinishLessons);
                EditButton(panel,"PREVIOUS",553,302,189,()=>lesson--,enabled:lesson>0);
                EditButton(panel,lesson+1==Lessons.Length?"FINISH":"NEXT",758,302,200,()=>{
                    if(lesson+1==Lessons.Length)FinishLessons();else lesson++;
                },true);
                return;
            }
            EditButton(panel,"CANCEL",508,302,200,()=>editDialog="");
            if(editDialog=="Discard changes?")
            {
                Label(panel,"Leave without saving this draft?",33,104,930,24,OzUi.Ink);
                EditButton(panel,"DISCARD",727,302,231,EndEdit);
                return;
            }
            Label(panel,editDialog=="Rename"?"Rename the draft. Save to keep the new name.":editDialog=="Save"?"Update this portfolio entry. Save As keeps both versions.":"Create a new portfolio entry.",33,78,930,21,OzUi.Ink);
            Input(panel,"",33,139,928,editTitle,v=>editTitle=v,48);
            Label(panel,editMessage,33,230,930,18,OzUi.Amber);
            EditButton(panel,editDialog.ToUpperInvariant(),727,302,231,SaveEdit,true);
        }
    }

    internal sealed class OzDragItem : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        internal Func<OzEditPointer> target;
        public void OnBeginDrag(PointerEventData e){}
        public void OnDrag(PointerEventData e)=>target()?.DropItem(e,false);
        public void OnEndDrag(PointerEventData e)=>target()?.DropItem(e,true);
    }

    internal sealed class OzEditPointer : MonoBehaviour, IPointerDownHandler,IPointerUpHandler,IDragHandler,IScrollHandler,IPointerMoveHandler,IPointerExitHandler
    {
        internal Func<P,P,bool,(RectInt footprint,string error)> inspect;
        internal Action<string> explain;
        internal RectInt footprint;
        internal bool showing,blocked;
        internal Vector2 cursor;
        P from,to;
        bool moving;
        void HideTarget()
        {
            if(!showing)return;
            showing=false;RefreshMarks();explain(null);
        }
        void ShowTarget(Vector2 uv,bool drag)
        {
            if(inspect==null||readOnly)return;
            cursor=uv;RefreshMarks();
            var b=Tile(uv);
            var a=drag?Tile(start):b;
            if(showing&&from==a&&to==b&&moving==drag)return;
            showing=true;from=a;to=b;moving=drag;
            var result=inspect(a,b,drag);
            footprint=result.footprint;
            blocked=result.error!=null;
            explain(result.error);
        }
        internal void DropItem(PointerEventData e,bool commit)
        {
            if(!this||readOnly||!isActiveAndEnabled||e.button!=PointerEventData.InputButton.Left)return;
            if(!RectTransformUtility.RectangleContainsScreenPoint(Image.rectTransform,e.position,e.pressEventCamera))
            {HideTarget();return;}
            var uv=UV(e);ShowTarget(uv,false);
            if(!commit)return;
            if(!blocked){var p=Tile(uv);HideTarget();apply(p,p);}
        }
        internal int brushWidth,brushHeight;
        internal bool mirror,dry;
        internal HashSet<P> mask;
        internal Action<HashSet<P>> finish;
        internal readonly HashSet<P> stroke=new();
        readonly HashSet<P> dab=new();
        P last;
        P Bounded(Vector2 uv)=>P.Min(P.Max(Tile(uv),P.zero),new P(width-1,height-1));
        void BrushAt(Vector2 uv,bool join)
        {
            var p=Bounded(uv);
            if(join&&p==last)return;
            dab.Clear();
            OzMapRetouch.Stamp(dab,join?last:p,p,brushWidth,brushHeight);
            last=p;
            if(!join)stroke.Clear();
            if(mirror&&p.y*2>=height){RefreshMarks();return;}
            foreach(var q in dab)
            {
                if(mask.Contains(q))stroke.Add(q);
                if(!mirror)continue;
                var opposite=new P(width-1,height-1)-q;
                if(mask.Contains(opposite))stroke.Add(opposite);
            }
            RefreshMarks();
        }
        public void OnPointerMove(PointerEventData e)
        {
            if(!dragging)ShowTarget(UV(e),false);
            if(mask!=null&&!dragging&&!readOnly)BrushAt(UV(e),false);
        }
        public void OnPointerExit(PointerEventData e)
        {
            HideTarget();
            if(mask==null||dragging)return;
            stroke.Clear();RefreshMarks();
        }
        internal Action<P,P> apply;
        internal Action<Vector2> pan;
        internal Action<float> zoom;
        internal OzPortfolioKit.Preview view;
        internal OzEditMarks marks,overview;
        internal HashSet<P> differences;
        void RefreshMarks(){marks.SetVerticesDirty();if(overview)overview.SetVerticesDirty();}
        internal PortfolioMinimapNavigation navigator;
        internal int width,height;
        internal bool readOnly,dragging;
        internal OzMapRetouch roadPreview;
        internal OzMapRetouch.Run segment;
        internal P displacement;
        internal Vector2 start,end;
        RawImage Image=>GetComponent<RawImage>();
        float currentScale=1;
        Vector2 fitSize;
        internal void Frame(Vector2 center,float scale)
        {
            scale=Mathf.Clamp(scale,1,8);
            var rect=Image.rectTransform;
            if(fitSize==Vector2.zero)fitSize=rect.rect.size;
            currentScale=scale;
            var size=Vector2.Min(((RectTransform)rect.parent).rect.size,fitSize*scale);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
            rect.anchoredPosition=Vector2.zero;
            rect.sizeDelta=size;
            var span=size/(fitSize*scale);
            center=Vector2.Max(span*.5f,Vector2.Min(Vector2.one-span*.5f,center));
            Image.uvRect=new Rect(center-span*.5f,span);
            if(navigator)navigator.ShowArea(Image.uvRect);
            pan(center);zoom(scale);RefreshMarks();
        }
        Vector2 UV(PointerEventData e)
        {
            var r=Image.rectTransform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(r,e.position,e.pressEventCamera,out var v);
            return Rect.PointToNormalized(r.rect,v);
        }
        P Tile(Vector2 uv)
        {
            var p=view!=null?view.MapPointAt(uv):Rect.NormalizedToPoint(Image.uvRect,uv);
            return new P(Mathf.FloorToInt(p.x*width),Mathf.FloorToInt((1-p.y)*height));
        }
        public void OnPointerDown(PointerEventData e)
        {
            if(dragging)return;
            dragging=!readOnly&&e.button==PointerEventData.InputButton.Left&&Keyboard.current?.spaceKey.isPressed!=true;
            start=end=UV(e);
            if(mask!=null&&dragging)BrushAt(start,false);
            segment=dragging?roadPreview?.Section(Tile(start)):null;
            displacement=P.zero;
            RefreshMarks();
        }
        public void OnDrag(PointerEventData e)
        {
            if(dragging&&e.button!=PointerEventData.InputButton.Left)return;
            var pos=UV(e);
            if(dragging)
            {
                end=pos;
                if(mask!=null){BrushAt(pos,true);return;}
                ShowTarget(pos,true);
                if(segment!=null)
                {
                    var delta=Tile(end)-Tile(start);
                    displacement=segment.Across.x!=0?new P(delta.x,0):new P(0,delta.y);
                }
                RefreshMarks();return;
            }
            if(e.button==PointerEventData.InputButton.Right&&view!=null)
                view.Move(e.delta.x*.22f,-e.delta.y*.18f,0,Vector2.zero);
            else if(view!=null)
                view.CenterOn(view.MapPointAt(Vector2.one*.5f)+view.MapPointAt(end)-view.MapPointAt(pos));
            else Frame(Image.uvRect.center+(end-pos)*Image.uvRect.size,currentScale);
            end=pos;RefreshMarks();
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(!dragging||e.button!=PointerEventData.InputButton.Left)return;
            dragging=false;
            if(mask!=null)
            {
                BrushAt(UV(e),true);
                finish(stroke);
                return;
            }
            if(!RectTransformUtility.RectangleContainsScreenPoint(Image.rectTransform,e.position,e.pressEventCamera)){RefreshMarks();return;}RefreshMarks();
            var a=Tile(start);var b=Tile(UV(e));
            bool Valid(P p)=>p.x>=0&&p.x<width&&p.y>=0&&p.y<height;
            if(Valid(a)&&Valid(b))apply(a,b);
        }
        public void OnScroll(PointerEventData e)
        {
            if(dragging)return;
            if(view!=null)view.Move(0,0,-.08f*Mathf.Sign(e.scrollDelta.y),Vector2.zero);
            else
            {
                var old=Image.uvRect;var uv=UV(e);
                float scale=Mathf.Clamp((e.scrollDelta.y>0?1.25f:.8f)*currentScale,1,8);
                Frame(Rect.NormalizedToPoint(old,uv)-(uv-Vector2.one*.5f)*old.size*(currentScale/scale),scale);
            }
            RefreshMarks();
        }
        internal Vector2 Project(P p)
        {
            Vector2 uv=new((p.x+.5f)/width,1-(p.y+.5f)/height);
            if(view==null)return (uv-Image.uvRect.min)/Image.uvRect.size;
            var origin=view.MapPointAt(Vector2.zero);
            var u=view.MapPointAt(Vector2.right)-origin;
            var v=view.MapPointAt(Vector2.up)-origin;
            var d=uv-origin;float det=u.x*v.y-u.y*v.x;
            return new Vector2((d.x*v.y-d.y*v.x)/det,(d.y*u.x-d.x*u.y)/det);
        }
    }

    internal sealed class OzEditMarks : MaskableGraphic
    {
        internal bool overview;
        internal OzEditPointer pointer;
        internal HashSet<P> selection;
        internal List<P>[] routes;
        int revision=-1;
        void LateUpdate()
        {
            if(pointer&&pointer.view!=null&&revision!=pointer.view.ViewRevision)
            {revision=pointer.view.ViewRevision;SetVerticesDirty();}
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(!pointer)return;
            var r=rectTransform.rect;
            void Quad(Vector2 a,Vector2 b,Color tint)
            {
                int index=mesh.currentVertCount;
                if(index>=64000)return;
                a=Vector2.Max(r.min,a);b=Vector2.Min(r.max,b);
                if(a.x>=b.x||a.y>=b.y)return;
                mesh.AddVert(a,tint,Vector2.zero);mesh.AddVert(new Vector2(a.x,b.y),tint,Vector2.zero);
                mesh.AddVert(b,tint,Vector2.zero);mesh.AddVert(new Vector2(b.x,a.y),tint,Vector2.zero);
                mesh.AddTriangle(index,index+1,index+2);mesh.AddTriangle(index,index+2,index+3);
            }
            void Dot(P p,Color tint,float size)
            {
                var v=overview?new Vector2((p.x+.5f)/pointer.width,1-(p.y+.5f)/pointer.height):pointer.Project(p);
                if(overview)size=Mathf.Clamp(size*.35f,.85f,2);
                if(v.x<0||v.x>1||v.y<0||v.y>1)return;
                var q=Rect.NormalizedToPoint(r,v);
                Quad(q-Vector2.one*size,q+Vector2.one*size,tint);
            }
            if(pointer.mirror)
            {
                var color=new Color32(213,112,255,230);
                int y=pointer.height/2;
                for(int x=0;x<pointer.width;x++)
                {
                    if(x%4!=3)Dot(new P(x,y),color,2);
                    if(x==pointer.width/2)Dot(new P(x,y),OzUi.Amber,7);
                }
            }
            if(pointer.differences!=null)
                foreach(var tile in pointer.differences)Dot(tile,new Color32(255,66,156,215),4);
            if(selection!=null)foreach(var p in selection)Dot(p,OzUi.Amber,4);
            if(routes!=null)for(int i=0;i<2;i++)foreach(var p in routes[i])Dot(p,i==0?new Color32(255,104,96,255):new Color32(96,196,255,255),3);
            if(pointer.showing)
            {
                if(pointer.blocked&&!overview)
                {
                    var origin=Rect.NormalizedToPoint(r,pointer.cursor);
                    for(int i=-12;i<=12;i++)
                        foreach(int sign in new[]{-1,1})
                        {
                            var q=origin+new Vector2(i,i*sign);
                            Quad(q-Vector2.one*3,q+Vector2.one*3,new Color32(255,64,55,255));
                        }
                }
                else
                {
                    float s=Mathf.Max(2,Vector2.Scale(pointer.Project(P.right)-pointer.Project(P.zero),r.size).magnitude*.48f);
                    foreach(var p in pointer.footprint.allPositionsWithin)
                    {
                        Color tint=pointer.blocked?Color.red:new Color(.22f,1,.65f,.7f);
                        Dot(p,tint,s);
                        if(pointer.mirror)Dot(new P(pointer.width-1-p.x,pointer.height-1-p.y),tint,s);
                    }
                }
            }
            if(pointer.mask!=null)
            {
                var cell=pointer.Project(P.right)-pointer.Project(P.zero);
                float size=Mathf.Max(1.5f,.5f*Vector2.Scale(cell,r.size).magnitude);
                foreach(var tile in pointer.stroke)
                    Dot(tile,pointer.dry?new Color(1,.73f,.25f,.76f):new Color(.14f,.85f,1,.76f),size);
            }
            else if(pointer.dragging&&pointer.segment!=null)
            {
                foreach(var tile in pointer.segment.Cells)
                {
                    Dot(tile,OzUi.Amber,4);
                    if(pointer.displacement!=P.zero)Dot(tile+pointer.displacement,new Color(.35f,1f,.8f,.9f),4);
                }
            }
            else if(pointer.dragging&&pointer.inspect==null&&!overview)
                Quad(Rect.NormalizedToPoint(r,Vector2.Min(pointer.start,pointer.end)),Rect.NormalizedToPoint(r,Vector2.Max(pointer.start,pointer.end)),new Color(1,.74f,.24f,.36f));
        }
    }
}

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
            ("Camera","Use the wheel to zoom, middle drag to pan, and right drag to orbit in 3D. Click the minimap to navigate. Hide tools to enlarge the battlefield. Switch to 2D for a precise selection."),
            ("Balance","Use Balance and the arrow buttons to inspect paths to flags and pickups. Flag cost averages the three nearest flags from each fort in weighted tiles. Army, fort guns and likely pickups have separate estimated values. Warnings begin above 12.5% travel or 10% power difference."),
            ("Save your work","Ctrl Z undoes one gesture. Ctrl Y redoes it. Compare shows the last save. Save updates the selected portfolio map. Save As creates an independent map. Rebuild 3D in Maps Portfolio after changing terrain.")
        };
        static readonly string[][] EditTools = {
            new[]{"Scan area","Select section","Bridge","Move object"},
            new[]{"Move road","Move group","Add rocks","Slow water","Dry ground","Bridge","Move object","Remove","Draw road"},
            new[]{"Place","Move object","Remove","Starting slots","Fort turrets","Owner"}
        };
        static readonly string[] Owners={"neutral","red","blue"};
        OzMapRetouch retouch;
        string editTool,editMessage,editDialog,editTitle,editCamera;
        int editTab,editType,editKind,editTeam,editSlot,lesson;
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
            prepareEditView=true;
            InputSystem.onEvent-=EditorKeyEvent;
            InputSystem.onEvent+=EditorKeyEvent;
            editTab=editType=editKind=editTeam=editSlot=0;
            editTool="Scan area";editTitle=active.title;
            edit3D=editWide=editCompare=editPaths=editMirror=false;
            editNavigation=true;editZoom=1;editCenter=Vector2.one*.5f;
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
        enum EditKey { None, Undo, Redo, Save, SaveAs }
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
            if(!Down(kb.leftCtrlKey)&&!Down(kb.rightCtrlKey))return;
            bool Pressed(UnityEngine.InputSystem.Controls.KeyControl key)=>!key.isPressed&&Down(key);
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
            PortfolioButton(panel,"Whole map",15,245,181,ScanAll);
            PortfolioButton(panel,whole?"Scan again":"Rescan area",202,245,181,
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
                PortfolioButton(panel,(row.Selected?"[x] ":"[ ] ")+row.Kind+"  ("+row.Cells.Length+")",15,y,244,
                    ()=>{row.Selected=!row.Selected;ShowReportSelection();},selectedChoice:row.Selected);
                PortfolioButton(panel,"Locate",266,y,117,()=>{
                    var p=(Vector2)(row.Cells[0]+row.Cells.Last()+P.one)*.5f;
                    editCenter=new Vector2(p.x/retouch.Grid.width,1-p.y/retouch.Grid.height);
                    var span=row.Cells.Last()-row.Cells[0]+P.one;
                    editZoom=Mathf.Clamp(.75f/Mathf.Max((float)span.x/retouch.Grid.width,(float)span.y/retouch.Grid.height),1,8);
                    edit3D=false;DropEditFrame();
                    editMessage=row.Kind+" at "+row.Cells[0]+"   /   "+row.Cells.Length+" tiles";
                });
                y+=52;
            }
            if(pages>1)
            {
                PortfolioButton(panel,"<",15,560,76,()=>reportPage--,enabled:reportPage>0);
                Label(panel,"Page "+(reportPage+1)+" / "+pages,135,572,164,18,OzUi.Ink);
                PortfolioButton(panel,">",308,560,76,()=>reportPage++,enabled:reportPage+1<pages);
            }
            void SelectAll(bool value)
            {
                foreach(var row in rows)row.Selected=value;
                ShowReportSelection();
            }
            PortfolioButton(panel,"Select all",15,616,181,()=>SelectAll(true),enabled:chosen<rows.Length);
            PortfolioButton(panel,"Select none",202,616,181,()=>SelectAll(false),enabled:chosen>0);
            PortfolioButton(panel,"REMOVE "+chosen+" SELECTED  /  "+editCells.Count+" TILES",15,670,369,
                ()=>ApplyEdit(()=>roadReport.Apply(retouch)),true,chosen>0);
            Label(panel,"Drag on the map to scan a new area.",15,732,369,17,OzUi.Ink2);
        }
        void StepEdit(bool redo)
        {
            if(redo ? !retouch.CanRedo : !retouch.CanUndo)return;
            retouch.History(redo);AfterLayoutChange();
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
            editTool=="Starting slots"?OzPortfolioMap.StartingArmyTypes.Prepend("").ToArray():OzMapRetouch.Types[editType];

        void Gesture(P a,P b)
        {
            if(retouch==null||editCompare||editDialog!=""||(edit3D&&editWork!=null))return;
            if(editTool=="Scan area"||editTool=="Select section")
            {
                if(editTool=="Scan area")ScanArea(a,b);
                else ToggleGroup(retouch.Scan(a,b,true));
                PortfolioRefresh();return;
            }
            ApplyEdit(()=>{
                switch(editTool)
                {
                    case "Bridge":
                        if((a-b).sqrMagnitude<9)retouch.Toggle(a);
                        else
                        {
                            var deck=retouch.At(a);
                            if(deck==null||!OzMapRetouch.Bridge(deck))throw new InvalidOperationException("Drag from a bridge.");
                            retouch.Move(a,b,false);
                        }
                        break;
                    case "Move object":case "Move group":case "Remove":retouch.Move(a,b,editTool=="Remove");break;
                    case "Owner":retouch.ChangeOwner(a,Owners[editTeam]);break;
                    case "Draw road":retouch.DrawRoad(a,b);break;
                    case "Move road":retouch.Shift(a,b);break;
                    case "Add rocks":case "Slow water":case "Dry ground":retouch.PatchPair(a,b,editTool,editMirror);break;
                    case "Place":
                        var kind=Choices()[editKind];
                        retouch.PlacePair(b,kind,Owners[editTeam],editMirror);
                        break;
                    default:throw new InvalidOperationException("Use Apply slot on the left.");
                }
            });
        }
        void BuildEditor()
        {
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
            PortfolioButton(root,"PORTFOLIO",52,98,160,EditorBack);
            string caption=map.title.Length>31?map.title.Substring(0,30)+"…":map.title;
            Label(root,(retouch.Dirty?"* ":"")+caption,228,106,441,21,OzUi.Ink);
            PortfolioButton(root,"RENAME",676,98,125,()=>{AskSave(false);editDialog="Rename";},enabled:!editCompare);
            PortfolioButton(root,"UNDO",813,98,100,()=>StepEdit(false),enabled:!editCompare&&retouch.CanUndo);
            PortfolioButton(root,"REDO",921,98,100,()=>StepEdit(true),enabled:!editCompare&&retouch.CanRedo);
            PortfolioButton(root,editCompare?"RESUME":"COMPARE",1030,98,150,()=>{editCompare=!editCompare;ReleaseEditView();},editCompare);
            PortfolioButton(root,"TUTORIAL",1190,98,150,StartLessons);
            PortfolioButton(root,"SAVE",1350,98,125,()=>AskSave(false),enabled:!editCompare);
            PortfolioButton(root,"SAVE AS",1485,98,149,()=>AskSave(true),true,!editCompare);
            PortfolioButton(root,editWide?"SHOW TOOLS":"HIDE TOOLS",1644,98,224,()=>editWide=!editWide);
            bool full=editWide;
            float left=full?52:470,w=1868-left;
            if(!full&&!editCompare)BuildEditTools();
            if(!full&&editCompare)
            {
                var panel=PortfolioPanel("Last saved version",52,162,400,850);
                Hud.Label(panel,"Compare hint","Read only. The camera stays in place so you can compare the same area.",20,OzUi.Ink2).Body(18,76,364);
                PortfolioButton(panel,"RESUME EDITING",16,213,368,EditorBack,true);
            }
            var board=PortfolioMat(root,"Editor viewport",left,162,w,735).rectTransform;
            bool live=edit3D&&editWork==null;
            bool frozen=edit3D&&!live&&lastEditFrame;
            var image=DrawPortfolioImage(board,live?(Texture)editView.Texture:frozen?lastEditFrame:editTexture,0,0,w,735);
            image.raycastTarget=true;
            var input=image.gameObject.AddComponent<OzEditPointer>();
            input.width=grid.width;input.height=grid.height;
            input.view=live?editView:null;input.apply=Gesture;
            input.readOnly=editCompare||(edit3D&&editWork!=null);
            input.roadPreview=editTool=="Move road"?retouch:null;
            input.pan=(v)=>{editCenter=v;};
            input.zoom=(v)=>{editZoom=v;};
            var marks=Hud.Node("Retouch marks",image.transform).gameObject.AddComponent<OzEditMarks>();
            marks.rectTransform.Fill();marks.raycastTarget=false;marks.pointer=input;input.marks=marks;
            if(!live&&!frozen)input.Frame(editCenter,editZoom);
            input.enabled=!frozen;
            if(!editCompare&&!frozen){marks.selection=editCells;marks.routes=editPaths?retouch.Routes:null;}
            if(editNavigation&&!frozen)
            {
                var inset=PortfolioMat(board,"Navigator",w-263,12,250,169).rectTransform;
                var nav=DrawPortfolioImage(inset,editTexture,4,4,242,161);
                nav.raycastTarget=true;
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
            PortfolioButton(root,"2D",left,909,80,()=>{edit3D=false;DropEditFrame();},!edit3D);
            PortfolioButton(root,"3D",left+87,909,80,()=>edit3D=true,edit3D);
            PortfolioButton(root,"MINIMAP",left+174,909,135,()=>editNavigation=!editNavigation,editNavigation);
            PortfolioButton(root,"FIT",left+316,909,80,()=>{if(live)editView.Reset();else input.Frame(Vector2.one*.5f,1);});
            PortfolioButton(root,"BALANCE",left+403,909,142,()=>editPaths=!editPaths,editPaths,!editCompare);
            for(int i=0;i<2;i++)
            {
                int offset=i==0?-1:1;
                PortfolioButton(root,i==0?"<":">",left+553+i*65,909,58,()=>{
                    retouch.Focus+=offset;retouch.Analyze();editPaths=true;
                },enabled:!editCompare);
            }
            Label(root,edit3D&&editWork!=null?"Building 3D preview...":editCompare?"LAST SAVED VERSION":editMessage,left+694,919,w-700,19,OzUi.Amber);
            Label(root,editCompare?"":retouch.Access+"    |    "+retouch.Report,left,979,w,18,retouch.Warning?OzUi.Amber:OzUi.Ink2);
            if(editDialog!="")EditModal();
        }

        void BuildEditTools()
        {
            var panel=PortfolioPanel(editTab==0?"Quick fixes":editTab==1?"Terrain":"Forces and resources",52,162,400,850);
            for(int i=0;i<3;i++)
            {
                int tab=i;
                PortfolioButton(panel,new[]{"FIX","TERRAIN","PLACE"}[i],15+i*125,61,119,()=>{
                    editTab=tab;editTool=EditTools[tab][0];editType=editTeam=0;ClearRoads();editKind=0;
                    editMessage="";
                    if(tab==0)ShowReportSelection();
                },editTab==tab);
            }
            var options=EditTools[editTab];
            for(int i=0;i<options.Length;i++)
            {
                string name=options[i];
                PortfolioButton(panel,name,15+i%2*187,129+i/2*57,181,()=>{
                    editTool=name;ClearRoads();editKind=0;editMessage="";
                    if(name=="Scan area")ShowReportSelection();
                    if(name=="Place"){editType=0;editTeam=0;}
                    if(name=="Starting slots"||name=="Fort turrets")editTeam=1;
                },selectedChoice:editTool==name);
            }
            string hint=editTool switch{
                "Scan area"=>"Drag a box to find stubs and double roads. Only highlighted tiles will be removed.",
                "Select section"=>"Click one or more straight sections. Click again to deselect. Intersections stay in place.",
                "Bridge"=>"Click to destroy or restore. Drag sideways to a matching span. Check crane access.",
                "Draw road"=>"Drag from start to finish. The road is two tiles wide with a square turn.",
                "Move road"=>"Drag a straight section sideways. Connections use square corners.",
                "Add rocks"=>"Draw a box. Rocks adapt to water, roads and occupied tiles.",
                "Slow water"=>"Draw shallow water on unused ground. Vehicles cannot cross it.",
                "Dry ground"=>"Draw a box to drain shallow water.",
                "Remove"=>"Click an object to remove it. Clicking a rock removes the connected group.",
                _=>"Drag an object or connected rock group. Keep forts and flags in their territory."
            };
            if(editTool is "Add rocks" or "Slow water" or "Dry ground")
                PortfolioButton(panel,"MIRROR BOTH SIDES",15,393,369,()=>editMirror=!editMirror,editMirror);
            if(editTool=="Owner")
            {
                for(int i=0;i<Owners.Length;i++)
                {
                    int team=i;
                    PortfolioButton(panel,Owners[i].ToUpperInvariant(),15+i*125,320,119,()=>editTeam=team,editTeam==team);
                }
                hint="Choose an owner, then click a cannon, vehicle or squad. Fort guns use Fort turrets.";
            }
            if(editTool=="Scan area")BuildRoadReport(panel);
            if(editTool=="Select section")
            {
                PortfolioButton(panel,"REMOVE SELECTED ("+editCells.Count+")",15,335,369,
                    ()=>ApplyEdit(()=>retouch.Clear(editCells)),true,editCells.Count!=0);
                PortfolioButton(panel,"CLEAR SELECTION",15,396,369,()=>{ClearRoads();editMessage="";});
            }
            if(editTool is "Place" or "Starting slots" or "Fort turrets")
            {
                bool slots=editTool!="Place";
                if(!slots)
                {
                    string[] groups={"Supplies / decor","Cannons","Vehicles","Robots","Buildings"};
                    PortfolioButton(panel,groups[editType]+"   >",15,320,369,()=>{
                        editType=(editType+1)%groups.Length;editKind=0;editTeam=0;
                    });
                }
                else for(int i=0;i<4;i++)
                {
                    int slot=i;
                    PortfolioButton(panel,"Slot "+(i+1),15+i*94,320,87,()=>editSlot=slot,editSlot==slot);
                }
                var choices=Choices();
                var choice=choices[editKind];
                PortfolioButton(panel,"<",15,383,51,()=>editKind=(editKind+choices.Length-1)%choices.Length);
                Label(panel,choice==""?"Empty":choice.Replace('_',' '),78,395,247,19,OzUi.Ink);
                PortfolioButton(panel,">",332,383,52,()=>editKind=(editKind+1)%choices.Length);
                for(int i=0;i<3;i++)
                {
                    int team=i;
                    PortfolioButton(panel,Owners[i].ToUpperInvariant(),15+i*125,446,119,()=>editTeam=team,
                        editTeam==team,slots?team!=0:team==0||editType is 1 or 2 or 3);
                }
                PortfolioButton(panel,"MIRROR BOTH SIDES",15,507,369,()=>editMirror=!editMirror,editMirror);
                if(slots)
                {
                    bool gun=editTool=="Fort turrets";
                    var current=gun?retouch.Map.FortTurretChoices(editTeam==2):retouch.Map.StartingVehicleChoices(editTeam==2);
                    string item=current.ElementAtOrDefault(editSlot);
                    Label(panel,"Slot "+(editSlot+1)+" now holds "+(string.IsNullOrEmpty(item)?"nothing":item.Replace('_',' ')),
                        15,574,367,18,OzUi.Ink2);
                    PortfolioButton(panel,(choice==""?"CLEAR ":"SET ")+(editMirror?"BOTH":Owners[editTeam].ToUpperInvariant())+"  /  SLOT "+(editSlot+1),15,614,369,()=>ApplyEdit(()=>{
                        retouch.Slot(gun,editTeam==2,editSlot,choice);
                        if(editMirror)retouch.Slot(gun,editTeam!=2,editSlot,choice);
                    }),true);
                }
                hint=slots?"Custom slots replace original deployment. Empty clears the selected slot.":"Click to place. Neutral equipment is unclaimed. Team units start deployed.";
            }
            if(editTool!="Scan area")Hud.Label(panel,"Tool hint",hint,18,OzUi.Ink2).Body(18,editTab==2?682:486,362);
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
                PortfolioButton(panel,"SKIP",35,302,176,FinishLessons);
                PortfolioButton(panel,"PREVIOUS",553,302,189,()=>lesson--,enabled:lesson>0);
                PortfolioButton(panel,lesson+1==Lessons.Length?"FINISH":"NEXT",758,302,200,()=>{
                    if(lesson+1==Lessons.Length)FinishLessons();else lesson++;
                },true);
                return;
            }
            PortfolioButton(panel,"CANCEL",508,302,200,()=>editDialog="");
            if(editDialog=="Discard changes?")
            {
                Label(panel,"Leave without saving this draft?",33,104,930,24,OzUi.Ink);
                PortfolioButton(panel,"DISCARD",727,302,231,EndEdit);
                return;
            }
            Label(panel,editDialog=="Rename"?"Rename the draft. Save to keep the new name.":editDialog=="Save"?"Update this portfolio entry. Save As keeps both versions.":"Create a new portfolio entry.",33,78,930,21,OzUi.Ink);
            Input(panel,"",33,139,928,editTitle,v=>editTitle=v,48);
            Label(panel,editMessage,33,230,930,18,OzUi.Amber);
            PortfolioButton(panel,editDialog.ToUpperInvariant(),727,302,231,SaveEdit,true);
        }
    }

    internal sealed class OzEditPointer : MonoBehaviour, IPointerDownHandler,IPointerUpHandler,IDragHandler,IScrollHandler
    {
        internal Action<P,P> apply;
        internal Action<Vector2> pan;
        internal Action<float> zoom;
        internal OzPortfolioKit.Preview view;
        internal OzEditMarks marks;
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
            pan(center);zoom(scale);marks.SetVerticesDirty();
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
            segment=dragging?roadPreview?.Section(Tile(start)):null;
            displacement=P.zero;
            marks.SetVerticesDirty();
        }
        public void OnDrag(PointerEventData e)
        {
            if(dragging&&e.button!=PointerEventData.InputButton.Left)return;
            var pos=UV(e);
            if(dragging)
            {
                end=pos;
                if(segment!=null)
                {
                    var delta=Tile(end)-Tile(start);
                    displacement=segment.Across.x!=0?new P(delta.x,0):new P(0,delta.y);
                }
                marks.SetVerticesDirty();return;
            }
            if(e.button==PointerEventData.InputButton.Right&&view!=null)
                view.Move(e.delta.x*.22f,-e.delta.y*.18f,0,Vector2.zero);
            else if(view!=null)
                view.CenterOn(view.MapPointAt(Vector2.one*.5f)+view.MapPointAt(end)-view.MapPointAt(pos));
            else Frame(Image.uvRect.center+(end-pos)*Image.uvRect.size,currentScale);
            end=pos;marks.SetVerticesDirty();
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(!dragging||e.button!=PointerEventData.InputButton.Left)return;
            dragging=false;
            if(!RectTransformUtility.RectangleContainsScreenPoint(Image.rectTransform,e.position,e.pressEventCamera)){marks.SetVerticesDirty();return;}marks.SetVerticesDirty();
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
            marks.SetVerticesDirty();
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
                var v=pointer.Project(p);
                if(v.x<0||v.x>1||v.y<0||v.y>1)return;
                var q=Rect.NormalizedToPoint(r,v);
                Quad(q-Vector2.one*size,q+Vector2.one*size,tint);
            }
            if(selection!=null)foreach(var p in selection)Dot(p,OzUi.Amber,4);
            if(routes!=null)for(int i=0;i<2;i++)foreach(var p in routes[i])Dot(p,i==0?new Color32(255,104,96,255):new Color32(96,196,255,255),3);
            if(pointer.dragging&&pointer.segment!=null)
            {
                foreach(var tile in pointer.segment.Cells)
                {
                    Dot(tile,OzUi.Amber,4);
                    if(pointer.displacement!=P.zero)Dot(tile+pointer.displacement,new Color(.35f,1f,.8f,.9f),4);
                }
            }
            else if(pointer.dragging)
                Quad(Rect.NormalizedToPoint(r,Vector2.Min(pointer.start,pointer.end)),Rect.NormalizedToPoint(r,Vector2.Max(pointer.start,pointer.end)),new Color(1,.74f,.24f,.36f));
        }
    }
}

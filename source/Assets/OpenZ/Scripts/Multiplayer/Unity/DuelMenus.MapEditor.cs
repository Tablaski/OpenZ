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
        static readonly (string title,string message,int tab,string target)[] Lessons =
        {
            ("Start with the scan","Drag a box or scan the whole map. Locate previews a fix. Use Fix for one issue or apply the checked rows together. Scan report brings you back here.",0,"Properties"),
            ("Keep both sides in sync","Mirror starts on. Edit the upper half to repeat the change across the centre and swap teams. A scan also checks the opposite box. Turn Mirror off for one side only.",-1,"Mirror"),
            ("Reroute a road","Drag a straight section sideways. Its ends stay connected at right angles. Press E and click a highlighted stretch to erase it. Ctrl Z undoes the last gesture.",1,"Properties/Tools"),
            ("Paint a rock formation","Drag on open ground. Scroll over Width or Height to resize the brush. E erases, W picks connected rocks, and Move group moves a whole formation.",3,"Properties"),
            ("Shape the terrain","Pick a surface for this planet and paint its outline. Edges follow your stroke. E restores dry land. Undo reverses the whole stroke.",5,"Properties"),
            ("Manage crossings","Click a bridge to break or restore it. Drag along the bank to move it. Span builds or extends a crossing. Scan for missing repair cranes.",6,"Properties/Tools/Bridge"),
            ("Adjust territories","Drag a divider to move it and its opposite. Rebuild grid replaces the boundaries and redistributes flags. Undo restores the previous grid.",4,"Properties"),
            ("Place starting forces","Pick an owner, then drag a vehicle onto clear land. A red cross means the drop is blocked. Use Starting slots for team loadouts and Forts for turrets.",11,"Properties"),
            ("Add scenery","Drag a box to dress open ground with local scenery. Use Density to control how much appears. Pick Biome mix or one resource.",13,"Properties"),
            ("Place individual details","Pick a sample, then click or drag on open ground. Move detail lets you drag a painted object by its base. E lifts painted details.",15,"Properties"),
            ("Navigate the map","Click or drag on this miniature to move around. Use the wheel to zoom. Pan and Orbit change the view. Fit shows the whole map again.",-1,"Editor viewport/Navigator"),
            ("Check the opening","Balance shows travel routes. Use the arrows to compare objectives. Locate advice marks a suggested change on the full map. You decide whether to make it.",-1,"BALANCE"),
            ("Keep the original","Save As creates a separate map. Save updates the current one. Compare shows the last save. Reset discards unsaved work and history after confirmation.",-1,"SAVE AS")
        };
        static readonly string[] Categories={"Quick fixes","Roads","Robots","Rocks","Territories",
            "Water","Bridges","Forts","Flags","Buildings","Cannons","Vehicles","Supplies","Decor","Forest","Tiles"};
        string Category=>Categories[editTab];
        string SurfaceName=>retouch.Grid.planet switch
        {
            "volcanic"=>"lava","jungle"=>"marsh","arctic"=>"water and ice",_=>"water"
        };
        string SurfaceTip=>retouch.Grid.planet switch
        {
            "volcanic"=>"B   Paint hot lava or crust. Select a flow to move, rotate or grow it.",
            "jungle"=>"B   Paint marsh, draw a ravine or fill a ravine.",
            "arctic"=>"B   Paint shallow water or fresh ice. Thaw ice back into water.",
            _=>"B   Paint shallow water. Shorelines follow your stroke."
        };
        bool Painting=>editTab is 3 or 5 or 14 or 15;
        int tileCode,areaCode,density;
        bool Freehand=>editTool is "Slow water" or "Rocks" or "Eraser" or "Forest" or "Thin forest" or "Tile" or "Lift detail" or "Ice" or "Thaw" or "Crust" or "Hot lava" or "Clear lava";
        bool brokenSpan;
        static readonly string[][] EditTools = {
            new[]{"Scan area","Select section"},
            new[]{"Move road","Draw road","Erase road","Select section","Scan area"},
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
            new[]{"Dress area","Clear area","Place","Move object","Remove"},
            new[]{"Forest","Thin forest"},
            new[]{"Tile","Lift detail","Move detail"}
        };
        static readonly string[] CategoryTips={
            "Find road defects, missing cranes, misplaced cannons and balance advice.",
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
            "Decorate a rectangle with biome scenery, adjust density or manage huts.",
            "Paint Jungle vegetation. Existing roads, riverbanks and buildings guide the canopy.",
            "Choose a local resource as a brush and paint individual tiles."
        };

        static readonly string[] Owners={"neutral","red","blue"};
        OzMapRetouch retouch;
        string editTool,editMessage,editDialog,editTitle;
        int editTab,editType,editKind,editTeam,editSlot,lesson;
        bool showDifferences;
        enum CameraTool { Edit, Pan, Orbit }
        CameraTool cameraTool;
        bool editWide,editCompare,editPaths,editMirror,previewFailed,linkedBrush;
        float heading,elevation;
        int previewFrames,settling;
        double previewStarted;
        OzPortfolioKit.Preview editView;
        OzConversionTerrainV2.AshCache editorAsh;
        IEnumerator editWork;
        readonly HashSet<P> editCells=new();
        readonly List<OzMapRetouch.Suggestion> repairMarks=new();
        OzMapRetouch.RoadReport roadReport;
        int reportPage;
        float editZoom=1;
        Vector2 editCenter=Vector2.one*.5f;

        OzPortfolioMap[] editorFiles;
        string editorFilePath;

        void BackFromEmptyEditor()
        {
            portfolioStatus = "";
            if (editorFiles == null && editorFilePath == null) ShowPortfolio();
            editorFiles = null;
            editorFilePath = null;
            PortfolioRefresh();
        }

        void ReadEditorFile(string path)
        {
            var maps = OzPortfolioLibrary.ReadDrafts(path);
            editorFilePath = null;
            portfolioStatus = "";
            if (maps.Length == 1) EditGameMap(maps[0]);
            else editorFiles = maps;
        }

        void PickEditorFile()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var paths = WindowsImportPicker.Open("Import map file", "Portfolio maps (*.ozmap, *.json)\0*.ozmap;*.json\0");
            if (paths.Length > 0) ReadEditorFile(paths[0]);
#else
            editorFilePath = "";
#endif
        }

        void BuildEmptyEditor()
        {
            Sheet(root,"Retouch workspace",0,0,1920,1080,StudioBase);
            Sheet(root,"Command bar",0,0,1920,68,StudioPanel);
            PortfolioButton(root,"PORTFOLIO",12,11,150,BackFromEmptyEditor,highlight:true);
            Label(root,"OpenZ-VK",190,20,145,24,OzForkOptions.Brand);
            Label(root,"MAP EDITOR",342,20,320,24,StudioText);
            var tools=Sheet(root,"Map source",12,78,450,990,StudioPanel);
            Label(tools,"Open a map",24,28,400,26,StudioText);
            Hud.Label(tools,"Instructions","Import a portfolio file or select a game map. Use Save As to keep your edited copy.",19,OzUi.Ink2).Body(24,78,400);
            PortfolioButton(tools,"IMPORT MAP FILE",24,195,402,PickEditorFile);
            PortfolioButton(tools,"SELECT MAP",24,255,402,OpenGameMapGallery,highlight:true);
            Hud.Label(tools,"File types","Supported files: .ozmap and portfolio .json",16,OzUi.Muted).Body(24,325,400);
            Hud.Label(tools,"Import status",portfolioStatus,18,OzUi.Amber).Body(24,385,400);
            Sheet(root,"Editor viewport",474,78,1434,990,new Color32(12,15,20,255));
            if (portfolioReferenceGallery) DrawOnlineGallery(editingGameMap:true);
            else if (editorFiles != null)
            {
                var panel=PortfolioPanel("Choose a map from this package",260,152,1400,776,true);
                Label(panel,"Open one map as a draft. The package stays unchanged.",24,65,1320,19,OzUi.Ink2);
                for(int i=0;i<editorFiles.Length;i++)
                {
                    var map=editorFiles[i];
                    PortfolioButton(panel,(i+1)+"   "+map.title.ToUpperInvariant(),24+i%2*682,110+i/2*56,670,()=>EditGameMap(map));
                }
                PortfolioButton(panel,"CANCEL",1156,704,220,BackFromEmptyEditor);
            }
            else if (editorFilePath != null)
            {
                var panel=PortfolioPanel("Enter a portfolio map file path",410,360,1100,360,true);
                Input(panel,"File path",30,85,1040,editorFilePath,text=>editorFilePath=text,400);
                Label(panel,portfolioStatus,30,165,1040,18,OzUi.Amber);
                PortfolioButton(panel,"CANCEL",550,265,215,BackFromEmptyEditor);
                PortfolioButton(panel,"OPEN DRAFT",780,265,290,()=>ReadEditorFile(editorFilePath.Trim()),true);
            }
        }

        void OpenGameMapGallery()
        {
            OpenPortfolioReferenceGallery();
            portfolioReferenceSaved = false;
            onlineOfficial = true;
            onlineProposedMap = null;
            if (retouch != null) editDialog = "Select map";
        }

        void EditGameMap(OzPortfolioMap draft) => PortfolioAction(() =>
        {
            ClosePortfolioReferenceGallery();
            if (retouch != null) EndEdit();
            if (portfolioPage == PortfolioPage.Editor) OpenPortfolioPage(PortfolioPage.Library);
            BeginEdit(draft);
            portfolioStatus = "";
        });

        bool NeedsSaveAs => string.IsNullOrEmpty(retouch.Map.id);

        void BeginEdit(OzPortfolioMap active)
        {
            retouch=new OzMapRetouch(active);
            brokenSpan=false;tileCode=retouch.Palette[0].Code;areaCode=0;density=12;
            terrainPick.Clear();multiple=false;brushWidth=brushHeight=3;
            cameraTool=CameraTool.Edit;heading=0;elevation=60;previewFailed=false;linkedBrush=true;
            InputSystem.onEvent-=EditorKeyEvent;
            InputSystem.onEvent+=EditorKeyEvent;
            if(Application.isPlaying&&!windowKeys)
            {
                windowKeys=gameObject.AddComponent<RetouchWindowKeys>();
                windowKeys.dispatch=WindowShortcut;
            }
            editTab=editType=editKind=editTeam=editSlot=0;
            editTool="Scan area";editTitle=active.title;
            editWide=editCompare=editPaths=false;
            editMirror=true;
            showDifferences=false;editZoom=1;editCenter=Vector2.one*.5f;
            editMessage=editDialog="";
            ScanAll();
            lessonPending=PlayerPrefs.GetInt(TutorialSeen,0)==0;
        }
        bool lessonPending;
        void StartLessons(){lessonPending=true;PortfolioRefresh();}
        void FinishLessons()
        {
            PlayerPrefs.SetInt(TutorialSeen,1);PlayerPrefs.Save();editDialog="";
        }
        RenderTexture lastEditFrame;
        ZMapData renderedGrid;
        double resumeRenderAt;
        void DropEditFrame()
        {
            if(lastEditFrame)RenderTexture.ReleaseTemporary(lastEditFrame);
            lastEditFrame=null;renderedGrid=null;
        }
        int redrawFrames;
        double redrawStarted;
        void RefreshEditView()
        {
            redrawStarted=Time.realtimeSinceStartupAsDouble;
            if(editView!=null&&editWork==null&&editView.TryRedrawDetails(PortfolioMinimapGrid(retouch.Map)))
            {
                redrawFrames=2;return;
            }
            if(editView!=null&&editWork==null&&editView.Texture)
            {
                DropEditFrame();
                lastEditFrame=RenderTexture.GetTemporary(editView.Texture.descriptor);
                var previous=RenderTexture.active;
                try{Graphics.Blit(editView.Texture,lastEditFrame);}
                finally{RenderTexture.active=previous;}
                renderedGrid=editView.Grid;
            }
            ReleaseEditView();
            resumeRenderAt=Time.realtimeSinceStartupAsDouble+.3;
        }
        void ReleaseEditView()
        {
            redrawFrames=0;
            (editWork as IDisposable)?.Dispose();editWork=null;
            if(editView!=null)
            {
                editView.Dispose();editView=null;
            }
            previewFailed=false;
        }
        void EndEdit()
        {
            advice=null;advisedMap=null;StopEditorKeys();DropEditFrame();ReleaseEditView();roadReport=null;retouch=null;ClearRoads();editDialog="";
            PortfolioRefresh();
        }
        void EditorBack()
        {
            if(editDialog=="Select map")ClosePortfolioReferenceGallery();
            else if(editDialog=="Tutorial")FinishLessons();
            else if(editDialog!="")editDialog="";
            else if(editCompare){editCompare=false;ReleaseEditView();}
            else if(retouch.Dirty)editDialog="Discard changes?";
            else EndEdit();
            PortfolioRefresh();
        }
        enum EditKey { None, Undo, Redo, Save, SaveAs, Water, Stone, Eraser, Box, Wand, Rotate, Grow, Erase, Smaller, Larger }
        EditKey pendingKey;
        readonly Dictionary<int,RenderTexture> resourceIcons=new();
        void StopEditorKeys()
        {
            foreach(var icon in resourceIcons.Values)if(icon)RenderTexture.ReleaseTemporary(icon);
            resourceIcons.Clear();editorAsh=null;
            if(windowKeys){windowKeys.enabled=false;Destroy(windowKeys);windowKeys=null;}
            inputFrame=-1;
            InputSystem.onEvent-=EditorKeyEvent;
            pendingKey=EditKey.None;
        }
        void EditorKeyEvent(InputEventPtr evt,InputDevice device)
        {
            if(retouch==null||editDialog!=""||editCompare||
                (!evt.IsA<StateEvent>()&&!evt.IsA<DeltaStateEvent>()))return;
            // uGUI can dispatch both press and release at the last cursor position in
            // an input update. Remember the actual start before that position is lost.
            if(device is Mouse mouse)
            {
                if(activePointer&&!mouse.leftButton.isPressed&&mouse.leftButton.ReadValueFromEvent(evt,out float down)&&down>0)
                {
                    if(!mouse.position.ReadValueFromEvent(evt,out var position))position=mouse.position.ReadValue();
                    activePointer.RecordPress(position);
                    if(editTool=="Place"&&root)
                        foreach(var card in root.GetComponentsInChildren<OzDragItem>())
                            if(RectTransformUtility.RectangleContainsScreenPoint((RectTransform)card.transform,position))
                            {
                                card.select();
                                break;
                            }
                }
                return;
            }
            if(device is not Keyboard kb)return;
            bool Down(UnityEngine.InputSystem.Controls.KeyControl key)=>
                key.ReadValueFromEvent(evt,out float value)?value>0:key.isPressed;
            bool Pressed(UnityEngine.InputSystem.Controls.KeyControl key)=>!key.isPressed&&Down(key);
            if(Down(kb.leftAltKey)||Down(kb.rightAltKey))return;
            bool ctrl=Down(kb.leftCtrlKey)||Down(kb.rightCtrlKey);
            bool shift=Down(kb.leftShiftKey)||Down(kb.rightShiftKey);
            foreach(var binding in ShortcutKeys)
            {
                var physical=kb[binding.key];
                if(!Pressed(binding.letter==null?physical:kb.FindKeyOnCurrentKeyboardLayout(binding.letter)??physical))continue;
                var action=Shortcut(binding.code,ctrl,shift);
                if(action==EditKey.None)continue;
                inputFrame=Time.frameCount;
                pendingKey=action;
                break;
            }
        }
        static readonly (string letter,Key key,KeyCode code)[] ShortcutKeys={
            ("z",Key.Z,KeyCode.Z),("y",Key.Y,KeyCode.Y),("s",Key.S,KeyCode.S),
            ("b",Key.B,KeyCode.B),("k",Key.K,KeyCode.K),("e",Key.E,KeyCode.E),
            ("m",Key.M,KeyCode.M),("w",Key.W,KeyCode.W),("r",Key.R,KeyCode.R),
            ("g",Key.G,KeyCode.G),(null,Key.Delete,KeyCode.Delete),
            (null,Key.LeftBracket,KeyCode.LeftBracket),(null,Key.RightBracket,KeyCode.RightBracket)
        };
        EditKey Shortcut(KeyCode code,bool ctrl,bool shift)
        {
            if(!ctrl&&(code is KeyCode.M or KeyCode.W)&&(editTab is 14 or 15))return EditKey.None;
            if(!ctrl&&(code is KeyCode.G or KeyCode.R or KeyCode.Delete)&&editTool is not ("Box" or "Wand"))return EditKey.None;
            if(ctrl)return code switch
            {
                KeyCode.Z=>shift?EditKey.Redo:EditKey.Undo,KeyCode.Y=>EditKey.Redo,
                KeyCode.S=>shift?EditKey.SaveAs:EditKey.Save,_=>EditKey.None
            };
            return code switch
            {
                KeyCode.B=>EditKey.Water,KeyCode.K=>EditKey.Stone,KeyCode.E=>EditKey.Eraser,
                KeyCode.M=>EditKey.Box,KeyCode.W=>EditKey.Wand,
                KeyCode.R when Painting=>EditKey.Rotate,KeyCode.G when Painting=>EditKey.Grow,
                KeyCode.Delete when Painting=>EditKey.Erase,
                KeyCode.LeftBracket when Painting=>EditKey.Smaller,
                KeyCode.RightBracket when Painting=>EditKey.Larger,_=>EditKey.None
            };
        }
        RetouchWindowKeys windowKeys;
        int inputFrame=-1;
        bool WindowShortcut(KeyCode code,bool ctrl,bool shift)
        {
            if(retouch==null||page!=Page.Portfolio)return false;
            if(code==KeyCode.Escape)
            {
                if(Keyboard.current?.escapeKey.wasPressedThisFrame!=true)EditorBack();
                return true;
            }
            if(editDialog!=""||editCompare)return false;
            var action=Shortcut(code,ctrl,shift);
            if(action==EditKey.None)return false;
            // Windows can deliver a window key message without a raw input event.
            // When both arrive, Update has already handled the Input System event.
            if(inputFrame!=Time.frameCount)pendingKey=action;
            return true;
        }
        #if UNITY_EDITOR
        // Use the ordinary menu commands and Build 3D queue on throwaway copies.
        internal static void CheckDiskEdits(OzPortfolioMap source,Action reload)
        {
            if(OzPortfolioLibrary.CheckRoot==null)throw new InvalidOperationException("Missing isolated library");
            var host=new GameObject("Portfolio disk check");
            host.SetActive(false);
            var menu=host.AddComponent<DuelMenus>();
            void Require(bool ok,string context)
            {
                if(!ok)throw new InvalidOperationException(source.title+" / "+context+" / "+menu.editMessage+" / "+menu.portfolioStatus);
            }
            try
            {
                menu.page=Page.Portfolio;
                var before=JsonUtility.ToJson(source);
                OzPortfolioLibrary.Save(source);
                reload();
                var original=OzPortfolioLibrary.Find(source.id);
                Require(original!=null&&original!=source&&JsonUtility.ToJson(original)==before,"cold open");
                menu.BeginEdit(original);
                menu.lessonPending=false;
                if(!menu.roadReport.Remaining.Any(s=>s.Selected))menu.ToggleMirror();
                Require(menu.roadReport.Remaining.Any(s=>s.Selected),"fixture must have a fix");
                menu.ApplyEdit(()=>menu.roadReport.Apply(menu.retouch));
                Require(menu.retouch.CanUndo,"apply suggestions");
                menu.AskSave(true);
                Require(!OzPortfolioLibrary.Entries.Any(m=>string.Equals(m.title,menu.editTitle,StringComparison.OrdinalIgnoreCase)),"unused proposed name");
                Require(VariantTitle("City",new[]{"CITY COPY","City copy 2"})=="City copy 3","numbered copy");
                Require(VariantTitle("City copy",new[]{"CITY COPY"})=="City copy 2","copy of copy");
                Require(VariantTitle("City copy 2",new[]{"City copy","City copy 2"})=="City copy 3","copy of numbered copy");
                Require(VariantTitle(new string('A',48),Array.Empty<string>())==new string('A',43)+" copy","long copy");
                menu.editTitle=original.title;
                menu.SaveEdit();
                Require(menu.editDialog=="Save As"&&menu.retouch.Map.id==source.id,"duplicate name veto");
                var title="Retouch "+original.grid.planet;
                menu.editTitle=title;
                menu.SaveEdit();
                var copy=menu.retouch.Map;
                Require(copy.id!=source.id&&copy.grid.file==copy.id&&copy.title==title&&!copy.Playable&&!menu.retouch.Dirty,"Save As");
                var edited=JsonUtility.ToJson(copy.grid);
                menu.StepEdit(false);
                Require(menu.retouch.Map.id==copy.id&&menu.retouch.Map.grid.file==copy.id&&menu.retouch.CanRedo,"undo after Save As");
                menu.AskSave(false);
                menu.SaveEdit();
                Require(!menu.retouch.Dirty&&menu.editDialog==""&&menu.retouch.CanRedo,"save undone variant");
                reload();
                Require(JsonUtility.ToJson(OzPortfolioLibrary.Find(source.id))==before&&
                    OzPortfolioLibrary.Find(copy.id)?.title==title,"save after undo must write only the variant");
                menu.StepEdit(true);
                Require(JsonUtility.ToJson(menu.retouch.Grid)==edited,"redo after Save As");
                menu.editDialog="Rename";
                menu.editTitle=title+" revised";
                menu.SaveEdit();
                Require(menu.retouch.Dirty&&menu.retouch.Map.title==title+" revised","rename draft");
                menu.AskSave(false);
                menu.SaveEdit();
                Require(!menu.retouch.Dirty&&menu.editDialog=="","Save");
                menu.EndEdit();
                reload();
                Require(JsonUtility.ToJson(OzPortfolioLibrary.Find(source.id))==before,"source changed");
                var reopened=OzPortfolioLibrary.Find(copy.id);
                Require(reopened!=null&&reopened.title==title+" revised"&&JsonUtility.ToJson(reopened.grid)==edited,"reopen edited copy");
                var timer=System.Diagnostics.Stopwatch.StartNew();
                menu.portfolioStatus="";
                menu.portfolioBuildQueue.Enqueue(reopened);
                var build=menu.BuildPortfolioMaps();
                try{while(build.MoveNext()){}}
                finally{(build as IDisposable)?.Dispose();}
                Require(reopened.Playable&&string.IsNullOrEmpty(menu.portfolioStatus),"Build 3D");
                reload();
                var built=OzPortfolioLibrary.Find(copy.id);
                Require(built!=null&&built.Playable&&JsonUtility.ToJson(built.grid)==edited,"cold open built copy");
                var preview=OzPortfolioLibrary.LoadPreview(copy.id);
                try
                {
                    Require(preview&&preview.width>0&&preview.height>0,"stored poster");
                    menu.BeginEdit(built);
                    menu.retouch.ValidateSave();
                    Require(!menu.retouch.Dirty&&!menu.retouch.CanUndo&&!menu.retouch.CanRedo,"clean reopen");
                    Debug.Log($"[Retouch disk] {source.grid.planet} {source.id} to {copy.id}, {built.grid.width}x{built.grid.height}, {preview.width}x{preview.height} poster, build and reopen {timer.ElapsedMilliseconds}ms");
                }
                finally{if(preview)DestroyImmediate(preview);}
            }
            finally
            {
                if(menu.retouch!=null)menu.EndEdit();
                DestroyImmediate(host);
            }
        }

        internal static void CheckGuidance(OzPortfolioMap source)
        {
            var host=new GameObject("Editor guidance check");
            host.SetActive(false);
            var menu=host.AddComponent<DuelMenus>();
            var panel=new GameObject("Guidance",typeof(RectTransform)).GetComponent<RectTransform>();
            panel.sizeDelta=new Vector2(1920,1080);
            panel.position=panel.sizeDelta*.5f;
            panel.gameObject.layer=5;
            var canvas=panel.gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            var cameraObject=new GameObject("Guidance capture",typeof(Camera));
            var camera=cameraObject.GetComponent<Camera>();
            camera.enabled=false;
            camera.orthographic=true;
            camera.orthographicSize=540;
            camera.aspect=1920f/1080;
            camera.transform.position=panel.position+Vector3.back*100;
            camera.cullingMask=1<<5;
            camera.clearFlags=CameraClearFlags.SolidColor;
            canvas.worldCamera=camera;
            void Capture(string name)
            {
                var directory=Environment.GetCommandLineArgs().SkipWhile(arg=>arg!="-retouchCaptures").Skip(1).FirstOrDefault();
                if(string.IsNullOrEmpty(directory))return;
                System.IO.Directory.CreateDirectory(directory);
                var target=RenderTexture.GetTemporary(1920,1080,24);
                var old=RenderTexture.active;
                var frame=new Texture2D(1920,1080,TextureFormat.RGB24,false);
                try
                {
                    camera.targetTexture=target;
                    Canvas.ForceUpdateCanvases();
                    var request=new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=target};
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,request);
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,1920,1080),0,0);
                    frame.Apply();
                    if(frame.GetPixel(6,6)==frame.GetPixel(960,540)&&frame.GetPixel(6,6)==frame.GetPixel(230,800))
                        throw new InvalidOperationException("Empty guidance capture "+name+" "+panel.position+" "+panel.rect);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory,name+".jpg"),frame.EncodeToJPG(93));
                }
                finally
                {
                    camera.targetTexture=null;
                    RenderTexture.active=old;
                    RenderTexture.ReleaseTemporary(target);
                    DestroyImmediate(frame);
                }
            }
            try
            {
                menu.page=Page.Portfolio;
                menu.root=panel;
                menu.BeginEdit(source);
                menu.StartLessons();
                menu.BuildEditor();
                menu.TickEdit();
                Debug.Log($"[Retouch tutorial] initial dialog '{menu.editDialog}' work={menu.editWork!=null} frames={menu.previewFrames} pointer={menu.activePointer!=null}");
                if(menu.editDialog!=""||menu.previewFrames==0)throw new InvalidOperationException("Tutorial blocked the initial preview");
                void Rebuild()
                {
                    while(panel.childCount>0)
                    {
                        var child=panel.GetChild(0).gameObject;
                        child.SetActive(false);
                        DestroyImmediate(child);
                    }
                    menu.BuildEditor();
                }
                while(menu.editWork!=null)menu.TickEdit();
                if(menu.previewFailed||!menu.editView.Texture||menu.editView.ViewRevision==0)
                    throw new InvalidOperationException("Missing terrain before the tutorial: "+menu.editMessage);
                menu.editWide=true;
                menu.ChangeTab(1);
                menu.editTool="Draw road";
                for(int i=0;i<Lessons.Length;i++)
                {
                    Rebuild();
                    if(menu.editDialog!="Tutorial"||menu.lesson!=i||!menu.activePointer||!menu.activePointer.readOnly)
                        throw new InvalidOperationException("Missing or interactive tutorial "+i);
                    var focus=(RectTransform)panel.Find("Tour focus");
                    var card=(RectTransform)panel.Find("Tour card");
                    Rect Frame(RectTransform rt)=>new(rt.anchoredPosition.x,-rt.anchoredPosition.y,rt.rect.width,rt.rect.height);
                    var path=Lessons[i].target=="Mirror"?"MIRROR ON":Lessons[i].target;
                    if(!panel.Find(path)||!focus||!card||Frame(focus).Overlaps(Frame(card))||
                        Frame(card).xMax>1920||Frame(card).yMax>1080||Frame(card).x<0||Frame(card).y<0)
                        throw new InvalidOperationException("Tutorial geometry "+path);
                    if(i==0&&(menu.activePointer.marks.selection.Count!=36||menu.editCells.Count!=0||
                        !panel.Find("Properties/Scan whole map")||panel.Find("Properties/Rescan area")))
                        throw new InvalidOperationException("Tour report preview must be independent of drawing tools");
                    Capture($"tour-{i+1:00}");
                    if(i+1<Lessons.Length)card.Find("NEXT").GetComponent<Button>().OnPointerClick(new PointerEventData(null));
                }
                if(menu.editTool!="Draw road"||menu.editTab!=1||!menu.editWide||menu.retouch.CanUndo)
                    throw new InvalidOperationException("Tutorial modified draft or tool");
                Debug.Log($"[Retouch tutorial] {Lessons.Length} highlighted steps, terrain visible, controls protected");
                // Leave the installed player's first-run preference untouched.
                menu.editDialog="";
                menu.StartLessons();
                Rebuild();
                if(menu.lesson!=0||!panel.Find("Tour card/SKIP"))throw new InvalidOperationException("Tutorial replay");
                menu.editDialog="";
                menu.ChangeTab(0);menu.editWide=false;
                menu.showDifferences=true;
                Rebuild();
                void Click(string name)=>panel.GetComponentsInChildren<Button>().First(button=>button.name==name)
                    .OnPointerClick(new PointerEventData(null));
                void ScanDrag(P from,P to,bool quick)
                {
                    var pointer=menu.activePointer;
                    var rect=(RectTransform)pointer.transform;
                    Vector2 Screen(P p)=>rect.TransformPoint(Rect.NormalizedToPoint(rect.rect,pointer.Project(p)));
                    var e=new PointerEventData(null){position=Screen(from),button=PointerEventData.InputButton.Left};
                    pointer.OnPointerDown(e);
                    e.position=Screen(to);
                    if(!quick){pointer.OnDrag(e);Capture("u-drag");}
                    pointer.OnPointerUp(e);
                    if(menu.roadReport.Start!=P.Min(from,to)||menu.roadReport.End!=P.Max(from,to))
                        throw new InvalidOperationException($"Scan landed at {menu.roadReport.Start} to {menu.roadReport.End}");
                }
                // Replay the original single-sided inspection after two wheel notches.
                Click("MIRROR ON");
                menu.showDifferences=false;
                menu.editZoom=1.25f*1.25f;menu.editCenter=new Vector2(.5f,.58f);
                Rebuild();
                ScanDrag(new P(70,23),new P(83,37),true);
                if(menu.roadReport.Total!=1||menu.editCells.Count!=18||menu.roadReport.Remaining.Single().Paired)
                    throw new InvalidOperationException("Zoomed single-sided scan did not isolate the U");
                Rebuild();
                Capture("u-single");
                Click("MIRROR");
                if(menu.editCells.Count!=36)throw new InvalidOperationException("Mirror did not pair the saved area");
                menu.showDifferences=true;
                menu.editZoom=1;menu.editCenter=Vector2.one*.5f;
                Rebuild();
                ScanDrag(new P(83,37),new P(70,23),true);
                if(!menu.roadReport.Remaining.Any(s=>s.Kind=="U spur"))throw new InvalidOperationException("Fast reverse scan");
                Rebuild();
                ScanDrag(new P(70,23),new P(83,37),false);
                var hook=menu.roadReport.Remaining.Single(s=>s.Kind=="U spur");
                if(!hook.Paired||!hook.CanApply||menu.editCells.Count!=36)
                    throw new InvalidOperationException("Differences overlay obscured the U or its opposite");
                Rebuild();
                Click("Select none");Rebuild();
                if(menu.editCells.Count!=0||!menu.editMessage.StartsWith("Nothing selected"))
                    throw new InvalidOperationException("Cleared suggestions left stale feedback");
                Click("Select all");Rebuild();
                if(menu.editCells.Count!=36||!menu.editMessage.Contains("36"))throw new InvalidOperationException("Select all preview");
                Capture("u-before");
                Click("Fix");
                if(menu.roadReport.Remaining.Any()||menu.retouch.Grid.ClassAt(80,32)!=ZClass.Ground||
                    menu.retouch.Grid.ClassAt(17,65)!=ZClass.Ground)
                    throw new InvalidOperationException("Both hooked ends must be cleared in one action");
                menu.resumeRenderAt=0;
                Rebuild();
                while(menu.editWork!=null)menu.TickEdit();
                Rebuild();Capture("u-after");
                menu.StepEdit(false);
                if(!hook.Available||menu.editCells.Count!=36)throw new InvalidOperationException("Paired U undo");
                menu.showDifferences=false;
                menu.resumeRenderAt=0;
                Rebuild();
                while(menu.editWork!=null)menu.TickEdit();
                Debug.Log("[Retouch U] Differences on, bounded mirrored scan, 36 tiles and one undo passed");
                var original=JsonUtility.ToJson(menu.retouch.Map);
                Rebuild();
                Click("Balance advice");
                if(menu.advice==null||menu.advice.Length==0)throw new InvalidOperationException("Missing opening advice");
                menu.editZoom=4;menu.editCenter=new Vector2(.27f,.77f);
                Rebuild();
                Click(menu.advice.Length==1?"Locate advice":"Locate advice 1 / "+menu.advice.Length);
                Rebuild();
                Capture("advice-live");
                if(menu.activePointer.GetComponent<RawImage>().uvRect!=new Rect(0,0,1,1)||menu.adviceMarker!=menu.advice[0].tile||
                    original!=JsonUtility.ToJson(menu.retouch.Map))
                    throw new InvalidOperationException("Advice must show the entire map without applying a change");
                Debug.Log("[Retouch opening] "+menu.advice[0].text);
                menu.retouch.Change(()=>menu.retouch.Map.title+=" test");
                menu.retouch.Change(()=>menu.retouch.Map.title+=" variant");
                menu.retouch.History(false);
                var draft=JsonUtility.ToJson(menu.retouch.Map);
                Rebuild();
                Click("RESET");Rebuild();Capture("reset");Click("CANCEL");
                if(!menu.retouch.CanUndo||!menu.retouch.CanRedo||JsonUtility.ToJson(menu.retouch.Map)!=draft)
                    throw new InvalidOperationException("Reset cancel lost history");
                Rebuild();Click("RESET");Rebuild();Click("RESET MAP");
                if(menu.retouch.CanUndo||menu.retouch.CanRedo||JsonUtility.ToJson(menu.retouch.Map)!=original)
                    throw new InvalidOperationException("Reset did not restore saved map");
                Debug.Log("[Retouch tutorial] Replay, full-map advice and reset cancellation/confirmation passed");
            }
            finally
            {
                panel.gameObject.SetActive(false);
                DestroyImmediate(cameraObject);
                menu.EndEdit();
                DestroyImmediate(panel.gameObject);
                DestroyImmediate(host);
            }
        }
        void TestChord(Keyboard keyboard,params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            InputSystem.Update();
            TickEdit();
        }
        internal static void CheckStudioControls(OzPortfolioMap source,bool useReport=false)
        {
            var host=new GameObject("Studio control fixture");
            host.SetActive(false);
            var menus=host.AddComponent<DuelMenus>();
            var mouse=InputSystem.AddDevice<Mouse>();
            var keyboard=InputSystem.AddDevice<Keyboard>();
            var panel=new GameObject("Studio test",typeof(RectTransform)).GetComponent<RectTransform>();
            panel.sizeDelta=new Vector2(1920,1080);
            panel.position=panel.sizeDelta*.5f;
            try
            {
                menus.page=Page.Portfolio;
                menus.BeginEdit(source);
                if(!menus.editMirror)throw new InvalidOperationException("Mirror must start enabled");
                menus.ToggleMirror();
                menus.lessonPending=false;
                menus.editDialog="";
                menus.root=panel;
                menus.ChangeTab(11);
                menus.previewFailed=true;
                menus.BuildEditor();
                foreach(var icon in panel.GetComponentsInChildren<RetouchIcon>(true))
                    if(!icon.transform.parent.GetComponent<DuelLobbyTooltip>())
                        throw new InvalidOperationException("Missing tooltip "+icon.kind);
                var help=menus.hoverBox.GetComponent<RectTransform>();
                var result=menus.statusText.rectTransform;
                if(-result.anchoredPosition.y+result.rect.height > -help.anchoredPosition.y)
                    throw new InvalidOperationException("Tooltip hides the result of a command");
                var cards=panel.GetComponentsInChildren<OzDragItem>();
                if(cards.Length!=menus.Choices().Length||cards.Any(card=>!card.GetComponentInChildren<RawImage>()))
                    throw new InvalidOperationException("Missing vehicle portrait");
                var card=cards[Array.IndexOf(menus.Choices(),"crane")];
                var image=Hud.Node("Drop test",panel).gameObject.AddComponent<RawImage>();
                image.rectTransform.TL(500,80,900,900);
                var pointer=menus.activePointer=image.gameObject.AddComponent<OzEditPointer>();
                pointer.marks=Hud.Node("Marks",image.transform).gameObject.AddComponent<OzEditMarks>();
                pointer.width=source.grid.width;
                pointer.height=source.grid.height;
                pointer.inspect=menus.DropTest;
                pointer.explain=_=>{};
                pointer.apply=menus.Gesture;
                var e=new PointerEventData(null){button=PointerEventData.InputButton.Left};
                Vector2 Position(P tile)=>image.rectTransform.TransformPoint(Rect.NormalizedToPoint(image.rectTransform.rect,pointer.Project(tile)));
                var fort=source.grid.objects.First(o=>o.Type=="fort_back");
                var before=JsonUtility.ToJson(menus.retouch.Map);
                e.position=Position(new P(fort.x,fort.y));
                card.OnBeginDrag(e);
                card.OnDrag(e);
                if(!pointer.blocked)throw new InvalidOperationException("Fort drop allowed");
                card.OnEndDrag(e);
                if(menus.retouch.CanUndo)throw new InvalidOperationException("Rejected drop recorded");
                menus.editKind=0;
                var rect=(RectTransform)card.transform;
                var press=new MouseState{position=rect.TransformPoint(rect.rect.center)}.WithButton(MouseButton.Left);
                var report=menus.roadReport;
                var bank=useReport?report.Remaining.First(row=>row.Crane&&row.CanApply):null;
                var target=bank?.Cells[1]??new P(4,36);
                e.position=Position(target);
                InputSystem.QueueStateEvent(mouse,press);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=e.position});
                InputSystem.Update();
                if(menus.Choices()[menus.editKind]!="crane")throw new InvalidOperationException("Lost same-frame portrait");
                pointer.OnPointerDown(e);
                pointer.OnPointerUp(e);
                if(menus.retouch.At(target)?.Type!="crane")throw new InvalidOperationException("Wrong drop "+menus.editMessage);
                if(useReport)
                {
                    if(bank.Available||report.Remaining.Count()!=report.Total-1)throw new InvalidOperationException("Crane report not updated");
                    Debug.Log($"[Retouch controls] {source.id} crane {target}, {report.Remaining.Count()}/{report.Total} remaining");
                }
                menus.TestChord(keyboard,Key.LeftCtrl,keyboard.FindKeyOnCurrentKeyboardLayout("z")?.keyCode??Key.Z);
                if(useReport&&(!bank.Available||report.Remaining.Count()!=report.Total))
                    throw new InvalidOperationException("Undo did not restore the pending crane");
                if(menus.retouch.CanUndo||JsonUtility.ToJson(menus.retouch.Map)!=before)
                    throw new InvalidOperationException("One undo did not restore the studio");
                Debug.Log("[Retouch controls] Portraits, tooltips, forbidden drag, same-frame crane drop and undo passed.");
                menus.ChangeTab(0);
                if(!useReport)
                {
                    menus.retouch.PlacePair(new P(32,44),"gun","neutral",true);
                    menus.ScanAll();
                }
                menus.ToggleMirror();
                var controls=Hud.Node("Mirror report",panel);
                menus.BuildRoadReport(controls);
                var buttons=controls.GetComponentsInChildren<Button>();
                Button First(string title)=>buttons.First(button=>button.name==title);
                var locate=First("Locate");
                var fix=First("Fix");
                var snapshot=JsonUtility.ToJson(menus.retouch.Map);
                locate.OnPointerClick(e);
                if(menus.repairMarks.Count!=(useReport?1:2)||snapshot!=JsonUtility.ToJson(menus.retouch.Map))
                    throw new InvalidOperationException("Locate must show the pending footprints without editing");
                if(useReport)
                {
                    if(fix.interactable)throw new InvalidOperationException("Unpaired crane must remain locate-only");
                    menus.ToggleMirror();
                    if(!bank.CanApply)throw new InvalidOperationException("Independent crane action not restored");
                    menus.ToggleMirror();
                    menus.ScanArea(new P(42,26),new P(58,44));
                    var banks=Hud.Node("Bank-only scan",panel);
                    menus.BuildRoadReport(banks);
                    buttons=banks.GetComponentsInChildren<Button>();
                    if(menus.roadReport.Total!=2||!menus.roadReport.Remaining.All(s=>s.Crane&&!s.CanApply)||
                        !menus.editMessage.Contains("Turn off Mirror")||buttons.Any(b=>b.name.Contains("No crane site")))
                        throw new InvalidOperationException("A missing twin is not a missing crane site");
                    First("Turn off Mirror for single fixes").OnPointerClick(e);
                    if(menus.editMirror||menus.roadReport.Remaining.Count(s=>s.Crane&&s.Selected)!=2||
                        JsonUtility.ToJson(menus.retouch.Map)!=snapshot)
                        throw new InvalidOperationException("Review both banks without changing the map");
                    Debug.Log("[Retouch controls] Bridge-only scan, Mirror explanation and both crane proposals passed.");
                }
                else
                {
                    if(!fix.interactable||!First("[x] Cannon pair").interactable)
                        throw new InvalidOperationException("Paired cannon control disabled");
                    fix.OnPointerClick(e);
                    menus.retouch.ValidateSave();
                    menus.TestChord(keyboard,Key.LeftCtrl,keyboard.FindKeyOnCurrentKeyboardLayout("z")?.keyCode??Key.Z);
                    if(JsonUtility.ToJson(menus.retouch.Map)!=snapshot)
                        throw new InvalidOperationException("Mirror button undo failed");
                }
                Debug.Log("[Retouch controls] Mirror Locate and "+(useReport?"unpaired crane veto":"paired cannon Fix and Undo")+" passed.");
            }
            finally
            {
                menus.EndEdit();
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                DestroyImmediate(panel.gameObject);
                DestroyImmediate(host);
            }
        }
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
                if(!menus.editMirror)throw new InvalidOperationException("Mirror must start enabled");
                menus.ToggleMirror();
                menus.lessonPending=false;
                menus.editDialog="";
                menus.ApplyEdit(()=>menus.retouch.Patch(new P(13,25),new P(16,26),"Add rocks"));
                void Chord(params Key[] keys)=>menus.TestChord(kb,keys);
                if(!menus.retouch.CanUndo)throw new InvalidOperationException("Keyboard fixture: "+menus.editMessage);
                Chord(Key.LeftCtrl,kb.FindKeyOnCurrentKeyboardLayout("z")?.keyCode??Key.Z);
                if(menus.retouch.Dirty||!menus.retouch.CanRedo)throw new InvalidOperationException("Ctrl Z failed");
                Chord(Key.LeftCtrl,kb.FindKeyOnCurrentKeyboardLayout("y")?.keyCode??Key.Y);
                if(!menus.retouch.Dirty||!menus.retouch.CanUndo)throw new InvalidOperationException("Ctrl Y failed");
                Chord(Key.K);
                if(menus.editTool!="Rocks")throw new InvalidOperationException("K failed");
                Chord(Key.RightBracket);
                if(menus.brushWidth!=4||menus.brushHeight!=4)throw new InvalidOperationException("Brush increase failed");
                Chord(Key.LeftBracket);
                if(menus.brushWidth!=3||menus.brushHeight!=3)throw new InvalidOperationException("Brush decrease failed");
                Chord(kb.FindKeyOnCurrentKeyboardLayout("m")?.keyCode??Key.M);
                if(menus.editTool!="Box")throw new InvalidOperationException("M failed");
                menus.Gesture(new P(13,25),new P(14,26));
                if(menus.terrainPick.Count!=4)throw new InvalidOperationException("Box selected outside rectangle");
                Chord(kb.FindKeyOnCurrentKeyboardLayout("w")?.keyCode??Key.W);
                if(menus.editTool!="Wand")throw new InvalidOperationException("W failed");
                menus.Gesture(new P(13,25),new P(13,25));
                if(menus.terrainPick.Count!=8)throw new InvalidOperationException("Wand failed");
                Chord(Key.R);
                if(menus.terrainPick.Select(p=>p.x).Distinct().Count()!=2)throw new InvalidOperationException("R failed");
                Chord(Key.G);
                if(menus.terrainPick.Count<=8)throw new InvalidOperationException("G failed");
                Chord(Key.Delete);
                if(menus.terrainPick.Count!=0)throw new InvalidOperationException("Delete failed");
                Chord(Key.LeftCtrl,kb.FindKeyOnCurrentKeyboardLayout("z")?.keyCode??Key.Z);
                if(!menus.retouch.CanRedo)throw new InvalidOperationException("Undo erase failed");
                Chord(Key.LeftCtrl,Key.LeftShift,kb.FindKeyOnCurrentKeyboardLayout("z")?.keyCode??Key.Z);
                if(menus.retouch.CanRedo)throw new InvalidOperationException("Ctrl Shift Z failed");
                Chord(Key.B);
                if(menus.editTool!="Slow water")throw new InvalidOperationException("B failed");
                Chord(Key.E);
                if(menus.editTool!="Eraser"||menus.editTab!=5)throw new InvalidOperationException("Water eraser failed");
                menus.ChangeTab(1);
                menus.editTool="Draw road";
                var oldRoads=(int[])menus.retouch.Grid.classes.Clone();
                var first=new P(9,53);
                menus.Gesture(first,new P(21,53));
                var drawn=(int[])menus.retouch.Grid.classes.Clone();
                if(oldRoads.SequenceEqual(drawn))throw new InvalidOperationException("Draw failed: "+menus.editMessage);
                Chord(Key.E);
                if(menus.editTool!="Erase road")throw new InvalidOperationException("Road eraser shortcut failed");
                menus.Gesture(new P(15,54),new P(15,54));
                if(!menus.retouch.Grid.classes.SequenceEqual(oldRoads))throw new InvalidOperationException("Road eraser left a mark");
                menus.StepEdit(false);
                if(!menus.retouch.Grid.classes.SequenceEqual(drawn))throw new InvalidOperationException("Road erase undo");
                Debug.Log("[Retouch roads] Draw, E, erase and undo passed");
                Chord(Key.LeftCtrl,Key.S);
                if(menus.editDialog!="Save")throw new InvalidOperationException("Ctrl S failed");
                menus.editDialog="";
                Chord(Key.LeftCtrl,Key.LeftShift,Key.S);
                if(menus.editDialog!="Save As")throw new InvalidOperationException("Ctrl Shift S failed");
                if(menus.WindowShortcut(KeyCode.K,false,false))throw new InvalidOperationException("Name input stolen");
                menus.editDialog="";
                menus.WindowShortcut(KeyCode.S,true,true);
                if(menus.pendingKey!=EditKey.None)throw new InvalidOperationException("Duplicate shortcut");
                menus.inputFrame=-1;
                menus.WindowShortcut(KeyCode.K,false,false);
                menus.TickEdit();
                if(menus.editTool!="Rocks")throw new InvalidOperationException("Window-only shortcut");
                Debug.Log("[Retouch] Unity keyboard brushes, selection, rotate, grow, delete, undo, redo, Save and Save As passed.");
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
            if(key!=EditKey.None)Debug.Log("[Retouch shortcut] "+key);
            if(editDialog==""&&!editCompare)
            {
                if((int)key>=(int)EditKey.Water&&(int)key<=(int)EditKey.Wand)
                {
                    if(key==EditKey.Eraser&&editTab==1)
                    {
                        editTool="Erase road";ClearRoads();cameraTool=CameraTool.Edit;PortfolioRefresh();return;
                    }
                    if(key==EditKey.Eraser&&editTab is 14 or 15)
                    {
                        editTool=editTab==15?"Lift detail":"Thin forest";cameraTool=CameraTool.Edit;PortfolioRefresh();return;
                    }
                    if(key==EditKey.Eraser&&editTab==5&&retouch.Grid.planet=="volcanic")
                    {terrainPick.Clear();editTool="Clear lava";cameraTool=CameraTool.Edit;PortfolioRefresh();return;}
                    ChangeTab(key==EditKey.Water?5:key==EditKey.Stone?3:editTab is 3 or 5?editTab:3);
                    editTool=key switch {EditKey.Water=>editTool,EditKey.Stone=>"Rocks",_=>key.ToString()};PortfolioRefresh();
                }
                if(key is EditKey.Rotate or EditKey.Grow or EditKey.Erase)Shape(key.ToString());
                if(key is EditKey.Smaller or EditKey.Larger)
                {
                    int d=key==EditKey.Smaller?-1:1;
                    ResizeBrush(d);
                }
                if(key is EditKey.Undo or EditKey.Redo)StepEdit(key==EditKey.Redo);
                if(key is EditKey.Save or EditKey.SaveAs){AskSave(key==EditKey.SaveAs);PortfolioRefresh();}
            }
            if(redrawFrames>0&&--redrawFrames==0&&editView!=null)
            {
                editView.RenderOverview(heading,elevation);
                Debug.Log($"[Retouch] {retouch.Grid.planet} detail refresh {(Time.realtimeSinceStartupAsDouble-redrawStarted)*1000:F0} ms");
            }
            if(editWork==null||editDialog!=""||activePointer&&(activePointer.dragging||activePointer.navigating))return;
            try
            {
                var now=Time.realtimeSinceStartupAsDouble;
                if(lastEditFrame&&now<resumeRenderAt)return;
                if(previewFrames++==0)previewStarted=now;
                if(settling==0)
                {
                    while(editWork.MoveNext())
                        if(Time.realtimeSinceStartupAsDouble-now>=.006)
                        {
                            if(statusText!=null)statusText.Set($"Rendering terrain   {Mathf.RoundToInt(editView.ConversionProgress*100)}%");
                            return;
                        }
                    // Replay Analysis lets the GPU Resident Drawer register the models first.
                    settling=2;
                    return;
                }
                if(--settling>0)return;
                (editWork as IDisposable)?.Dispose();editWork=null;
                editView.SetOverviewLayers(OzPortfolioMinimap.AllLayers);
                editView.RenderOverview(heading,elevation);
                DropEditFrame();
                Debug.Log($"[Retouch] {retouch.Grid.planet} overview {previewFrames} frames, {(Time.realtimeSinceStartupAsDouble-previewStarted)*1000:F0} ms");
                PortfolioRefresh();
            }
            catch(Exception e)
            {
                editMessage="Terrain unavailable: "+e.Message;DropEditFrame();
                ReleaseEditView();previewFailed=true;PortfolioRefresh();
            }
        }
        void ResetDraft()
        {
            if(editDialog!="Reset map?")return;
            retouch=new OzMapRetouch(retouch.Baseline);
            editTitle=retouch.Map.title;
            editDialog="";
            editPaths=showDifferences=false;
            terrainPick.Clear();
            advice=null;advisedMap=null;
            ChangeTab(0);
            ScanAll();
            DropEditFrame();
            ReleaseEditView();
            editMessage="Restored the last saved version.";
        }
        static string VariantTitle(string title,IEnumerable<string> titles)
        {
            var taken=new HashSet<string>(titles,StringComparer.OrdinalIgnoreCase);
            int marker=title.LastIndexOf(" copy",StringComparison.OrdinalIgnoreCase);
            if(marker>0)
            {
                string number=title.Substring(marker+5);
                if(number==""||number.StartsWith(" ")&&int.TryParse(number,out int n)&&n>=2)
                    title=title.Substring(0,marker);
            }
            for(int i=1;;i++)
            {
                string suffix=i==1?" copy":" copy "+i;
                int count=Math.Min(title.Length,48-suffix.Length);
                if(count>0&&char.IsHighSurrogate(title[count-1]))count--;
                string candidate=title.Substring(0,count).TrimEnd()+suffix;
                if(!taken.Contains(candidate))return candidate;
            }
        }
        void AskSave(bool variant)
        {
            variant |= NeedsSaveAs;
            editTitle=retouch.Map.title;
            if(variant)editTitle=VariantTitle(editTitle,OzPortfolioLibrary.Entries.Select(m=>m.title));
            else if(editTitle.Length>48)editTitle=editTitle.Substring(0,48);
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
                if(NeedsSaveAs&&!variant&&editDialog!="Rename"){AskSave(true);return;}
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
            adviceMarker=null;
            editCells.Clear();repairMarks.Clear();
        }
        static void MarkSuggestion(OzMapRetouch.Suggestion row,HashSet<P> roads,List<OzMapRetouch.Suggestion> repairs)
        {
            void Mark(OzMapRetouch.Suggestion item)
            {
                if(item.Placement)repairs.Add(item);
                else roads.UnionWith(item.Cells);
            }
            Mark(row);
            if(row.Paired)Mark(row.Partner);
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
            roadReport=new OzMapRetouch.RoadReport(retouch,a,b,editMirror);
            reportPage=0;
            editTool="Scan area";
            ShowReportSelection();
        }
        bool WholeReport=>roadReport.Start==P.zero&&roadReport.End==new P(retouch.Grid.width-1,retouch.Grid.height-1);
        void ReportPreview(HashSet<P> roads,List<OzMapRetouch.Suggestion> repairs)
        {
            foreach(var row in roadReport.Remaining.Where(s=>s.Selected))MarkSuggestion(row,roads,repairs);
        }
        // Mirrored allocation deliberately withholds a destination when a bank
        // or cannon has no twin. It can still have a legal single-sided site.
        bool MirrorBlocked(OzMapRetouch.Suggestion row)=>editMirror&&!row.CanApply;
        void ShowReportSelection()
        {
            ClearRoads();
            if(editTool!="Scan area")return;
            ReportPreview(editCells,repairMarks);
            editMessage=repairMarks.Count>0?"Amber marks issues. Green shows proposed sites. Use Locate to inspect.":
                editCells.Count>0?$"Amber marks {editCells.Count} road tiles for removal. Use Locate to inspect.":
                roadReport.Remaining.Any(MirrorBlocked)&&!roadReport.Remaining.Any(s=>s.CanApply)?
                    "No symmetric fix available. Turn off Mirror to check each side.":
                roadReport.Remaining.Any()?"Nothing selected. Use Locate to inspect individual findings.":
                roadReport.Total>0?"No pending fixes. Scan again after further edits.":
                WholeReport?"No automatic fixes found. Drag a box to inspect a smaller area.":
                "Include the whole road section in the box or scan the whole map.";
        }
        void AfterLayoutChange()
        {
            roadReport.Refresh(retouch);
            ShowReportSelection();
            RefreshEditView();
        }
        OzPortfolioMap advisedMap;
        (P tile,string text)[] advice;
        int advicePage;
        P? adviceMarker;
        void LocateAdvice()
        {
            ClearRoads();
            adviceMarker=advice[advicePage].tile;
            editMessage="Yellow diamond   /   "+advice[advicePage].text;
            editCenter=Vector2.one*.5f;
            editZoom=1;
            heading=0;elevation=60;
            if(editWork==null)editView?.RenderOverview();
        }
        void AdvicePanel(RectTransform panel)
        {
            if(!retouch.Warning)return;
            if(advisedMap!=retouch.Map)
            {
                EditButton(panel,"Balance advice",15,789,369,()=>{
                    advice=retouch.BalanceAdvice().ToArray();
                    advicePage=0;advisedMap=retouch.Map;
                    editMessage=advice.Length==0?"No safe opening change found.":"Use Locate advice to mark a proposal on the full map.";
                },tip:"Ask Map Balancing for optional opening changes on a temporary copy. Your map stays unchanged.");
                Hud.Label(panel,"Imbalance","Unequal access or armies. Saving stays available.",17,OzUi.Ink2).Body(16,844,364);
                return;
            }
            if(advice.Length==0)
            {
                Hud.Label(panel,"No safe suggestion","No opening change proposed. Check flag routes and bridge access with Balance.",18,OzUi.Ink2).Body(16,785,364);
                return;
            }
            int count=advice.Length;
            void Browse(int delta)
            {
                advicePage=(advicePage+count+delta)%count;
                if(adviceMarker.HasValue)LocateAdvice();
            }
            if(count>1)EditButton(panel,"<",15,773,52,()=>Browse(-1));
            EditButton(panel,count==1?"Locate advice":"Locate advice "+(advicePage+1)+" / "+count,
                count==1?15:75,773,count==1?369:245,LocateAdvice,
                tip:"Mark this suggestion on the whole map without changing it.");
            if(count>1)EditButton(panel,">",328,773,56,()=>Browse(1));
            Hud.Label(panel,"Advice",advice[advicePage].text,18,StudioText).Body(16,828,364);
        }
        void BuildRoadReport(RectTransform panel)
        {
            AdvicePanel(panel);
            var rows=roadReport.Remaining.ToArray();
            int chosen=rows.Count(s=>s.Selected);
            const int perPage=4;
            int pages=Math.Max(1,(rows.Length+perPage-1)/perPage);
            reportPage=Mathf.Clamp(reportPage,0,pages-1);
            bool whole=WholeReport;
            EditButton(panel,whole?"Scan whole map":"Whole map",15,245,whole?369:181,ScanAll);
            if(!whole)EditButton(panel,"Rescan area",202,245,181,
                ()=>ScanArea(roadReport.Start,roadReport.End));
            Label(panel,(whole?"Map":"Area")+" report    "+(rows.Length==0?"No pending fixes":rows.Length+" of "+roadReport.Total+" remaining"),15,307,369,20,OzUi.Ink);
            if(rows.Length==0)
            {
                Hud.Label(panel,"No suggestions",roadReport.Total==0?
                    "No road, crane or cannon issues found. Use Select section for manual edits.":
                    "No suggestions still match this layout. Scan again to check for new issues.",19,OzUi.Ink2).Body(16,365,364);
                EditButton(panel,"Edit roads",15,486,369,()=>ChangeTab(1),tip:"Move or draw complete sections.");
                EditButton(panel,"Paint rocks",15,545,181,()=>ChangeTab(3),tip:"K   Add rock formations.");
                EditButton(panel,retouch.Grid.planet=="arctic"?"Water and ice":"Paint "+SurfaceName,202,545,181,()=>ChangeTab(5),tip:SurfaceTip);
                return;
            }
            int y=349;
            foreach(var row in rows.Skip(reportPage*perPage).Take(perPage))
            {
                string title=row.Crane?(row.CanApply?"Add crane":"No crane site"):row.Placement?row.Kind:row.Kind+"  ("+row.Cells.Length+")";
                string proposal=row.Placement?(row.Crane?"No repair crane for bank ":"Cannon too close to the border at ")+row.Cells[0]+
                    (row.CanApply?". Proposed site "+row.Cells.Last()+".":". Clear space or expand the scan area."):null;
                var at=row.Cells[0];
                if(row.Crane&&row.CanApply)title=$"Crane {at.x},{at.y}";
                if(row.Kind=="U spur")title=$"U spur {at.x},{at.y}";
                if(MirrorBlocked(row))
                {
                    if(row.Crane)title=$"Crane {at.x},{at.y}";
                    else if(row.Placement)title="Cannon";
                    proposal="No symmetric fix here. Turn off Mirror to check this side, or scan a larger area.";
                }
                else if(row.Paired)
                {
                    title=row.Crane?"Crane pair":row.Placement?"Cannon pair":row.Kind+" ×2";
                    proposal=row.Placement?"Both sites: "+row.Cells[1]+" and "+row.Partner.Cells[1]+". Undo restores both.":
                        "Remove both highlighted sections together. Undo restores both.";
                }
                EditButton(panel,(row.CanApply?row.Selected?"[x] ":"[ ] ":"— ")+title,15,y,198,
                    ()=>{row.Selected=!row.Selected;ShowReportSelection();},selectedChoice:row.Selected,enabled:row.CanApply,
                    tip:proposal??$"{row.Kind} at {at}. Remove {row.Cells.Length} tiles. Click to include or exclude this fix.");
                EditButton(panel,"Locate",218,y,92,()=>{
                    var min=row.Cells.Aggregate(P.Min);var max=row.Cells.Aggregate(P.Max);
                    var p=(Vector2)(min+max+P.one)*.5f;
                    editCenter=new Vector2(p.x/retouch.Grid.width,1-p.y/retouch.Grid.height);
                    var span=max-min+P.one;
                    if(row.Placement)span+=P.one*8;
                    editZoom=Mathf.Clamp(.75f/Mathf.Max((float)span.x/retouch.Grid.width,(float)span.y/retouch.Grid.height),1,8);
                    heading=0;elevation=60;if(editWork==null)editView?.RenderOverview();
                    ClearRoads();MarkSuggestion(row,editCells,repairMarks);
                    editMessage=proposal??row.Kind+" at "+row.Cells[0]+"   /   "+row.Cells.Length+" tiles";
                });
                EditButton(panel,"Fix",315,y,69,()=>ApplyEdit(()=>roadReport.Apply(retouch,row)),true,row.CanApply,tip:proposal);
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
                foreach(var row in rows)row.Selected=value&&row.CanApply;
                ShowReportSelection();
            }
            EditButton(panel,"Select all",15,616,181,()=>SelectAll(true),enabled:rows.Any(s=>s.CanApply&&!s.Selected));
            EditButton(panel,"Select none",202,616,181,()=>SelectAll(false),enabled:chosen>0);
            EditButton(panel,"APPLY "+chosen+" SELECTED",15,670,369,
                ()=>ApplyEdit(()=>roadReport.Apply(retouch)),true,chosen>0,tip:"Apply the selected corrections together. Undo reverses this batch.");
            if(rows.Any(MirrorBlocked))
                EditButton(panel,"Turn off Mirror for single fixes",15,728,369,ToggleMirror,
                    tip:"Grey rows have no symmetric fix. Turn off Mirror to check each side separately.");
            else Label(panel,editMirror?"Mirror checks both sides.":"Drag on the map to scan a new area.",15,732,369,17,OzUi.Ink2);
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
            if(retouch==null||editCompare||editDialog!=""||editWork!=null&&!lastEditFrame)return;
            if(editMirror&&!retouch.North(a)&&editTool!="Scan area")
            {editMessage="Mirror mode: work in the upper half.";PortfolioRefresh();return;}
            if(editTool is "Ravine" or "Fill ravine")
            {ApplyEdit(()=>Surface(()=>retouch.Ravine(a,b,editTool=="Fill ravine",editMirror)));return;}
            if(editTool is "Dress area" or "Clear area")
            {
                ApplyEdit(()=>Surface(()=>retouch.Dress(a,b,areaCode,editTool=="Clear area"?0:density,editMirror)));return;
            }
            if(editTab==4){ApplyEdit(()=>retouch.ResizeBorder(a,b,editMirror));return;}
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
            if(editTool=="Erase road")
            {
                var cells=retouch.EraseTarget(a,editMirror);
                if(cells.Count==0)throw new InvalidOperationException(RoadEraseHint);
                retouch.Clear(cells);
                return;
            }
            if(editTool=="Move detail"){retouch.MoveDetail(a,b,editMirror);return;}
            if(editMirror)
            {
                if(!retouch.North(editTool=="Place"?b:a))throw new InvalidOperationException("Mirror mode: work in the upper half.");
                if(editTool is "Move object" or "Owner" or "Remove" or "Bridge")
                {
                    retouch.PairObject(a,b,Category,editTool,Owners[editTeam]);return;
                }
                if(editTool=="Span")
                {
                    retouch.Span(a,b,brokenSpan);
                    var shift=Math.Abs(a.x-b.x)>Math.Abs(a.y-b.y)?P.up:P.right;
                    retouch.Span(retouch.Opposite(a)-shift,retouch.Opposite(b)-shift,brokenSpan);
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
                    case "Span":retouch.Span(a,b,brokenSpan);break;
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
        string RoadEraseHint=>editMirror?"Choose a free section with a matching opposite road.":"Choose a free section away from a junction, fort or bridge.";
        OzEditPointer activePointer;
        (RectInt footprint,string error) DropTest(P a,P b,bool moving)
        {
            var box=new RectInt(b,P.one);
            try
            {
                if(editMirror&&!retouch.North(a))return (box,"Mirror mode: work in the upper half.");
                if(editTool=="Erase road")
                {
                    activePointer.eraseCells=retouch.EraseTarget(a,editMirror);
                    return (box,activePointer.eraseCells.Count==0?RoadEraseHint:null);
                }
                if(editTool=="Move detail"&&!moving)return (box,retouch.HasDetail(a)?null:"Choose a painted detail.");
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

        static readonly Color32 StudioBase=new(20,22,28,255),StudioPanel=new(33,36,44,255),
            StudioRaised=new(49,53,64,255),StudioAccent=new(217,150,255,255),StudioText=new(231,233,240,255);
        static RectTransform Sheet(Transform parent,string name,float x,float y,float w,float h,Color32 tint)
        {
            var image=Hud.Img(parent,name,tint);
            image.raycastTarget=false;
            return image.rectTransform.TL(x,y,w,h);
        }
        void BuildEditor()
        {
            Sheet(root,"Retouch workspace",0,0,1920,1080,StudioBase);
            Sheet(root,"Command bar",0,0,1920,68,StudioPanel);
            var help=Hud.Img(root,"Tool description",new Color32(42,43,56,255));
            help.raycastTarget=false;help.rectTransform.TL(10,1052,1900,28);
            hoverBox=help.gameObject;
            // Keep the command result visible while the pointer remains over its button.
            hoverText=Hud.Label(help.transform,"Explanation","",19,StudioText).At(10,13,OzH.L,true,1480);
            hoverText.graphic.raycastTarget=false;hoverBox.SetActive(false);
            var map=editCompare?retouch.Baseline:retouch.Map;
            var grid=map.grid;
            if(editView==null&&!previewFailed)
            {
                try
                {
                    int edge=Mathf.Min(SystemInfo.maxTextureSize,SystemInfo.graphicsMemorySize>=4096?4096:3072);
                    editView=new OzPortfolioKit.Preview(PortfolioMinimapGrid(map),true,edge);
                    if(grid.planet=="volcanic")editView.EditorAsh=editorAsh??=new OzConversionTerrainV2.AshCache();
                    previewFrames=settling=0;
                    editWork=editView.Build(editableDetails:true);
                }
                catch(Exception e){editMessage=e.Message;DropEditFrame();ReleaseEditView();previewFailed=true;}
            }
            bool live=editView!=null&&editWork==null;
            // Do not open a modal while TickEdit is still building the terrain.
            if(lessonPending&&live&&editView.Texture&&editView.ViewRevision>0&&editDialog==""&&!editCompare)
            {
                lessonPending=false;
                lesson=0;
                editDialog="Tutorial";
            }
            bool teaching=editDialog=="Tutorial";
            var differences=showDifferences?retouch.Differences():null;
            EditButton(root,"PORTFOLIO",12,12,133,EditorBack);
            string caption=map.title.Length>24?map.title.Substring(0,23)+"…":map.title;
            Label(root,(retouch.Dirty?"* ":"")+caption,168,22,273,21,StudioText);
            EditButton(root,"RENAME",448,12,46,()=>{AskSave(false);editDialog="Rename";},enabled:!editCompare&&!NeedsSaveAs,icon:"Rename");
            EditButton(root,"UNDO",514,12,46,()=>StepEdit(false),enabled:!editCompare&&retouch.CanUndo,icon:"Undo");
            EditButton(root,"REDO",564,12,46,()=>StepEdit(true),enabled:!editCompare&&retouch.CanRedo,icon:"Redo");
            EditButton(root,"RESET",614,12,46,()=>editDialog="Reset map?",enabled:!editCompare&&(retouch.CanUndo||retouch.CanRedo||retouch.Dirty),
                icon:"Reset",tip:"Reset to the last save. Discards all unsaved changes and Undo / Redo history after confirmation.");
            EditButton(root,editCompare?"RESUME":"COMPARE",666,12,90,()=>{editCompare=!editCompare;DropEditFrame();ReleaseEditView();},editCompare);
            EditButton(root,"EDIT",762,12,48,()=>cameraTool=CameraTool.Edit,selectedChoice:cameraTool==CameraTool.Edit,
                enabled:!editCompare,tip:"Drag with the active tool. Hold Space to pan.",icon:"Edit");
            EditButton(root,"PAN",814,12,48,()=>cameraTool=CameraTool.Pan,selectedChoice:cameraTool==CameraTool.Pan,
                tip:"Drag to move the map. Choose Edit or a tool to resume editing.",icon:"Pan");
            EditButton(root,"ORBIT",866,12,48,()=>cameraTool=CameraTool.Orbit,selectedChoice:cameraTool==CameraTool.Orbit,
                enabled:live,tip:"Drag to turn and tilt the terrain. Fit restores the original angle.",icon:"Orbit");
            EditButton(root,"SCAN REPORT",940,12,142,()=>{ChangeTab(0);editWide=false;},enabled:!editCompare,
                tip:"Resume the scan report. Scan again to replace it.");
            EditButton(root,editMirror?"MIRROR ON":"MIRROR",1090,12,122,ToggleMirror,editMirror,!editCompare,
                tip:"Edit the upper half. Repeat each gesture after a 180 degree turn and swap the two teams.");
            EditButton(root,showDifferences?"DIFF  /  "+differences.Count:"DIFFERENCES",1220,12,146,()=>showDifferences=!showDifferences,
                showDifferences,!editCompare,tip:"Pink marks show terrain, objects, teams and territory edges that differ after rotation.");
            EditButton(root,"TUTORIAL",1394,12,112,StartLessons,enabled:!editCompare,
                tip:live?"Take a guided tour of the editor.":"The tour will start when the map is ready.");
            EditButton(root,"SAVE",1528,12,86,()=>AskSave(false),enabled:!editCompare&&!NeedsSaveAs,tip:NeedsSaveAs?"Use Save As to create a portfolio copy.":null);
            EditButton(root,"SAVE AS",1622,12,116,()=>AskSave(true),true,!editCompare);
            EditButton(root,editWide&&!teaching?"SHOW TOOLS":"HIDE TOOLS",1758,12,148,()=>editWide=!editWide);
            float left=editWide&&!teaching?74:482,w=1910-left;
            if(teaching)LessonTools();
            else
            {
                BuildCategoryRail();
                if(!editWide&&!editCompare)BuildEditTools();
            }
            if(!editWide&&editCompare)
            {
                var panel=Sheet(root,"Last saved",74,78,400,922,StudioPanel);
                Label(panel,"Last saved version",20,24,360,26,StudioText);
                Hud.Label(panel,"Compare hint","Read only. Compare the same area, then return to your draft.",20,OzUi.Ink2).Body(20,82,360);
                EditButton(panel,"RESUME EDITING",16,213,368,EditorBack,true);
            }
            var board=Sheet(root,"Editor viewport",left,78,w,914,new Color32(12,15,20,255));
            bool frozen=!live&&lastEditFrame;
            if(live||frozen)
            {
                var image=DrawPortfolioImage(board,live?editView.Texture:lastEditFrame,0,0,w,914);
            image.raycastTarget=true;
            var input=image.gameObject.AddComponent<OzEditPointer>();
            input.width=grid.width;input.height=grid.height;
            input.view=live?editView:null;input.apply=Gesture;
            activePointer=input;
            input.orbit=cameraTool==CameraTool.Orbit;
            bool interactive=live||frozen&&heading==0&&cameraTool!=CameraTool.Orbit;
            input.readOnly=cameraTool!=CameraTool.Edit||editDialog!=""||editCompare||!interactive;
            if(editTool is "Move detail" or "Move object" or "Move group" or "Place" or "Owner" or "Remove" or "Bridge" or "Span" or "Move road" or "Draw road" or "Erase road")
            {
                input.inspect=DropTest;
                var reason=Hud.Label(root,"Drop feedback","",20,new Color32(255,152,125,255)).At(left+444,1028,OzH.L,true,w-680);
                reason.graphic.raycastTarget=false;
                input.explain=message=>{
                    reason.Set(message??"");
                    if(statusText!=null)statusText.graphic.enabled=string.IsNullOrEmpty(message);
                };
            }
            input.scanning=editTool=="Scan area";
            input.roadPreview=editTool=="Move road"?retouch:null;
            if(Painting&&!input.readOnly&&Freehand)
            {
                input.mask=retouch.BrushMask(editTool,Category,editMirror);input.mirror=editMirror;
                input.dry=editTool is "Eraser" or "Thin forest" or "Lift detail" or "Clear lava" or "Thaw";input.brushWidth=brushWidth;input.brushHeight=brushHeight;
                input.finish=cells=>ApplyEdit(()=>Surface(()=>retouch.Stroke(
                    editMirror?cells.Where(retouch.North):cells,editTool,tileCode)));
            }
            input.pan=(v)=>{editCenter=v;};
            input.zoom=(v)=>{editZoom=v;};
            var marks=Hud.Node("Retouch marks",image.transform).gameObject.AddComponent<OzEditMarks>();
            marks.rectTransform.Fill();marks.raycastTarget=false;marks.pointer=input;input.marks=marks;
            input.rotate=delta=>{
                heading=Mathf.Repeat(heading+delta.x*.22f,360);
                elevation=Mathf.Clamp(elevation-delta.y*.18f,24,90);
                editView.RenderOverview(heading,elevation);
            };
            input.resizeBrush=ResizeBrush;
            input.territories=grid.zones;
            input.arctic=grid.planet=="arctic";
            input.gridTool=editTab==4;
            image.gameObject.AddComponent<RectMask2D>();
            input.Frame(editCenter,editZoom);
            input.enabled=interactive;
            if(frozen&&interactive&&renderedGrid!=null)input.Pending(renderedGrid,editView.Grid);
            if(!editCompare&&interactive){marks.selection=Painting?terrainPick:editCells;marks.routes=editPaths?retouch.Routes:null;}
            input.differences=editCompare?null:differences;input.mirror=editMirror&&!editCompare;
            const int edge=206;
            var inset=Sheet(board,"Navigator",w-edge-20,914-edge-20,edge+8,edge+8,StudioPanel);
            Hud.Border(inset,new Color32(93,100,118,255),1);
            var nav=DrawPortfolioImage(inset,image.texture,4,4,edge,edge);
            var overview=Hud.Node("Live changes",nav.transform).gameObject.AddComponent<OzEditMarks>();
            overview.rectTransform.Fill();overview.raycastTarget=false;overview.pointer=input;
            if(teaching&&Lessons[lesson].tab==0)
            {
                marks.selection=new HashSet<P>();
                marks.repairs=overview.repairs=new List<OzMapRetouch.Suggestion>();
                ReportPreview(marks.selection,marks.repairs);
            }
            else if(!editCompare&&interactive&&editTool=="Scan area")
            {
                marks.repairs=overview.repairs=repairMarks;
                marks.advice=overview.advice=adviceMarker;
            }
            overview.overview=true;overview.selection=marks.selection;input.overview=overview;
            nav.gameObject.AddComponent<RectMask2D>();
            nav.raycastTarget=interactive;
            AddLobbyTip(nav.rectTransform,hoverText,"Navigator     Click or drag to move the viewport. The frame shows the visible area.",hoverBox);
            var control=nav.gameObject.AddComponent<PortfolioMinimapNavigation>();
            input.navigator=control;
            control.ShowArea(image.uvRect);
            control.Navigate=uv=>input.Frame(uv,Mathf.Max(2,editZoom));
            }
            else
            {
                activePointer=null;
                Label(board,previewFailed?"Could not render this map":"Preparing "+map.title+"…",w/2-200,426,400,24,StudioText);
                if(previewFailed)EditButton(board,"Retry",w/2-64,480,128,()=>previewFailed=false);
            }
            EditButton(root,"-",left,1007,44,()=>activePointer.Frame(editCenter,editZoom*.8f),enabled:live,tip:"Zoom out");
            EditButton(root,"FIT",left+50,1007,74,()=>{
                heading=0;elevation=60;editView.RenderOverview();activePointer.Frame(Vector2.one*.5f,1);
            },enabled:live,tip:"Restore the full map and original camera angle.");
            EditButton(root,"+",left+130,1007,44,()=>activePointer.Frame(editCenter,editZoom*1.25f),enabled:live,tip:"Zoom in");
            EditButton(root,"BALANCE",left+200,1007,112,()=>editPaths=!editPaths,editPaths,!editCompare);
            for(int i=0;i<2;i++)
            {
                int offset=i==0?-1:1;
                EditButton(root,i==0?"<":">",left+318+i*50,1007,44,()=>{
                    retouch.Focus+=offset;retouch.Analyze();editPaths=true;
                },enabled:!editCompare,tip:"Inspect the next route to an objective or supply.");
            }
            statusText=Hud.Label(root,"Status",editWork!=null?"Rendering terrain…":editCompare?"LAST SAVED VERSION":editMessage,19,OzUi.Amber).At(left+444,1028,OzH.L,true,w-680);
            statusText.graphic.raycastTarget=false;
            Label(root,editCompare?"":retouch.Access+"    |    "+retouch.Report,20,1058,1480,17,retouch.Warning?OzUi.Amber:OzUi.Ink2);
            EditButton(root,"EDIT GAME MAP",1690,1007,216,()=>{
                if(retouch.Dirty)editDialog="Switch map?";
                else OpenGameMapGallery();
            },enabled:!editCompare && editWork==null,tip:"Open a game map as a new draft.");
            hoverBox.transform.SetAsLastSibling();
            if(editDialog=="Select map")DrawOnlineGallery(editingGameMap:true);
            else if(editDialog!="")EditModal();
        }

        OzText hoverText,statusText;
        GameObject hoverBox;
        RectTransform EditButton(Transform parent,string title,float x,float y,float width,Action action,
            bool primary=false,bool enabled=true,bool selectedChoice=false,string tip=null,string icon=null,OzPortfolioMap.Detail resource=null,string model=null)
        {
            var rect=Sheet(parent,title,x,y,width,resource==null&&model==null?44:72,selectedChoice?new Color32(76,53,97,255):primary?new Color32(93,61,126,255):icon!=null?StudioPanel:StudioRaised);
            var face=rect.GetComponent<Image>();face.raycastTarget=true;
            if(title=="PORTFOLIO")face.color=new Color32(255,218,73,255);
            var control=rect.gameObject.AddComponent<Button>();
            control.targetGraphic=face;control.interactable=enabled;
            var colors=control.colors;
            colors.highlightedColor=new Color(1.48f,1.48f,1.52f);
            colors.selectedColor=Color.white;
            colors.fadeDuration=.07f;
            control.colors=colors;
            control.onClick.AddListener(()=>PortfolioAction(action));
            Color ink=title=="PORTFOLIO"?StudioBase:!enabled?OzUi.Muted:selectedChoice?StudioAccent:StudioText;
            if(icon!=null)
            {
                var symbol=Hud.Node("Symbol",rect).gameObject.AddComponent<RetouchIcon>();
                symbol.rectTransform.TL((width-30)*.5f,7,30,30);
                symbol.kind=icon;symbol.color=ink;symbol.raycastTarget=false;
            }
            else
            {
                bool tile=resource!=null;
                if(tile)
                {
                    if(!resourceIcons.TryGetValue(resource.Code,out var texture))
                        resourceIcons[resource.Code]=texture=OzPortfolioKit.Preview.DetailIcon(resource);
                    if(texture)
                    {
                        var preview=Hud.Node("Sample",rect).gameObject.AddComponent<RawImage>();
                        preview.texture=texture;preview.raycastTarget=false;
                        preview.rectTransform.TL(4,4,64,64);
                    }
                }
                if(model!=null)Portrait(rect,model,4,6,60,editTeam==2?Team.Blue:editTeam==1?Team.Red:Team.Neutral,false);
                var text=Hud.Label(rect,"Caption",model==null?title:title.Replace(" ","\n"),width<100||tile||model!=null?16:18,ink);
                text.FillParent(OzH.C,tile||model!=null?68:4,0,4,0);text.graphic.raycastTarget=false;
            }
            tip??=title switch
            {
                "FIX" or "Scan area"=>"Scan a rectangle for short ends, duplicate roads and missing repair cranes.",
                "Scan whole map" or "Whole map"=>"Scan the entire map again. This replaces the report without changing the map.",
                "Rescan area"=>"Update the report for the same area. You decide which changes to apply.",
                "Locate"=>"Show this issue and its proposed fix on the map without changing it.",
                "Fix"=>"Apply this fix only. Other suggestions stay available.",
                "Select section"=>"Click a route between turns or intersections. Click again to deselect it.",
                "Select all" or "Select none"=>"Update checkboxes on every page. The map stays unchanged.",
                "<"=>"Previous item or page.",
                ">"=>"Next item or page.",
                "Span"=>"Drag between two banks to create a bridge. Start on its deck to extend it.",
                "Fill water"=>"Drag a rectangle to fill clear ground with shallow water.",
                "Dress area"=>"Drag to decorate open tiles with a mix or a single resource at the selected density.",
                "Clear area"=>"Remove painted details in a rectangle. Keep naturally generated scenery.",
                "Tile"=>"Click a palette item to pick it up as a one-tile brush. Drag to paint.",
                "Move detail"=>"Drag a painted resource from its base to a free tile.",
                "Hot lava" or "Crust" or "Clear lava"=>TerrainHelp(title),
                "Lift detail"=>"E   Remove only painted details. Preserve other terrain.",
                "Thin forest"=>"Brush over the forest to remove trees and keep the terrain.",
                "Bridge"=>"Click a bridge to change its condition. Drag along the bank to move the crossing.",
                "Move road"=>"Drag a straight section sideways. Amber shows its old position, mint its destination.",
                "Draw road"=>"Drag to lay a two-tile road. E switches to the road eraser.",
                "Erase road"=>"E   Click to erase the highlighted road section. Keep junctions and approaches.",
                "Move object"=>"Drag to a new position. Only "+Category.ToLowerInvariant()+" can be moved.",
                "Remove"=>"Click to remove an item. Only "+Category.ToLowerInvariant()+" can be removed.",
                "Place"=>"Drag from the palette to place an item. A red cross marks an invalid drop.",
                "Move group"=>"Drag any rock to move its entire connected group. Water and occupied cells are skipped.",
                "Add rocks"=>"Drag a rectangle. Rocks fill free ground and follow existing shores.",
                "Slow water" when Painting=>SurfaceTip,
                "Slow water"=>"Fill a rectangle with shallow water. Use Paint for freehand strokes.",
                "Dry ground"=>"Drain shallow water inside a rectangle. Deep water remains.",
                "PAINT"=>"Freehand water and rocks, eraser, multiple selection, wand and rotation.",
                "GRID" or "Borders"=>"Move a border and its opposite or rebuild all territories at once.",
                "LAND"=>"Draw and move roads, fill rectangles, move rocks or edit bridges.",
                "PLACE"=>"Choose an item and owner, then click a clear tile. Mirror places the opposite team too.",
                "Rocks"=>"K   Paint rocks on clear ground. Roads, water and occupied tiles are protected.",
                "Eraser"=>"E   Restore ground in this category only.",
                "Forest"=>CategoryTips[14],
                "Box"=>"M   Select a rectangle in this category. Drag inside the selection to move it.",
                "Wand"=>"W   Click a tile to select the connected area in this category.",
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
            if(icon!=null)tip=title+(tip==null?"":"     "+tip);
            if(tip!=null&&hoverBox)AddLobbyTip(rect,hoverText,tip,hoverBox);
            return rect;
        }
        int brushWidth=3,brushHeight=3,columns=3,rows=3;
        bool multiple;
        HashSet<P> terrainPick=new();
        void ToggleMirror()
        {
            editMirror=!editMirror;
            terrainPick.Clear();
            roadReport.SetMirror(retouch,editMirror);
            reportPage=0;
            if(editTool=="Scan area")ShowReportSelection();
        }
        void ChangeTab(int tab)
        {
            cameraTool=CameraTool.Edit;editTab=tab;editTool=EditTools[tab][0];editTeam=editKind=0;
            editType=Category switch{"Cannons"=>1,"Vehicles"=>2,"Robots"=>3,"Buildings"=>4,_=>0};
            ClearRoads();terrainPick.Clear();editMessage="";
            if(tab==5&&retouch.Grid.planet=="volcanic")editTool="Hot lava";
            if(tab==15){brushWidth=brushHeight=1;linkedBrush=true;}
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
                    ()=>ApplyEdit(()=>retouch.Regrid(columns,rows,editMirror)),true,columns*rows is >=3 and <=64,
                    tip:"Replace all boundaries. Keep one flag per non-fort zone. Undo restores the previous grid.");
                Hud.Label(panel,"Grid hint","Drag across a divider to move it and its opposite. Fort footprints must stay inside one zone.\n\nRebuild replaces the entire grid. Missing flags move to free, reachable ground.",21,OzUi.Ink2).Body(16,419,364);
                return;
            }
            if(Freehand)
            {
                BrushSettings(panel);
            }
            else
            {
                EditButton(panel,"Multiple",15,322,181,()=>multiple=!multiple,multiple);
                EditButton(panel,"Deselect",202,322,181,terrainPick.Clear);
                Label(panel,terrainPick.Count+" tiles selected",16,391,366,21,OzUi.Ink);
                int i=0;
                foreach(string action in new[]{"Grow","Rotate","Erase"})
                    EditButton(panel,action,15+i++*125,430,119,()=>Shape(action),enabled:terrainPick.Count!=0);
                Hud.Label(panel,"Select hint","Box selects only "+(editTab==5?SurfaceName:Category.ToLowerInvariant())+". Wand picks one connected area. Use Multiple to combine picks.\n\nDrag a selection to move it.\nW  Wand     M  Box     R  Rotate\nG  Grow     Del  Erase",20,OzUi.Ink2).Body(17,514,364);
            }
        }
        void ResizeBrush(int delta)
        {
            brushWidth=Mathf.Clamp(brushWidth+delta,1,retouch.Grid.width);
            brushHeight=Mathf.Clamp(brushHeight+delta,1,retouch.Grid.height);
            if(linkedBrush)brushWidth=brushHeight=Math.Min(brushWidth,brushHeight);
            PortfolioRefresh();
        }
        Slider SliderRow(RectTransform panel,string title,int y,int max,out OzText value,string tip)
        {
            Label(panel,title,20,y,173,19,OzUi.Ink2);
            value=Hud.Label(panel,title+" value","",19,StudioText).Body(286,y,102);
            var track=Sheet(panel,title,22,y+26,352,34,StudioPanel);
            track.GetComponent<Image>().raycastTarget=true;
            Sheet(track,"Rail",0,15,352,4,new Color32(86,89,101,255));
            var fill=Sheet(track,"Amount",0,15,352,4,StudioAccent);
            var area=Sheet(track,"Thumb area",8,0,336,34,Color.clear);
            var thumb=Sheet(area,"Handle",0,0,16,34,StudioText);
            thumb.GetComponent<Image>().raycastTarget=true;
            var slider=track.gameObject.AddComponent<Slider>();
            slider.minValue=1;slider.maxValue=max;slider.wholeNumbers=true;
            slider.handleRect=thumb;slider.fillRect=fill;slider.targetGraphic=thumb.GetComponent<Image>();
            thumb.pivot=fill.pivot=Vector2.one*.5f;
            thumb.sizeDelta=new Vector2(16,-12);thumb.anchoredPosition=Vector2.zero;
            fill.sizeDelta=new Vector2(0,-29);fill.anchoredPosition=Vector2.zero;
            track.gameObject.AddComponent<RetouchWheel>().step=delta=>slider.value+=delta;
            AddLobbyTip(track,hoverText,tip,hoverBox);
            return slider;
        }
        void TerrainOptions(RectTransform panel)
        {
            var planet=retouch.Grid.planet;
            string[] modes=planet switch
            {
                "arctic"=>new[]{"Slow water","Ice","Thaw"},
                "volcanic"=>new[]{"Hot lava","Crust","Clear lava"},
                "jungle"=>new[]{"Slow water","Ravine","Fill ravine"},
                _=>new[]{"Slow water"}
            };
            for(int i=0;i<modes.Length;i++)
            {
                string mode=modes[i];
                string title=mode=="Slow water"&&planet=="jungle"?"Marsh":mode;
                EditButton(panel,title,18+i*123,522,118,()=>{
                    cameraTool=CameraTool.Edit;editTool=mode;terrainPick.Clear();editMessage="";
                },selectedChoice:editTool==mode,tip:TerrainHelp(mode));
            }
            string hint=TerrainHelp(editTool);
            Hud.Label(panel,"Biome tool",hint,19,OzUi.Ink2).Body(20,602,358);
            if(Freehand)Hud.Label(panel,"Brush keys","Ctrl + wheel   Brush size      E   Erase",18,StudioAccent).Body(20,820,358);
        }
        static string TerrainHelp(string mode)=>mode switch
        {
            "Ice"=>"Paint fresh ice on clear land or water. Vehicles can cross it, crack it and break through during play.",
            "Thaw"=>"Brush over painted ice to restore shallow water.",
            "Ravine"=>"Drag a strip 4 to 13 tiles wide. Both slopes follow the strip. A ravine blocks passage.",
            "Fill ravine"=>"Click a ravine to restore the ground across its connected floor and slopes.",
            "Crust" or "Hot lava"=>"Paint lava or change its surface. Normal routes avoid both kinds. Ordered robots can enter under the lava rule.",
            "Clear lava"=>"Restore dry ground on lava tiles only.",
            "Eraser"=>"Restore dry ground under shallow water or painted ice.",
            _=>"Drag to paint shallow water. Robots move at 70% speed. Ordinary ground vehicles cannot cross."
        };
        void BrushSettings(RectTransform panel)
        {
            Label(panel,"Brush size",20,210,354,21,StudioText);
            Slider widthSlider=null,heightSlider=null;
            OzText wValue=null,hValue=null;
            var preview=Hud.Node("Brush footprint",panel).gameObject.AddComponent<RetouchIcon>();
            preview.kind="Footprint";preview.color=StudioAccent;preview.raycastTarget=false;
            void UpdateBrush()
            {
                widthSlider.SetValueWithoutNotify(brushWidth);heightSlider.SetValueWithoutNotify(brushHeight);
                wValue.Set(brushWidth==1?"1 tile":brushWidth+" tiles");hValue.Set(brushHeight==1?"1 tile":brushHeight+" tiles");
                float unit=Mathf.Min(15,132f/Math.Max(brushWidth,brushHeight));
                float w=unit*brushWidth,h=unit*brushHeight;
                preview.rectTransform.TL(200-w/2,582-h/2,w,h);
                if(activePointer){activePointer.brushWidth=brushWidth;activePointer.brushHeight=brushHeight;}
            }
            Slider Row(string title,int y,int max,out OzText value)
            {
                var slider=SliderRow(panel,title,y,max,out value,"Drag or scroll to adjust "+title.ToLowerInvariant()+" in tiles.");
                void Set(float n)
                {
                    if(linkedBrush)brushWidth=brushHeight=Mathf.Min((int)n,retouch.Grid.width,retouch.Grid.height);
                    else if(title=="Width")brushWidth=(int)n;
                    else brushHeight=(int)n;
                    UpdateBrush();
                }
                slider.onValueChanged.AddListener(Set);
                return slider;
            }
            widthSlider=Row("Width",258,retouch.Grid.width,out wValue);
            heightSlider=Row("Height",335,retouch.Grid.height,out hValue);
            EditButton(panel,linkedBrush?"Linked dimensions":"Independent dimensions",20,424,360,()=>{
                linkedBrush=!linkedBrush;
                if(linkedBrush)brushWidth=brushHeight=Math.Min(brushWidth,retouch.Grid.height);
            },selectedChoice:linkedBrush,tip:"Link width and height for a round brush. Unlink to paint an ellipse.");
            if(editTab==5){UpdateBrush();preview.enabled=false;TerrainOptions(panel);return;}
            if(editTab==15)
            {
                UpdateBrush();preview.enabled=false;ResourcePalette(panel,true);return;
            }
            Sheet(panel,"Brush sample",21,496,358,172,StudioBase);
            preview.transform.SetAsLastSibling();UpdateBrush();
            Hud.Label(panel,"Stroke hint",editTab==14?CategoryTips[14]:"Drag to paint. Release to finish a stroke. Eraser restores ground in this category.",19,OzUi.Ink2).Body(20,698,354);
            Hud.Label(panel,"Keys","Ctrl + wheel    Brush size\n[   ]    Smaller / larger     E    Eraser",18,StudioAccent).Body(20,820,354);
        }
        void ResourcePalette(RectTransform panel,bool manual)
        {
            int y=manual?486:350;
            Label(panel,retouch.Grid.planet.ToUpperInvariant()+"   /   "+(manual?"Tile brushes":"Area decoration"),20,y,366,19,StudioText);
            if(!manual)EditButton(panel,"Biome mix",20,y+44,358,()=>areaCode=0,selectedChoice:areaCode==0,
                tip:"Mix local resources using terrain noise. Drag a rectangle on the map.");
            var palette=retouch.Palette;
            for(int i=0;i<palette.Length;i++)
            {
                var item=palette[i];
                int x=20+i%2*182,top=y+(manual?46:102)+i/2*82;
                EditButton(panel,item.Label,x,top,174,()=>{
                    if(!manual){areaCode=item.Code;return;}
                    tileCode=item.Code;brushWidth=brushHeight=1;linkedBrush=true;
                    cameraTool=CameraTool.Edit;editTool="Tile";editMessage="";
                },selectedChoice:manual?editTool=="Tile"&&tileCode==item.Code:areaCode==item.Code,
                tip:manual?"Use "+item.Label+" as a one-tile brush. Drag to paint a trail.":"Scatter "+item.Label+" on clear tiles in the rectangle.",resource:item);
            }
            Hud.Label(panel,"Resource hint",manual?"Pick a resource, then click or drag.\nE   Lift details     Ctrl + wheel   Size":
                "Drag over open land to decorate it. Roads, water and buildings stay clear.",18,OzUi.Ink2).Body(20,manual?790:714,363);
        }
        void AreaSettings(RectTransform panel)
        {
            if(editTool=="Clear area")
            {
                Hud.Label(panel,"Clear hint","Drag a rectangle to remove painted details. Natural scenery and playable objects stay in place.",19,OzUi.Ink2).Body(20,216,360);
                return;
            }
            var control=SliderRow(panel,"Density",228,100,out var value,"Drag or scroll to set the share of open tiles to decorate.");
            control.SetValueWithoutNotify(density);
            void Show(int n){density=n;value.Set(n+"%");}
            Show(density);control.onValueChanged.AddListener(n=>Show((int)n));
            ResourcePalette(panel,false);
        }
        void BuildCategoryRail()
        {
            var rail=Sheet(root,"Categories",8,78,58,914,StudioPanel);
            int i=0;
            foreach(int index in new[]{0,1,3,5,14,6,4,8,7,9,10,2,11,12,13,15})
            {
                if(index==14&&retouch.Grid.planet!="jungle")continue;
                int y=12+55*i++;
                EditButton(rail,Categories[index],5,y,48,()=>{ChangeTab(index);editWide=false;},
                    enabled:!editCompare,selectedChoice:editTab==index,tip:index==5?SurfaceTip:CategoryTips[index],icon:Categories[index]);
                if(editTab==index)Sheet(rail,"Active",0,y+6,3,32,StudioAccent);
            }
        }
        void BuildEditTools()
        {
            var panel=Sheet(root,"Properties",74,78,400,914,StudioPanel);
            Label(panel,editTab==5?"Terrain  /  "+retouch.Grid.planet:Category,20,20,362,26,StudioText);
            Sheet(panel,"Divider",18,64,364,1,StudioRaised);
            string toolCaption=editTool=="Tile"?"Brush   /   "+retouch.Palette.First(p=>p.Code==tileCode).Label:editTool;
            if(editTab==5&&retouch.Grid.planet=="jungle"&&editTool=="Slow water")toolCaption="Marsh";
            Label(panel,cameraTool==CameraTool.Edit?toolCaption:cameraTool.ToString(),20,147,360,20,StudioAccent);
            var options=editTab==5&&retouch.Grid.planet=="volcanic"?new[]{"Hot lava","Clear lava","Box","Wand"}:EditTools[editTab];
            var toolRow=Hud.Node("Tools",panel).TL(16,84,options.Length*61-6,44);
            for(int i=0;i<options.Length;i++)
            {
                string name=options[i];
                EditButton(toolRow,name,i*61,0,55,()=>{
                    if(Painting&&name is "Hot lava" or "Clear lava" or "Slow water" or "Rocks" or "Eraser" or "Forest" or "Thin forest")terrainPick.Clear();
                    cameraTool=CameraTool.Edit;editTool=name;ClearRoads();editKind=0;editMessage="";
                    if(name=="Scan area")ShowReportSelection();
                    if(name=="Place")editTeam=0;
                    if(name=="Starting slots"||name=="Fort turrets")editTeam=1;
                },selectedChoice:editTool==name&&cameraTool==CameraTool.Edit,icon:name);
            }
            if(editTool=="Move detail")
            {
                Hud.Label(panel,"Drag resource","Drag a painted detail by its base to an empty tile. Water, buildings and other details stay protected.",19,OzUi.Ink2).Body(20,211,362);
                ResourcePalette(panel,true);return;
            }
            if(editTool is "Ravine" or "Fill ravine"){TerrainOptions(panel);return;}
            if(editTool=="Span")
            {
                EditButton(panel,"Intact",18,340,175,()=>brokenSpan=false,selectedChoice:!brokenSpan,tip:"Build an intact bridge.");
                EditButton(panel,"Destroyed",201,340,175,()=>brokenSpan=true,selectedChoice:brokenSpan,tip:"Start broken. Scan for missing repair cranes.");
            }
            if(editTool is "Dress area" or "Clear area"){AreaSettings(panel);return;}
            if(editTab==4||Painting&&(Freehand||editTool is "Box" or "Wand")){PaintTools(panel);return;}
            string hint=editTool switch{
                "Scan area"=>"Find stray roads, duplicate lanes, missing cranes and misplaced cannons.",
                "Select section"=>"Click one or more straight sections. Click again to deselect. Intersections stay in place.",
                "Bridge"=>"Click to destroy or restore. Drag sideways to a matching span. Check crane access.",
                "Span"=>"Drag from bank to bank to build a bridge. Start on a deck and drag along it to extend. Maximum 34 tiles.",
                "Fill water"=>"Drag a rectangle to fill clear ground with shallow water.",
                "Move object"=>CategoryTips[editTab],
                "Move group"=>"Drag rocks to a new location. Water and obstacles trim the group.",
                "Remove"=>"Remove only "+Category.ToLowerInvariant()+". Other categories stay protected.",
                "Draw road"=>"Drag to draw a road with a square turn. Press E to erase a section or Ctrl Z to undo the whole drawing.",
                "Erase road"=>"Hover to preview. Click to erase the highlighted section. Junctions stay in place. Ctrl Z restores the last edit.",
                "Move road"=>"Drag a straight section sideways. Connections use square corners.",
                "Add rocks"=>"Draw a box. Rocks adapt to water, roads and occupied tiles.",
                "Slow water"=>"Draw shallow water on unused ground. Vehicles cannot cross it.",
                "Dry ground"=>"Draw a box to drain shallow water.",
                _=>"Drag an object or connected rock group. Keep forts and flags in their territory."
            };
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
            if(editTool is "Move road" or "Draw road")
                EditButton(panel,"Erase road   /   E",15,384,369,()=>{
                    ClearRoads();editTool="Erase road";cameraTool=CameraTool.Edit;
                },tip:"Click a highlighted stretch to restore bare ground.");
            if(editTool=="Select section")
            {
                EditButton(panel,"REMOVE SELECTED ("+editCells.Count+")",15,335,369,
                    ()=>ApplyEdit(()=>Surface(()=>retouch.Clear(editCells))),true,editCells.Count!=0);
                EditButton(panel,"CLEAR SELECTION",15,396,369,()=>{ClearRoads();editMessage="";});
            }
            if(editTool=="Place")
            {
                var items=Choices();
                bool army=editType is 1 or 2 or 3;
                if(army)
                    for(int i=0;i<Owners.Length;i++)
                    {
                        int team=i;
                        EditButton(panel,Owners[i].ToUpperInvariant(),15+i*125,203,119,()=>editTeam=team,
                            selectedChoice:editTeam==team,tip:"Set the owner of new "+Category.ToLowerInvariant()+".");
                    }
                for(int i=0;i<items.Length;i++)
                {
                    int index=i;
                    string item=items[i],caption=UnitName(item);
                    void SelectModel(){editKind=index;cameraTool=CameraTool.Edit;}
                    var card=EditButton(panel,caption,15+(i%2)*187,(army?276:203)+(i/2)*82,181,
                        SelectModel,selectedChoice:i==editKind,
                        tip:caption+"   Drag onto the map or select and click a clear tile. A red cross marks an invalid drop.",
                        model:army?item:null);
                    var drag=card.gameObject.AddComponent<OzDragItem>();
                    drag.target=()=>activePointer;
                    drag.select=SelectModel;
                    drag.finished=PortfolioRefresh;
                }
                hint="Drag a model onto the map, or select it and click to place. A red cross marks a blocked tile.";
            }
            if(editTool is "Starting slots" or "Fort turrets")
            {
                for(int i=0;i<4;i++)
                {
                    int slot=i;
                    EditButton(panel,"Slot "+(i+1),15+i*94,320,87,()=>editSlot=slot,editSlot==slot);
                }
                var choices=Choices();
                var choice=choices[editKind];
                EditButton(panel,"<",15,383,51,()=>editKind=(editKind+choices.Length-1)%choices.Length);
                Label(panel,UnitName(choice),78,395,247,19,OzUi.Ink);
                EditButton(panel,">",332,383,52,()=>editKind=(editKind+1)%choices.Length);
                for(int i=0;i<3;i++)
                {
                    int team=i;
                    EditButton(panel,Owners[i].ToUpperInvariant(),15+i*125,446,119,()=>editTeam=team,
                        editTeam==team,team!=0);
                }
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
                hint="Custom slots replace original deployment. Empty clears the selected slot.";
            }
            if(editTool!="Scan area")
            {
                int top=editTool switch
                {
                    "Place"=>630,
                    "Starting slots" or "Fort turrets"=>682,
                    "Select section" or "Owner"=>486,
                    _=>221
                };
                Hud.Label(panel,"Tool hint",hint,19,OzUi.Ink2).Body(18,top,362);
            }
            if(editTool!="Scan area")Hud.Label(panel,"Camera keys","Wheel: zoom    Space + drag: pan\nRight drag: orbit in 3D",16,OzUi.Muted).Body(18,776,362);
        }
        void LessonTools()
        {
            // Preview the real controls without changing the player's active tool or selection.
            var previous=(editTab,editTool,editType,editKind,editTeam,cameraTool);
            try
            {
                int tab=Lessons[lesson].tab;
                if(tab>=0)
                {
                    editTab=tab;
                    editTool=tab==5&&retouch.Grid.planet=="volcanic"?"Hot lava":EditTools[tab][0];
                    editType=tab==11?2:0;
                    editKind=editTeam=0;
                    cameraTool=CameraTool.Edit;
                }
                BuildCategoryRail();
                BuildEditTools();
            }
            finally{(editTab,editTool,editType,editKind,editTeam,cameraTool)=previous;}
        }
        void TutorialOverlay()
        {
            var step=Lessons[lesson];
            string path=step.target=="Mirror"?(editMirror?"MIRROR ON":"MIRROR"):step.target;
            var target=root.Find(path) as RectTransform;
            if(!target)target=(RectTransform)root.Find("Categories");
            // Resolve the live bounds after creating this step's tools, including the
            // planet-specific rail. The transparent shield also blocks wheel events.
            var shield=Hud.Img(root,"Tour input shield",Color.clear);
            shield.rectTransform.Fill();
            shield.raycastTarget=true;
            var corners=new Vector3[4];
            Rect BoundsOf(RectTransform rt)
            {
                rt.GetWorldCorners(corners);
                var a=root.InverseTransformPoint(corners[1]);
                return new Rect(a.x-root.rect.xMin,root.rect.yMax-a.y,rt.rect.width,rt.rect.height);
            }
            var b=BoundsOf(target);
            var shade=new Color32(9,11,21,65);
            Sheet(root,"Tour top",0,0,1920,b.yMin,shade);
            Sheet(root,"Tour bottom",0,b.yMax,1920,1080-b.yMax,shade);
            Sheet(root,"Tour left",0,b.y,b.x,b.height,shade);
            Sheet(root,"Tour right",b.xMax,b.y,1920-b.xMax,b.height,shade);
            var gold=new Color32(255,218,73,255);
            void Ring(Rect bounds,string name)
            {
                var outline=Sheet(root,name,bounds.x-5,bounds.y-5,bounds.width+10,bounds.height+10,Color.clear);
                Hud.Border(outline,gold,4);
            }
            Ring(b,"Tour focus");
            if(step.tab>=0&&root.Find("Categories/"+Categories[step.tab]) is RectTransform icon)
                Ring(BoundsOf(icon),"Tour category");
            const int w=550,h=298;
            bool side=b.xMax<=480;
            float x=side?506:Mathf.Clamp(b.center.x-w*.5f,502,1900-w);
            float y=side?Mathf.Clamp(b.center.y-h*.5f,95,970-h):b.y<78?92:b.y-h-22;
            var card=Sheet(root,"Tour card",x,y,w,h,StudioPanel);
            Hud.Border(card,StudioRaised,2);
            Sheet(card,"Leading edge",0,0,5,h,StudioAccent);
            Label(card,"MAP EDITOR    /    "+(lesson+1)+" OF "+Lessons.Length,24,17,395,17,StudioAccent);
            Label(card,step.title,24,50,510,26,StudioText);
            Hud.Label(card,"Instruction",step.message,20,StudioText).Body(24,93,w-47);
            for(int i=0;i<Lessons.Length;i++)
                Sheet(card,"Progress",24+i*38,215,34,4,i<=lesson?StudioAccent:StudioRaised);
            EditButton(card,"SKIP",22,235,105,FinishLessons,tip:"Close the tour. Tutorial opens it again.");
            EditButton(card,"BACK",241,235,127,()=>lesson--,enabled:lesson>0);
            EditButton(card,lesson+1==Lessons.Length?"FINISH":"NEXT",379,235,148,()=>{
                if(lesson+1==Lessons.Length)FinishLessons();else lesson++;
            },true);
        }
        void EditModal()
        {
            if(editDialog=="Tutorial"){TutorialOverlay();return;}
            var panel=PortfolioPanel(editDialog,460,333,1000,386,true);
            EditButton(panel,"CANCEL",508,302,200,()=>editDialog="");
            if(editDialog=="Reset map?")
            {
                Hud.Label(panel,"Reset warning","Return to the last saved version of "+retouch.Baseline.title+"?\n\nAll unsaved edits and the entire Undo and Redo history will be lost. The saved map will stay unchanged.",23,StudioText).Body(33,82,925);
                EditButton(panel,"RESET MAP",727,302,231,ResetDraft,true);
                return;
            }
            if(editDialog=="Switch map?")
            {
                Label(panel,"Opening another map will discard unsaved changes. Cancel to save first.",33,104,930,22,OzUi.Ink);
                EditButton(panel,"SELECT MAP",727,302,231,OpenGameMapGallery,true);
                return;
            }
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

    internal sealed class RetouchWindowKeys : MonoBehaviour
    {
        public Func<KeyCode,bool,bool,bool> dispatch;
        readonly HashSet<KeyCode> held=new();
        void OnApplicationFocus(bool focused){if(!focused)held.Clear();}
        void OnGUI()
        {
            var e=Event.current;
            if(e.type==EventType.KeyUp){held.Remove(e.keyCode);return;}
            if(e.type!=EventType.KeyDown||e.alt||e.keyCode==KeyCode.None||!held.Add(e.keyCode))return;
            if(dispatch(e.keyCode,e.control,e.shift))e.Use();
        }
    }

    internal sealed class RetouchWheel : MonoBehaviour,IScrollHandler
    {
        internal Action<int> step;
        public void OnScroll(PointerEventData e)=>step(e.scrollDelta.y>0?1:-1);
    }

    // Stroked symbols on a 24-unit canvas. Keep controls independent of OS icon fonts.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class RetouchIcon : MaskableGraphic
    {
        internal string kind;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect=rectTransform.rect;
            Vector2 Point(float x,float y)=>Rect.NormalizedToPoint(rect,new Vector2(x/24,1-y/24));
            void Segment(Vector2 a,Vector2 b)
            {
                var n=Vector2.Perpendicular((b-a).normalized)*1.12f;
                int i=mesh.currentVertCount;
                foreach(var v in new[]{a+n,a-n,b-n,b+n})mesh.AddVert(v,color,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
            void Path(params int[] p)
            {
                for(int n=2;n<p.Length;n+=2)Segment(Point(p[n-2],p[n-1]),Point(p[n],p[n+1]));
            }
            void Box(int x,int y,int w,int h)=>Path(x,y,x+w,y,x+w,y+h,x,y+h,x,y);
            void Ring(float x,float y,float a,float b)
            {
                Vector2 At(float t)=>Point(x+a*Mathf.Cos(t),y+b*Mathf.Sin(t));
                for(int i=0;i<32;i++)Segment(At(i*Mathf.PI/16),At((i+1)*Mathf.PI/16));
            }
            void Plus(){Path(12,6,12,18);Path(6,12,18,12);}
            switch(kind)
            {
                case "Footprint":
                    mesh.AddVert(rect.center,color,Vector2.zero);
                    for(int i=0;i<=48;i++)
                    {
                        float t=i*Mathf.PI/24;
                        mesh.AddVert(Point(12+12*Mathf.Cos(t),12+12*Mathf.Sin(t)),color,Vector2.zero);
                        if(i>0)mesh.AddTriangle(0,i,i+1);
                    }
                    break;
                case "Quick fixes":case "Scan area":
                    Path(2,9,2,3,8,3);Path(16,3,22,3,22,9);Path(2,15,2,21,8,21);Path(16,21,22,21,22,15);Path(5,12,19,12);break;
                case "Roads":Path(3,22,8,2);Path(21,22,16,2);Path(12,3,12,8);Path(12,13,12,20);break;
                case "Hot lava":case "Water":case "Slow water":
                    Path(12,2,5,12,5,17,9,21,15,21,19,17,19,12,12,2);Path(9,14,9,16,12,18);break;
                case "Rocks":case "Add rocks":
                    Path(2,19,3,10,9,4,16,6,22,16,20,20,2,19);Path(3,10,12,12,16,6);Path(12,12,14,20);break;
                case "Bridges":case "Bridge":case "Span":
                    Path(1,14,23,14);Path(5,21,5,3);Path(19,21,19,3);Path(1,10,5,5,9,9,15,9,19,5,23,10);break;
                case "Territories":case "Borders":Box(3,3,18,18);Path(10,3,10,21);Path(3,11,10,11);Path(10,15,21,15);break;
                case "Flags":Path(5,22,5,3,13,3,14,5,21,5,21,14,14,14,13,12,5,12);break;
                case "Forts":case "Fort turrets":
                    Path(3,4,3,21,21,21,21,4,17,4,17,9,14,9,14,4,10,4,10,9,7,9,7,4,3,4);Box(10,15,4,6);break;
                case "Buildings":Path(3,21,3,3,7,3,7,12,14,7,14,12,21,7,21,21,3,21);Path(7,16,11,16);Path(14,16,18,16);break;
                case "Cannons":Ring(10,14,6,6);Path(13,9,19,3,22,6,16,12);Path(2,20,20,20);break;
                case "Robots":Box(3,6,18,13);Path(12,6,12,1);Path(8,10,8,14);Path(16,10,16,14);Path(9,16,15,16);break;
                case "Vehicles":case "Starting slots":
                    Path(2,17,2,11,6,11,9,6,16,6,19,11,22,11,22,17,2,17);Ring(6,18,2,2);Ring(18,18,2,2);break;
                case "Supplies":Box(3,7,18,14);Path(8,7,8,3,16,3,16,7);Path(9,14,15,14);Path(12,11,12,17);break;
                case "Tiles":Box(2,2,8,8);Box(14,2,8,8);Box(2,14,8,8);Box(14,14,8,8);break;
                case "Tile":Path(3,14,11,14,11,22,3,22,3,14);Path(9,13,17,3,21,6,12,16);break;
                case "Dress area":case "Decor":Path(4,21,19,6,16,3,1,18,4,21);Path(5,3,5,9);Path(2,6,8,6);Path(18,13,18,21);Path(14,17,22,17);break;
                case "Forest":case "Thin forest":Path(12,2,4,12,8,12,3,18,21,18,16,12,20,12,12,2);Path(12,18,12,23);break;
                case "Edit":Path(4,3,20,13,13,14,17,21,14,22,10,15,5,20,4,3);break;
                case "Move detail":case "Pan":case "Move group":case "Move object":case "Move road":
                    Path(2,12,22,12);Path(12,2,12,22);Path(6,8,2,12,6,16);Path(18,8,22,12,18,16);Path(8,6,12,2,16,6);Path(8,18,12,22,16,18);break;
                case "Orbit":Ring(12,12,10,5);Ring(12,12,5,10);break;
                case "Rename":case "Draw road":Path(3,21,4,16,17,3,21,7,8,20,3,21);Path(14,6,18,10);break;
                case "Undo":Path(9,3,3,9,9,15);Path(3,9,16,9,20,13,20,20);break;
                case "Redo":Path(15,3,21,9,15,15);Path(21,9,8,9,4,13,4,20);break;
                case "Reset":Path(4,3,4,10,11,10);Path(4,10,8,5,14,4,19,7,21,13,18,19,12,21,6,18);break;
                case "Box":case "Select section":
                    Path(3,9,3,3,9,3);Path(15,3,21,3,21,9);Path(3,15,3,21,9,21);Path(15,21,21,21,21,15);break;
                case "Wand":Path(3,21,14,10,11,7,1,18,3,21);Path(17,2,17,7);Path(18,10,23,10);Path(18,14,21,17);Path(10,2,13,5);break;
                case "Erase road":case "Clear lava":case "Lift detail":case "Clear area":case "Dry ground":case "Eraser":Path(2,14,14,2,22,10,11,21,9,21,2,14);Path(7,9,15,17);Path(9,21,22,21);break;
                case "Fill water":Path(2,13,11,4,19,12,10,21,2,13);Path(6,1,13,8);Ring(20,19,2,2);break;
                case "Owner":Ring(12,7,4,4);Path(4,21,4,17,8,14,16,14,20,17,20,21);break;
                case "Remove":Path(3,6,21,6);Path(9,3,15,3);Path(5,6,7,21,17,21,19,6);Path(12,9,12,18);break;
                default:Plus();break;
            }
        }
    }

    internal sealed class OzDragItem : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        internal Func<OzEditPointer> target;
        internal Action select,finished;
        public void OnBeginDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            e.eligibleForClick=false;
            select();
        }
        public void OnDrag(PointerEventData e)=>target()?.DropItem(e,false);
        public void OnEndDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            target()?.DropItem(e,true);
            finished();
        }
    }

    internal sealed class OzEditPointer : MonoBehaviour, IPointerDownHandler,IPointerUpHandler,IDragHandler,IScrollHandler,IPointerMoveHandler,IPointerEnterHandler,IPointerExitHandler
    {
        internal Func<P,P,bool,(RectInt footprint,string error)> inspect;
        internal Action<string> explain;
        internal RectInt footprint;
        internal bool showing,blocked,scanning;
        internal (P min,P max) ScanBounds
        {
            get
            {
                var a=Bounded(start);var b=Bounded(end);
                return (P.Min(a,b),P.Max(a,b)+P.one);
            }
        }
        internal HashSet<P> eraseCells;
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
        internal bool mirror,dry,orbit;
        internal HashSet<P> mask;
        internal Action<HashSet<P>> finish;
        internal readonly HashSet<P> stroke=new();
        readonly HashSet<P> dab=new();
        internal P last;
        internal bool brushCursor,arctic,gridTool;
        bool hidArrow;
        void RestoreArrow()
        {
            if(hidArrow)Cursor.visible=true;
            hidArrow=brushCursor=false;
        }
        void OnDisable()=>RestoreArrow();
        void OnApplicationFocus(bool focused){if(!focused)RestoreArrow();}
        public void OnPointerEnter(PointerEventData e)
        {
            if(mask!=null&&!readOnly&&!dragging&&!navigating)BrushAt(UV(e),false);
        }
        P Bounded(Vector2 uv)=>P.Min(P.Max(Tile(uv),P.zero),new P(width-1,height-1));
        void BrushAt(Vector2 uv,bool join)
        {
            var p=Bounded(uv);
            var tile=Tile(uv);
            if(tile!=p||uv.x<0||uv.x>1||uv.y<0||uv.y>1)
            {
                RestoreArrow();
                if(!join)stroke.Clear();
                RefreshMarks();return;
            }
            if(!brushCursor&&Cursor.visible&&Application.isFocused){hidArrow=true;Cursor.visible=false;}
            brushCursor=true;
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
            if(mask!=null&&!dragging&&!navigating&&!readOnly)BrushAt(UV(e),false);
        }
        public void OnPointerExit(PointerEventData e)
        {
            HideTarget();RestoreArrow();
            if(mask==null||dragging)return;
            stroke.Clear();RefreshMarks();
        }
        internal Action<P,P> apply;
        internal Action<Vector2> pan,rotate;
        internal Action<int> resizeBrush;
        internal List<ZMapData.Zone> territories;
        internal readonly Dictionary<P,Color32> changes=new();
        internal void Pending(ZMapData before,ZMapData after)
        {
            for(int i=0;i<after.classes.Length;i++)
            {
                int Art(ZMapData g)=>g.tiles?.Length==g.classes.Length?g.tiles[i]:0;
                if(before.classes[i]==after.classes[i]&&Art(before)==Art(after))continue;
                changes[new P(i%width,i/width)]=(ZClass)after.classes[i] switch
                {
                    ZClass.Water=>new Color32(40,157,200,234),
                    ZClass.Road=>new Color32(81,87,98,230),
                    _=>new Color32(115,223,174,207)
                };
            }
            var previous=before.objects.Select(o=>(o.x,o.y,o.kind,o.owner,o.health_percent)).ToHashSet();
            var current=after.objects.Select(o=>(o.x,o.y,o.kind,o.owner,o.health_percent)).ToHashSet();
            void Highlight(ZMapData.Obj o,Color32 tint)
            {
                foreach(var tile in OzMapRetouch.Bounds(o).allPositionsWithin)changes[tile]=tint;
            }
            foreach(var o in before.objects)if(!current.Contains((o.x,o.y,o.kind,o.owner,o.health_percent)))Highlight(o,new Color32(244,145,111,200));
            foreach(var o in after.objects)
                if(!previous.Contains((o.x,o.y,o.kind,o.owner,o.health_percent)))
                    Highlight(o,new Color32(107,237,196,230));
        }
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
        int pressFrame=-1;
        Vector2 pressPosition;
        internal void RecordPress(Vector2 position)
        {
            pressFrame=Time.frameCount;
            pressPosition=position;
        }
        Vector2 UV(PointerEventData e)=>UV(e.position,e.pressEventCamera);
        Vector2 UV(Vector2 screen,Camera camera)
        {
            var r=Image.rectTransform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(r,screen,camera,out var v);
            return Rect.PointToNormalized(r.rect,v);
        }
        P Tile(Vector2 uv)
        {
            var p=Rect.NormalizedToPoint(Image.uvRect,uv);
            if(view!=null)p=view.MapPointAt(p);
            return new P(Mathf.FloorToInt(p.x*width),Mathf.FloorToInt((1-p.y)*height));
        }
        public void OnPointerDown(PointerEventData e)
        {
            if(dragging||navigating)return;
            dragging=!readOnly&&e.button==PointerEventData.InputButton.Left&&Keyboard.current?.spaceKey.isPressed!=true;
            navigating=!dragging;
            if(navigating){RestoreArrow();stroke.Clear();}
            cameraButton=e.button;
            bool recorded=pressFrame==Time.frameCount&&e.button==PointerEventData.InputButton.Left&&
                RectTransformUtility.RectangleContainsScreenPoint(Image.rectTransform,pressPosition,e.pressEventCamera);
            previousScreen=recorded?pressPosition:e.position;
            start=end=UV(previousScreen,e.pressEventCamera);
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
            Navigate(e);
        }
        internal bool navigating;
        PointerEventData.InputButton cameraButton;
        Vector2 previousScreen;
        void Navigate(PointerEventData e)
        {
            if(!navigating||cameraButton!=e.button||previousScreen==e.position)return;
            var pos=UV(e);
            if(view!=null&&(cameraButton==PointerEventData.InputButton.Right||orbit&&cameraButton==PointerEventData.InputButton.Left))
                rotate(e.position-previousScreen);
            else Frame(Image.uvRect.center+(end-pos)*Image.uvRect.size,currentScale);
            previousScreen=e.position;
            end=pos;RefreshMarks();
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(navigating&&cameraButton==e.button)
            {
                // A short drag can arrive as just down and up within one input update.
                Navigate(e);navigating=false;return;
            }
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
            if(mask!=null&&Keyboard.current?.ctrlKey.isPressed==true)
                resizeBrush(e.scrollDelta.y>0?1:-1);
            else
            {
                var old=Image.uvRect;var uv=UV(e);
                float scale=Mathf.Clamp((e.scrollDelta.y>0?1.25f:.8f)*currentScale,1,8);
                Frame(Rect.NormalizedToPoint(old,uv)-(uv-Vector2.one*.5f)*old.size*(currentScale/scale),scale);
            }
            if(mask!=null&&!readOnly)BrushAt(UV(e),false);
            RefreshMarks();
        }
        int projectionRevision=-1;
        Vector2 origin,u,v;
        internal Vector2 Project(P p,bool overview=false)
        {
            Vector2 uv=new((p.x+.5f)/width,1-(p.y+.5f)/height);
            if(view!=null)
            {
                if(projectionRevision!=view.ViewRevision)
                {
                    projectionRevision=view.ViewRevision;
                    origin=view.MapPointAt(Vector2.zero);
                    u=view.MapPointAt(Vector2.right)-origin;
                    v=view.MapPointAt(Vector2.up)-origin;
                }
                var d=uv-origin;float det=u.x*v.y-u.y*v.x;
                uv=new Vector2((d.x*v.y-d.y*v.x)/det,(d.y*u.x-d.x*u.y)/det);
            }
            return overview?uv:(uv-Image.uvRect.min)/Image.uvRect.size;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OzEditMarks : MaskableGraphic
    {
        internal bool overview;
        internal OzEditPointer pointer;
        internal HashSet<P> selection;
        internal List<OzMapRetouch.Suggestion> repairs;
        internal P? advice;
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
                var v=pointer.Project(p,overview);
                if(overview)size=Mathf.Clamp(size*.35f,.85f,2);
                if(v.x<0||v.x>1||v.y<0||v.y>1)return;
                var q=Rect.NormalizedToPoint(r,v);
                Quad(q-Vector2.one*size,q+Vector2.one*size,tint);
            }
            Vector2 TilePoint(P p)=>r.min+Vector2.Scale(r.size,pointer.Project(p,overview));
            var originTile=TilePoint(P.zero);
            var dx=TilePoint(P.right)-originTile;
            var dy=TilePoint(P.up)-originTile;
            Vector2 Corner(int x,int y)=>originTile+(x-.5f)*dx+(y-.5f)*dy;
            void Line(Vector2 a,Vector2 b,float thickness,Color tint)
            {
                int i=mesh.currentVertCount;
                if(i>=65000)return;
                var n=Vector2.Perpendicular(b-a).normalized*(thickness*.5f);
                mesh.AddVert(a+n,tint,Vector2.zero);mesh.AddVert(b+n,tint,Vector2.zero);
                mesh.AddVert(b-n,tint,Vector2.zero);mesh.AddVert(a-n,tint,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
            if(pointer.changes.Count!=0)
            {
                float extent=Mathf.Max(1f,Vector2.Scale(pointer.Project(P.right,overview)-pointer.Project(P.zero,overview),r.size).magnitude*.52f);
                foreach(var pair in pointer.changes)Dot(pair.Key,pair.Value,extent);
            }
            if((pointer.view!=null||pointer.enabled)&&pointer.territories!=null)
            {
                // Use replay territory coordinates, including the perimeter, at any yaw.
                Color32 shade=pointer.arctic?AnalysisMap.ArcticBorder:AnalysisMap.Team(0);
                float weight=overview?1:pointer.gridTool?3:1.5f;
                void Border(Vector2 a,Vector2 b)
                {
                    Line(a,b,weight+2,new Color32(13,17,26,188));
                    Line(a,b,weight,shade);
                }
                foreach(var z in pointer.territories)
                {
                    var a=Corner(z.x,z.y);var b=Corner(z.x+z.w,z.y);
                    var c=Corner(z.x+z.w,z.y+z.h);var d=Corner(z.x,z.y+z.h);
                    Border(a,b);Border(a,d);
                    if(z.x+z.w==pointer.width)Border(b,c);
                    if(z.y+z.h==pointer.height)Border(c,d);
                }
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
            bool scanning=pointer.dragging&&pointer.scanning;
            if(selection!=null&&!scanning)
                foreach(var p in selection)Dot(p,OzUi.Amber,Mathf.Max(4,.4f*dx.magnitude));
            if(advice.HasValue&&!scanning)
            {
                var point=TilePoint(advice.Value);
                var radius=overview?7:22;
                foreach(var axis in new[]{Vector2.up,Vector2.right,Vector2.down,Vector2.left})
                {
                    var end=point+axis*radius;
                    var next=point+Vector2.Perpendicular(axis)*radius;
                    Line(end,next,overview?4:7,Color.black);
                    Line(end,next,overview?2:4,new Color32(255,218,73,255));
                }
                Dot(advice.Value,Color.black,5);
                Dot(advice.Value,Color.white,3);
            }
            if(repairs!=null&&!scanning)
            {
                void Footprint(P p,Color color)
                {
                    if(overview){Dot(p,color,6);return;}
                    var a=Corner(p.x,p.y);var b=a+2*dx;var c=b+2*dy;var d=a+2*dy;
                    void Edge(Vector2 u,Vector2 v)
                    {
                        Line(u,v,6,new Color(0,0,0,.8f));Line(u,v,3,color);
                    }
                    Edge(a,b);Edge(b,c);Edge(c,d);Edge(d,a);
                    var center=(a+c)*.5f;
                    Edge(center-dx*.4f,center+dx*.4f);Edge(center-dy*.4f,center+dy*.4f);
                }
                foreach(var row in repairs)
                {
                    Footprint(row.Cells[0],OzUi.Amber);
                    if(row.CanApply)Footprint(row.Cells[1],new Color32(71,255,190,255));
                }
            }
            if(routes!=null)for(int i=0;i<2;i++)foreach(var p in routes[i])Dot(p,i==0?new Color32(255,104,96,255):new Color32(96,196,255,255),3);
            if(pointer.showing)
            {
                if(pointer.eraseCells!=null&&!pointer.blocked)
                    foreach(var p in pointer.eraseCells)Dot(p,new Color32(255,97,88,228),Mathf.Max(4,.48f*dx.magnitude));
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
                float size=Mathf.Max(1.5f,.48f*dx.magnitude);
                foreach(var tile in pointer.stroke)
                    Dot(tile,pointer.dry?new Color(1,.73f,.25f,.52f):new Color(.14f,.85f,1,.42f),size);
                if(pointer.brushCursor&&!overview)
                {
                    int w=pointer.brushWidth,h=pointer.brushHeight;
                    var centre=TilePoint(pointer.last)-(w%2==0?dx*.5f:Vector2.zero)-(h%2==0?dy*.5f:Vector2.zero);
                    Vector2 At(float t)=>centre+dx*(.5f*w*Mathf.Cos(t))+dy*(.5f*h*Mathf.Sin(t));
                    void Outline(float weight,Color color)
                    {
                        var prev=At(0);
                        for(int i=1;i<=96;i++)
                        {
                            var next=At(i*Mathf.PI/48);
                            Line(prev,next,weight,color);prev=next;
                        }
                        Line(centre-Vector2.right*4,centre+Vector2.right*4,weight,color);
                        Line(centre-Vector2.up*4,centre+Vector2.up*4,weight,color);
                    }
                    Outline(4,Color.black);
                    Outline(1.8f,pointer.stroke.Count==0?new Color(1,.36f,.25f):Color.white);
                }
            }
            else if(pointer.dragging&&pointer.segment!=null)
            {
                foreach(var tile in pointer.segment.Cells)
                {
                    Dot(tile,OzUi.Amber,4);
                    if(pointer.displacement!=P.zero)Dot(tile+pointer.displacement,new Color(.35f,1f,.8f,.9f),4);
                }
            }
            else if(scanning)
            {
                // Both boxes follow tile edges, even when the map is rotated.
                var (min,max)=pointer.ScanBounds;
                void ScanBox(P lo,P hi)
                {
                    var a=Corner(lo.x,lo.y);var b=Corner(hi.x,lo.y);
                    var c=Corner(hi.x,hi.y);var d=Corner(lo.x,hi.y);
                    void Edge(Vector2 from,Vector2 to)
                    {
                        Line(from,to,overview?3:5,Color.black);
                        Line(from,to,overview?1.5f:2.5f,new Color32(81,237,255,255));
                    }
                    Edge(a,b);Edge(b,c);Edge(c,d);Edge(d,a);
                }
                ScanBox(min,max);
                var extent=new P(pointer.width,pointer.height);
                if(pointer.mirror&&extent-max!=min)ScanBox(extent-max,extent-min);
            }
            else if(pointer.dragging&&pointer.inspect==null&&!overview)
                Quad(Rect.NormalizedToPoint(r,Vector2.Min(pointer.start,pointer.end)),Rect.NormalizedToPoint(r,Vector2.Max(pointer.start,pointer.end)),new Color(1,.74f,.24f,.36f));
        }
    }
}

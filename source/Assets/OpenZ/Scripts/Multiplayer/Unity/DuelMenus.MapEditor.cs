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
using BorderSymmetry = OpenZ.Sim.OzMapRetouch.BorderSymmetry;
namespace OpenZ.Multiplayer
{
    public sealed partial class DuelMenus
    {
        static string TutorialSeen => OzForkPreferences.MapEditorTutorialKey;
        static readonly (string title,string message,int tab,string target)[] Lessons =
        {
            ("Keep both sides in sync","Mirror repeats edits across the centre and swaps teams. Start on either side. Mirror starts on for every map.",-1,"Mirror"),
            ("Reroute a road","Click a road section or junction, then drag the selection to move it. Press E and click a highlighted stretch to erase it. Ctrl Z undoes the last gesture.",0,"Properties/Tools"),
            ("Paint a rock formation","Drag to paint. Width sets the diameter. E erases. Use W to select connected rocks, then drag the selection to move it.",2,"Properties"),
            ("Shape the terrain","Pick a surface for this planet and paint its outline. Edges follow your stroke. E restores dry land. Undo reverses the whole stroke.",4,"Properties"),
            ("Manage crossings","Click a bridge to break or restore it. Drag along the bank to move it. Use Create bridges to build or extend a crossing.",5,"Properties/Tools/Bridge"),
            ("Adjust territories","Choose a grid and a symmetry axis. Drag dividers to reshape a row or column. Move flags by hand or center them on reachable ground.",3,"Properties"),
            ("Place starting forces","Drag a unit onto clear ground. Open Forts for starting slots and turret mounts.",9,"Properties"),
            ("Add scenery","Drag a box to dress open ground with local scenery. Use Density to control how much appears. Pick Biome mix or one resource.",11,"Properties"),
            ("Place individual details","Pick a sample to paint. Drag a painted detail to move it. E lifts painted details.",13,"Properties"),
            ("Navigate the map","Click or drag on this miniature to move around. Use the wheel to zoom. Examine lets you explore without editing. Fit shows the whole map again.",-1,"Editor viewport/Navigator"),
            ("Check the opening","Balance shows travel routes. Use the arrows to compare objectives. Locate advice marks a suggested change on the full map. You decide whether to make it.",-1,"BALANCE"),
            ("Keep the original","Save As creates a separate map. Save updates the current one. Compare shows the last save. Reset discards unsaved work and history after confirmation.",-1,"SAVE AS")
        };
        static readonly string[] Categories={"Roads","Robots","Rocks","Territories",
            "Water","Bridges","Forts","Buildings","Cannons","Vehicles","Supplies","Decor","Forest","Tiles","Eraser"};
        string Category=>Categories[editTab];
        string SurfaceName=>retouch.Grid.planet switch
        {
            "volcanic"=>"lava","jungle"=>"marsh","arctic"=>"water and ice","city"=>"canals",_=>"shallow water"
        };
        string WaterName=>retouch.Grid.planet switch
        {
            "city"=>"Canal","jungle"=>"Marsh","arctic"=>"Open water","volcanic"=>"Lava",_=>"Shallows"
        };
        string ToolName(string name)=>name switch
        {
            "Slow water"=>WaterName,"Fill water"=>"Fill "+WaterName.ToLowerInvariant(),
            "Dry ground"=>"Drain "+WaterName.ToLowerInvariant(),
            "Water"=>retouch.Grid.planet=="arctic"?"Water and ice":WaterName,_=>name
        };
        string SurfaceTip=>retouch.Grid.planet switch
        {
            "volcanic"=>"B   Paint hot lava or crust. Select a flow to move, rotate or grow it.",
            "jungle"=>"B   Paint marsh, draw a ravine or fill a ravine.",
            "city"=>"B   Paint canals. Drag between banks with Create bridges to add a crossing.",
            "arctic"=>"B   Paint open water or fresh ice. Thaw ice back into water.",
            _=>"B   Paint shallow water. Shorelines follow your stroke."
        };
        bool Painting=>editTab is 2 or 4 or 12 or 13 or 14;
        bool TerrainSelection=>editTool is "Box" or "Wand";
        string ObjectCategory=>Category=="Territories"?"Flags":Category;
        bool ObjectMenu=>Category is "Forts" or "Buildings" or "Cannons" or "Robots" or "Vehicles" or "Supplies" or "Decor" or "Territories" or "Bridges";
        int tileCode,areaCode,density;
        bool Freehand=>editTool is "Erase all" or "Slow water" or "Rocks" or "Eraser" or "Forest" or "Thin forest" or "Tile" or "Lift detail" or "Ice" or "Thaw" or "Crust" or "Hot lava" or "Clear lava";
        bool brokenSpan;
        static readonly string[][] EditTools = {
            new[]{"Select section","Draw road","Erase road"},
            new[]{"Place","Select","Owner"},
            new[]{"Rocks","Eraser","Box","Wand","Add rocks"},
            new[]{"Borders","Move flags"},
            new[]{"Slow water","Eraser","Box","Wand","Fill water","Dry ground"},
            new[]{"Bridge","Create bridges","Select"},
            new[]{"Select","Fort turrets","Starting slots"},
            new[]{"Place","Select"},
            new[]{"Place","Select","Owner"},
            new[]{"Place","Select","Owner"},
            new[]{"Place","Select"},
            new[]{"Dress area","Clear area","Place","Select"},
            new[]{"Forest","Thin forest","Select"},
            new[]{"Tile","Lift detail","Select"},
            new[]{"Erase all","Select"}
        };
        static readonly string[] CategoryTips={
            "Draw, shift, select and remove complete road sections.",
            "Place squads, drag them to move or change their team.",
            "Paint, erase, move or reshape rock groups. Water stays protected.",
            "Drag symmetric dividers or rebuild the territory grid.",
            "Paint shallow water, resize a pool or restore dry ground.",
            "Move, extend or restore bridges over water or lava.",
            "Move a fort with its turrets or edit its four mounts. Orientation is fixed.",
            "Place and move factories, radars and repair facilities.",
            "Place or move field cannons. Four per territory including fort turrets.",
            "Place vehicles, drag them to move or change their team.",
            "Drag a grenade crate onto the map. Use Select to move or delete existing supplies.",
            "Decorate a rectangle with biome scenery, adjust density or manage huts.",
            "Paint Jungle vegetation. Existing roads, riverbanks and buildings guide the canopy.",

            "Choose a local resource as a brush and paint individual tiles.",
            "Erase objects and terrain. Forts and flags are protected."
        };
        static readonly string[] Owners={"neutral","red","blue"};
        OzMapRetouch retouch;
        string editTool,editMessage,editDialog,editTitle;
        int editTab,editType,editKind,editTeam,editSlot,lesson;
        bool showDifferences;
        enum CameraTool { Edit, Pan, Examine }
        CameraTool cameraMode;
        bool Examining=>cameraMode==CameraTool.Examine;
        RenderTexture examineMap;
        CameraTool cameraTool
        {
            get=>cameraMode;
            set
            {
                if(value==cameraMode)return;
                if(Examining)
                {
                    ReleaseExamine();
                    editCenter=Vector2.one*.5f;editZoom=1;
                    if(editWork==null)editView?.RenderOverview();
                }
                cameraMode=value;
            }
        }
        void ReleaseExamine()
        {
            if(examineMap)RenderTexture.ReleaseTemporary(examineMap);
            examineMap=null;
        }
        bool editWide,editCompare,editPaths,editMirror,previewFailed;
        int previewFrames,settling;
        double previewStarted;
        OzPortfolioKit.Preview editView;
        OzConversionTerrainV2.AshCache editorAsh;
        IEnumerator editWork;
        readonly HashSet<P> editCells=new();
        float editZoom=1;
        Vector2 editCenter=Vector2.one*.5f;

        OzPortfolioMap[] editorFiles;
        string editorFilePath;

        void BackFromEmptyEditor()
        {
            portfolioStatus = "";
            if (!creatingMap && editorFiles == null && editorFilePath == null) ShowPortfolio();
            creatingMap=false;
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

        bool creatingMap;
        int scratchBiome, scratchWidth=96, scratchHeight=96, scratchColumns=3, scratchRows=3, scratchForts=2;

        void BuildScratchDialog()
        {
            var panel=PortfolioPanel("Create from scratch",440,190,1040,700,true);
            var planets=OzPortfolioGenerator.Planets;
            var sizes=new[]{64,96,128,160,192};
            var counts=Enumerable.Range(2,7).ToArray();
            void Row(string caption,int y,int[] options,int current,Action<int> set,Func<int,string> format=null)
            {
                Label(panel,caption,28,y+11,180,19,OzUi.Ink);
                float stride=800f/options.Length;
                for(int i=0;i<options.Length;i++)
                {
                    int value=options[i];
                    PortfolioButton(panel,format?.Invoke(value)??value.ToString(),220+i*stride,y,stride-8,
                        ()=>set(value),selectedChoice:value==current);
                }
            }
            Row("Biome",78,Enumerable.Range(0,planets.Length).ToArray(),scratchBiome,i=>scratchBiome=i,i=>planets[i].ToUpperInvariant());
            Row("Width in tiles",154,sizes,scratchWidth,i=>scratchWidth=i);
            Row("Height in tiles",216,sizes,scratchHeight,i=>scratchHeight=i);
            Row("Grid columns",292,counts,scratchColumns,i=>scratchColumns=i);
            Row("Grid rows",354,counts,scratchRows,i=>scratchRows=i);
            Row("Forts",430,counts,scratchForts,i=>scratchForts=i);
            OzPortfolioMap draft=null;
            string note=scratchForts>2?"Editor only. Duels require two forts.":"Use Save As to add this map to your portfolio.";
            try
            {
                draft=OzMapRetouch.Blank(planets[scratchBiome],scratchWidth,scratchHeight,scratchColumns,scratchRows,scratchForts);
            }
            catch(InvalidOperationException error){note=error.Message;}
            Label(panel,"Forts start equally far from the center. Each remaining territory gets a neutral flag.",28,506,985,18,OzUi.Ink2);
            Label(panel,note,28,549,985,19,draft==null||scratchForts>2?OzUi.Amber:OzUi.Ink);
            PortfolioButton(panel,"CANCEL",518,622,210,BackFromEmptyEditor);
            PortfolioButton(panel,"CREATE MAP",746,622,266,()=>EditGameMap(draft),true,draft!=null);
        }

        void BuildEmptyEditor()
        {
            Sheet(root,"Retouch workspace",0,0,1920,1080,StudioBase);
            Sheet(root,"Command bar",0,0,1920,68,StudioPanel);
            PortfolioButton(root,"PORTFOLIO",12,11,150,BackFromEmptyEditor,highlight:true);
            Label(root,"OpenZ-VK",190,20,145,24,OzForkOptions.Brand);
            Label(root,"MAP EDITOR",342,20,320,24,StudioText);
            var tools=Sheet(root,"Map source",12,78,450,990,StudioPanel);
            Label(tools,"Open or create a map",24,28,400,26,StudioText);
            Hud.Label(tools,"Instructions","Start from scratch, import a portfolio file or select a game map. Use Save As to keep your draft.",19,OzUi.Ink2).Body(24,78,400);
            PortfolioButton(tools,"IMPORT MAP FILE",24,195,402,PickEditorFile);
            PortfolioButton(tools,"SELECT MAP",24,255,402,OpenGameMapGallery);
            PortfolioButton(tools,"CREATE FROM SCRATCH",24,315,402,()=>creatingMap=true,highlight:true);
            Hud.Label(tools,"File types","Supported files: .ozmap and portfolio .json",16,OzUi.Muted).Body(24,385,400);
            Hud.Label(tools,"Import status",portfolioStatus,18,OzUi.Amber).Body(24,445,400);
            Sheet(root,"Editor viewport",474,78,1434,990,new Color32(12,15,20,255));
            if (portfolioReferenceGallery) DrawOnlineGallery(editingGameMap:true);
            else if (creatingMap) BuildScratchDialog();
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
            terrainPick.Clear();brushWidth=3;
            cameraTool=CameraTool.Edit;previewFailed=false;
            InputSystem.onEvent-=EditorKeyEvent;
            InputSystem.onEvent+=EditorKeyEvent;
            if(Application.isPlaying&&!windowKeys)
            {
                windowKeys=gameObject.AddComponent<RetouchWindowKeys>();
                windowKeys.dispatch=WindowShortcut;
            }
            editTab=14;editType=editKind=editTeam=editSlot=0;brushWidth=1;
            editTool=EditTools[editTab][0];editTitle=active.title;
            editWide=editCompare=editPaths=false;
            editMirror=true;
            gridAxis=BorderSymmetry.Horizontal;gridChoice=default;
            showDifferences=false;editZoom=1;editCenter=Vector2.one*.5f;
            editMessage=editDialog="";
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
            if(editView!=null&&editWork==null&&editTool=="Place")
            {
                try
                {
                    if(editView.TryAppendPlacement(PortfolioMinimapGrid(retouch.Map)))
                    {redrawFrames=2;return;}
                }
                catch(Exception e){Debug.LogWarning("Rebuilding placement view: "+e.Message);ReleaseEditView();return;}
            }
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
            ReleaseExamine();
            if(Examining)cameraMode=CameraTool.Edit;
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
            advice=null;advisedMap=null;StopEditorKeys();DropEditFrame();ReleaseEditView();retouch=null;ClearRoads();editDialog="";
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
            if(!ctrl&&(code is KeyCode.M or KeyCode.W)&&(editTab is 12 or 13))return EditKey.None;
            if(!ctrl&&(code is KeyCode.G or KeyCode.R)&&!TerrainSelection)return EditKey.None;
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
                KeyCode.Delete=>EditKey.Erase,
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
                var cell=menu.retouch.BrushMask("Tile").First();
                menu.ApplyEdit(()=>menu.retouch.Stroke(new[]{cell},"Tile",menu.retouch.Palette[0].Code));
                Require(menu.retouch.CanUndo,"paint a detail");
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
                menu.ChangeTab(0);
                menu.editTool="Draw road";
                for(int i=0;i<Lessons.Length;i++)
                {
                    Rebuild();
                    if(menu.editDialog!="Tutorial"||menu.lesson!=i||!menu.activePointer||!menu.activePointer.readOnly)
                        throw new InvalidOperationException("Missing or interactive tutorial "+i);
                    var focus=(RectTransform)panel.Find("Tour focus");
                    var card=(RectTransform)panel.Find("Tour card");
                    Rect Frame(RectTransform rt)=>new(rt.anchoredPosition.x,-rt.anchoredPosition.y,rt.rect.width,rt.rect.height);
                    var path=Lessons[i].target=="Mirror"?(menu.editMirror?"MIRROR ON":"MIRROR"):Lessons[i].target;
                    if(!panel.Find(path)||!focus||!card||Frame(focus).Overlaps(Frame(card))||
                        Frame(card).xMax>1920||Frame(card).yMax>1080||Frame(card).x<0||Frame(card).y<0)
                        throw new InvalidOperationException("Tutorial geometry "+path);
                    Capture($"tour-{i+1:00}");
                    if(i+1<Lessons.Length)card.Find("NEXT").GetComponent<Button>().OnPointerClick(new PointerEventData(null));
                }
                if(menu.editTool!="Draw road"||menu.editTab!=0||!menu.editWide||menu.retouch.CanUndo)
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
        internal static void CheckStudioControls(OzPortfolioMap source)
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
                menus.cameraTool=CameraTool.Examine;menus.cameraTool=CameraTool.Edit;
                if(!menus.editMirror)throw new InvalidOperationException("Examine disabled Mirror");
                menus.ToggleMirror();
                menus.cameraTool=CameraTool.Examine;menus.cameraTool=CameraTool.Edit;
                if(menus.editMirror)throw new InvalidOperationException("Examine enabled Mirror");
                menus.lessonPending=false;
                menus.editDialog="";
                menus.root=panel;
                menus.ChangeTab(9);
                menus.previewFailed=true;
                menus.BuildEditor();
                foreach(var icon in panel.GetComponentsInChildren<RetouchIcon>(true))
                    if(!icon.GetComponentInParent<OzEditMarks>()&&!icon.transform.parent.GetComponent<DuelLobbyTooltip>())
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
                var target=new P(4,36);
                e.position=Position(target);
                InputSystem.QueueStateEvent(mouse,press);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=e.position});
                InputSystem.Update();
                if(menus.Choices()[menus.editKind]!="crane")throw new InvalidOperationException("Lost same-frame portrait");
                pointer.OnPointerDown(e);
                pointer.OnPointerUp(e);
                if(menus.retouch.At(target)?.Type!="crane")throw new InvalidOperationException("Wrong drop "+menus.editMessage);
                menus.TestChord(keyboard,Key.LeftCtrl,keyboard.FindKeyOnCurrentKeyboardLayout("z")?.keyCode??Key.Z);
                if(menus.retouch.CanUndo||JsonUtility.ToJson(menus.retouch.Map)!=before)
                    throw new InvalidOperationException("One undo did not restore the studio");
                Debug.Log("[Retouch controls] Portraits, tooltips, forbidden drag, same-frame crane drop and undo passed.");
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
                menus.cameraTool=CameraTool.Examine;menus.cameraTool=CameraTool.Edit;
                if(!menus.editMirror)throw new InvalidOperationException("Examine disabled Mirror");
                menus.ToggleMirror();
                menus.cameraTool=CameraTool.Examine;menus.cameraTool=CameraTool.Edit;
                if(menus.editMirror)throw new InvalidOperationException("Examine enabled Mirror");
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
                if(menus.brushWidth!=4)throw new InvalidOperationException("Brush increase failed");
                Chord(Key.LeftBracket);
                if(menus.brushWidth!=3)throw new InvalidOperationException("Brush decrease failed");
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
                if(menus.editTool!="Eraser"||menus.editTab!=4)throw new InvalidOperationException("Water eraser failed");
                menus.ChangeTab(0);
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
            if(Examining&&key!=EditKey.None)
            {
                if((int)key>=(int)EditKey.Water&&(int)key<=(int)EditKey.Wand)cameraTool=CameraTool.Edit;
                else key=EditKey.None;
            }
            if(key!=EditKey.None)Debug.Log("[Retouch shortcut] "+key);
            if(editDialog==""&&!editCompare)
            {
                if((int)key>=(int)EditKey.Water&&(int)key<=(int)EditKey.Wand)
                {
                    if(key==EditKey.Eraser&&editTab==14){ChangeTab(14);PortfolioRefresh();return;}
                    if(key==EditKey.Eraser&&editTab==0)
                    {
                        editTool="Erase road";ClearRoads();cameraTool=CameraTool.Edit;PortfolioRefresh();return;
                    }
                    if(key==EditKey.Eraser&&editTab is 12 or 13)
                    {
                        editTool=editTab==13?"Lift detail":"Thin forest";cameraTool=CameraTool.Edit;PortfolioRefresh();return;
                    }
                    if(key==EditKey.Eraser&&editTab==4&&retouch.Grid.planet=="volcanic")
                    {terrainPick.Clear();editTool="Clear lava";cameraTool=CameraTool.Edit;PortfolioRefresh();return;}
                    if(key is EditKey.Box or EditKey.Wand&&editTab is 2 or 4)cameraTool=CameraTool.Edit;
                    else ChangeTab(key==EditKey.Water?4:key==EditKey.Stone?2:editTab is 2 or 4?editTab:2);
                    editTool=key switch {EditKey.Water=>editTool,EditKey.Stone=>"Rocks",_=>key.ToString()};PortfolioRefresh();
                }
                if(key==EditKey.Erase){DeleteSelection();return;}
                if(key is EditKey.Rotate or EditKey.Grow)Shape(key.ToString());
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
                editView.RenderOverview();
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
                editView.RenderOverview();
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
            ChangeTab(14);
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
            if(variant&&(!NeedsSaveAs||retouch.Map.fromGameMap))editTitle=VariantTitle(editTitle,OzPortfolioLibrary.Entries.Select(m=>m.title));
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
                editMessage=m.EditorOnly?"Saved for editing. Duels require two forts.":m.Playable?"Saved.":"Saved. Choose Build 3D in Maps Portfolio to play.";
            }
            catch(Exception e){editMessage=e.Message;}
        }
        void ClearRoads()
        {
            adviceMarker=null;
            editCells.Clear();
        }
        bool ProtectedSelection=>ObjectCategory is "Forts" or "Flags";
        string SelectionHelp=>ProtectedSelection?"Drag a fort to move it with its turrets. Forts cannot be deleted.":
            "Click or box to replace. Shift or Ctrl + Shift adds. Ctrl removes. Drag to move. Del deletes.";
        bool HasSelection=>editCells.Count>0||terrainPick.Count>0;
        void DeleteSelection()
        {
            if(ProtectedSelection){editMessage=OzMapRetouch.ProtectedHint;PortfolioRefresh();return;}
            if(terrainPick.Count>0){Shape("Erase");return;}
            if(editCells.Count==0){editMessage="Select an item first.";PortfolioRefresh();return;}
            if(Category=="Roads")ApplyEdit(()=>retouch.Clear(retouch.WithOrphanJunctions(editCells)));
            else ApplyEdit(()=>retouch.EditItems(editCells,ObjectCategory,P.zero,true,editMirror));
        }
        bool IsPaletteDrop=>activePointer&&activePointer.paletteDrop;
        bool CanPick(P p)=>editTool is not ("Borders" or "Create bridges")&&ObjectMenu&&retouch.Pick(p,ObjectCategory)!=null||
            Category=="Tiles"&&retouch.HasDetail(p);
        void PickItems(P a,P b)
        {
            var cells=retouch.SelectItems(a,b,ObjectCategory);
            OzEditPointer.Combine(editCells,cells);
            editMessage=editCells.Count==0?"No selection.":ProtectedSelection?SelectionHelp:Category+" selected. Drag to move or press Del to delete.";
            PortfolioRefresh();
        }
        void DragItems(P a,P b)
        {
            var selection=editCells.Contains(a)?new HashSet<P>(editCells):retouch.SelectItems(a,a,ObjectCategory);
            ApplyEdit(()=>retouch.EditItems(selection,ObjectCategory,b-a,false,editMirror),
                ()=>editCells.UnionWith(selection.Select(p=>p+b-a)));
        }
        void AfterLayoutChange()
        {
            ClearRoads();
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
        void StepEdit(bool redo)
        {
            if(redo ? !retouch.CanRedo : !retouch.CanUndo)return;
            terrainPick.Clear();retouch.History(redo);AfterLayoutChange();
            editMessage=redo?"Redone":"Undone";PortfolioRefresh();
        }
        void ApplyEdit(Action edit,Action applied=null)
        {
            if(Examining)return;
            try
            {
                retouch.Change(edit);AfterLayoutChange();applied?.Invoke();
                editMessage="Applied. Ctrl Z to undo.";
            }
            catch(Exception e){editMessage=e.Message;}
            PortfolioRefresh();
        }
        string[] Choices()=>editTool=="Fort turrets"?OzPortfolioMap.CannonTypes.Prepend("").ToArray():
            editTool=="Starting slots"?OzPortfolioMap.StartingArmyTypes.Prepend("").ToArray():Category=="Supplies"?new[]{"grenades"}:Category=="Decor"?new[]{"hut"}:OzMapRetouch.Types[editType];

        void Gesture(P a,P b)
        {
            if(retouch==null||Examining||editCompare||editDialog!=""||editWork!=null&&!lastEditFrame)return;
            if(editTool=="Fort turrets"&&(IsPaletteDrop||a==b&&retouch.Mounts().Any(v=>new RectInt(v.tile,P.one*2).Contains(a))))
            {ApplyEdit(()=>retouch.MountGun(b,Choices()[editKind],editMirror));return;}
            if(editTool=="Move flags")
            {
                if(a!=b&&CanPick(a))ApplyEdit(()=>retouch.EditItems(new HashSet<P>{a},"Flags",b-a,false,editMirror));
                return;
            }
            if(editTool=="Select")
            {
                if(a!=b&&(editCells.Contains(a)||CanPick(a))&&OzEditPointer.Mode==OzEditPointer.PickMode.Replace&&Category!="Eraser")DragItems(a,b);
                else PickItems(a,b);
                return;
            }
            if(!IsPaletteDrop&&CanPick(a))
            {
                if(a!=b){DragItems(a,b);return;}
                if(editTool is not ("Owner" or "Bridge")){PickItems(a,a);return;}
            }
            if(editTool=="Starting slots"||editTool=="Fort turrets")return;
            if(editTool=="Create bridges"&&a==b)return;
            if(editTool=="Borders")
            {
                if(a!=b)ApplyEdit(()=>retouch.ResizeBorder(a,b,editMirror,gridAxis));
                return;
            }
            if(editTool is "Ravine" or "Fill ravine")
            {ApplyEdit(()=>Surface(()=>retouch.Ravine(a,b,editTool=="Fill ravine",editMirror)));return;}
            if(editTool is "Dress area" or "Clear area")
            {
                ApplyEdit(()=>Surface(()=>retouch.Dress(a,b,areaCode,editTool=="Clear area"?0:density,editMirror)));return;
            }
            if(Painting&&editTool is "Box" or "Wand")
            {
                if(OzEditPointer.Mode==OzEditPointer.PickMode.Replace&&terrainPick.Contains(a)&&a!=b){Shape("Move",b-a);return;}
                var region=retouch.PickTerrain(a,b,editTool=="Wand",Category);
                OzEditPointer.Combine(terrainPick,region);
                editMessage=terrainPick.Count+" tiles selected";PortfolioRefresh();return;
            }
            if(editTool=="Select section")
            {
                if(OzEditPointer.Mode==OzEditPointer.PickMode.Replace&&a!=b&&editCells.Contains(a))
                {
                    HashSet<P> moved=null;
                    ApplyEdit(()=>moved=retouch.MoveRoads(editCells,retouch.RoadDelta(a,b-a,editMirror),editMirror),()=>editCells.UnionWith(moved));
                    return;
                }
                var group=retouch.SelectRoads(a,b,editMirror);
                OzEditPointer.Combine(editCells,group);
                editMessage=group.Count==0?RoadEraseHint:editCells.Count+" road tiles selected";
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
            if(editTool=="Bridge"&&a==b){retouch.Toggle(a,editMirror);return;}
            if(editTool=="Erase road")
            {
                var cells=retouch.EraseTarget(a,editMirror);
                if(cells.Count==0)throw new InvalidOperationException(RoadEraseHint);
                retouch.Clear(cells);
                return;
            }
            if(editMirror)
            {
                if(editTool is "Owner" or "Bridge")
                {
                    retouch.PairObject(a,b,Category,editTool,Owners[editTeam]);return;
                }
                if(editTool=="Create bridges")
                {
                    var plan=retouch.BridgePlan(a,b);
                    retouch.Span(a,b,brokenSpan);
                    if(plan.area.min==retouch.TurnExtent-plan.area.max)return;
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
                    case "Create bridges":retouch.Span(a,b,brokenSpan);break;
                    case "Bridge":
                        retouch.Move(a,b,false,"Bridges");break;

                    case "Owner":retouch.ChangeOwner(a,Owners[editTeam],Category);break;
                    case "Draw road":retouch.DrawRoad(a,b);break;

                    case "Add rocks":case "Fill water":case "Dry ground":retouch.PatchPair(a,b,editTool=="Fill water"?"Slow water":editTool,false);break;
                    case "Place":
                        var kind=Choices()[editKind];
                        retouch.PlacePair(OzMapRetouch.PlacementBounds(activePointer.placementPoint,kind).min,kind,Owners[editTeam],editMirror);
                        break;
                    default:throw new InvalidOperationException("Use Apply slot on the left.");
                }
        }
        string RoadEraseHint=>editMirror?"Choose matching roads or turn off Mirror to edit one side.":"Choose a road away from bridges and fort entrances.";
        OzEditPointer activePointer;
        (RectInt footprint,string error) DropTest(P a,P b,bool moving)
        {
            var box=new RectInt(b,P.one);
            try
            {
                if(editTool=="Fort turrets"&&(IsPaletteDrop||!moving))
                {
                    foreach(var mount in retouch.Mounts())
                        if(new RectInt(mount.tile,P.one*2).Contains(b))
                        {
                            box=new RectInt(mount.tile,P.one*2);
                            if(editKind!=0)activePointer.Propose(retouch.Preview(()=>retouch.MountGun(b,Choices()[editKind],editMirror)));
                            return (box,null);
                        }
                    if(IsPaletteDrop)return (box,"Drop on a highlighted turret mount.");
                }
                // The rectangle is filtered by the cached rock mask. Run path and
                // symmetry validation once on release, never for every pointer move.
                if(editTool=="Add rocks")return (new RectInt(P.Min(a,b),P.Max(a,b)-P.Min(a,b)+P.one),null);
                if(editTool=="Move flags"&&!CanPick(a))return (default,null);
                if(editTool=="Select"&&(!CanPick(a)||OzEditPointer.Mode!=OzEditPointer.PickMode.Replace))return (default,null);
                if(!IsPaletteDrop&&CanPick(a))
                {
                    var picked=retouch.Pick(a,ObjectCategory);
                    if(picked!=null)box=OzMapRetouch.Bounds(picked);
                    if(!moving||a==b)return (box,null);
                    box.position+=b-a;
                    var group=editCells.Contains(a)?editCells:retouch.SelectItems(a,a,ObjectCategory);
                    var moved=retouch.Preview(()=>retouch.EditItems(group,ObjectCategory,b-a,false,editMirror));
                    activePointer.Propose(moved,ObjectCategory is "Tiles" or "Forest");
                    return (box,null);
                }
                if(editTool=="Erase road")
                {
                    activePointer.eraseCells=retouch.EraseTarget(a,editMirror);
                    return (box,activePointer.eraseCells.Count==0?RoadEraseHint:null);
                }
                if(editTool=="Place")box=OzMapRetouch.PlacementBounds(activePointer.placementPoint,Choices()[editKind]);
                if(editTool=="Dress area")
                {
                    box=new RectInt(P.Min(a,b),P.Max(a,b)-P.Min(a,b)+P.one);
                    activePointer.Propose(retouch.Preview(()=>Surface(()=>retouch.Dress(a,b,areaCode,density,editMirror))),true);
                    return (box,null);
                }
                if(editTool is "Borders" or "Starting slots" or "Fort turrets" or "Clear area")return (box,null);
                if(editTool=="Create bridges")
                {
                    var plan=retouch.BridgePlan(a,b);
                    box=plan.area;
                    if(!moving||plan.length<OzMapRetouch.MinSpan)return (box,null);
                }
                if(editTool=="Draw road"&&!moving)return (box,null);
                var proposed=retouch.Preview(()=>Modify(a,b));
                if(editTool is "Place" or "Create bridges")activePointer.Propose(proposed);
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
        void BuildExamine(RectTransform board,float left,float w,ZMapData grid)
        {
            activePointer=null;
            if(!examineMap)
            {
                var texture=editView.Texture;
                float scale=412f/Math.Max(texture.width,texture.height);
                examineMap=RenderTexture.GetTemporary(Mathf.RoundToInt(texture.width*scale),Mathf.RoundToInt(texture.height*scale),0);
                var previous=RenderTexture.active;
                try{Graphics.Blit(texture,examineMap);}
                finally{RenderTexture.active=previous;}
                editView.BeginExamine();
            }
            var image=DrawPortfolioImage(board,editView.Texture,0,0,w,914);
            image.raycastTarget=true;
            image.gameObject.AddComponent<PortfolioCameraInput>().cameraView=editView;
            image.gameObject.AddComponent<OzEditCaption>().Bind(null,image,grid,WaterName,editView);
            var inset=Sheet(board,"Navigator",w-226,688,214,214,StudioPanel);
            var nav=DrawPortfolioImage(inset,examineMap,4,4,206,206);
            nav.raycastTarget=true;
            var frame=Hud.Node("Camera area",nav.transform).gameObject.AddComponent<PortfolioObserverMinimap>();
            frame.rectTransform.Fill();frame.raycastTarget=false;frame.CameraView=editView;
            nav.gameObject.AddComponent<PortfolioMinimapNavigation>().CameraView=editView;
            nav.gameObject.AddComponent<OzEditCaption>().Bind(null,nav,grid,WaterName);
            EditButton(root,"-",left,1007,44,()=>editView.Move(0,0,.14f,Vector2.zero),tip:"Zoom out");
            EditButton(root,"FIT",left+50,1007,74,editView.Reset,tip:"Reset the camera");
            EditButton(root,"+",left+130,1007,44,()=>editView.Move(0,0,-.14f,Vector2.zero),tip:"Zoom in");
            Label(root,"EXAMINE    /    Read only     Left drag to pan     Right drag to rotate and tilt     Wheel to zoom",left+200,1028,w-210,18,StudioText);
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
            EditButton(root,"RENAME",448,12,46,()=>{AskSave(false);editDialog="Rename";},enabled:!Examining&&!editCompare&&!NeedsSaveAs,icon:"Rename");
            EditButton(root,"UNDO",514,12,46,()=>StepEdit(false),enabled:!Examining&&!editCompare&&retouch.CanUndo,icon:"Undo");
            EditButton(root,"REDO",564,12,46,()=>StepEdit(true),enabled:!Examining&&!editCompare&&retouch.CanRedo,icon:"Redo");
            EditButton(root,"RESET",614,12,46,()=>editDialog="Reset map?",enabled:!Examining&&!editCompare&&(retouch.CanUndo||retouch.CanRedo||retouch.Dirty),
                icon:"Reset",tip:"Reset to the last save. Discards all unsaved changes and Undo / Redo history after confirmation.");
            EditButton(root,editCompare?"RESUME":"COMPARE",666,12,90,()=>{editCompare=!editCompare;DropEditFrame();ReleaseEditView();},editCompare,
                tip:editCompare?"Return to the draft with your edits intact.":"View the last save without changing your draft.");
            EditButton(root,"EDIT",762,12,48,()=>cameraTool=CameraTool.Edit,selectedChoice:cameraTool==CameraTool.Edit,
                enabled:!editCompare,tip:"Drag with the active tool. Hold Space to pan.",icon:"Edit");
            EditButton(root,"PAN",814,12,48,()=>cameraTool=CameraTool.Pan,selectedChoice:cameraTool==CameraTool.Pan,
                tip:"Drag to move the map. Choose Edit or a tool to resume editing.",icon:"Pan");
            EditButton(root,"EXAMINE",866,12,112,()=>cameraTool=CameraTool.Examine,selectedChoice:Examining,
                enabled:live&&!editCompare&&redrawFrames==0,tip:"Explore in 3D without editing. Choose an editing tool to return to the full map.");
            EditButton(root,editMirror?"MIRROR ON":"MIRROR",986,12,158,ToggleMirror,editMirror,!editCompare&&!Examining,
                tip:"Edit either side. Repeat each gesture after a 180 degree turn and swap the two teams.");
            EditButton(root,showDifferences?"DIFF  /  "+differences.Count:"DIFFERENCES",1152,12,214,()=>showDifferences=!showDifferences,
                showDifferences,!editCompare&&!Examining,tip:"Pink marks gameplay differences after a half turn and team swap. Original differences count. Artwork is ignored.");
            EditButton(root,"TUTORIAL",1394,12,112,StartLessons,enabled:!editCompare&&!Examining,
                tip:live?"Take a guided tour of the editor.":"The tour will start when the map is ready.");
            EditButton(root,"SAVE",1528,12,86,()=>AskSave(false),enabled:!Examining&&!editCompare&&!NeedsSaveAs,tip:NeedsSaveAs?"Use Save As to create a portfolio copy.":null);
            EditButton(root,"SAVE AS",1622,12,116,()=>AskSave(true),true,!editCompare&&!Examining);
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
            if(Examining&&live)
            {
                BuildExamine(board,left,w,grid);
                hoverBox.transform.SetAsLastSibling();
                if(editDialog!="")EditModal();
                return;
            }
            bool frozen=!live&&lastEditFrame;
            if(live||frozen)
            {
                var image=DrawPortfolioImage(board,live?editView.Texture:lastEditFrame,0,0,w,914);
            image.raycastTarget=true;
            var input=image.gameObject.AddComponent<OzEditPointer>();
            input.width=grid.width;input.height=grid.height;
            input.view=live?editView:null;input.apply=Gesture;
            activePointer=input;
            bool interactive=live||frozen;
            input.readOnly=cameraTool!=CameraTool.Edit||editDialog!=""||editCompare||!interactive;
            if(ObjectMenu&&editTool!="Borders"||editTool is "Draw road" or "Erase road" or "Add rocks")
            {
                input.inspect=DropTest;
                if(editTool=="Add rocks")input.rockSites=retouch.BrushMask("Rocks");
                if(editTool=="Bridge")input.bridgeEditor=retouch;
                input.creatingBridge=editTool=="Create bridges";
                input.placing=editTool=="Place";
                var reason=Hud.Label(root,"Drop feedback","",20,new Color32(255,152,125,255)).At(left+434,1028,OzH.L,true,w-866);
                reason.graphic.raycastTarget=false;
                input.explain=message=>{
                    reason.Set(message??"");
                    if(input.creatingBridge)reason.graphic.color=input.blocked?new Color32(255,152,125,255):input.ShortBridge||!input.dragging?new Color32(108,222,255,255):new Color32(100,255,169,255);
                    if(statusText!=null)statusText.graphic.enabled=string.IsNullOrEmpty(message);
                };
            }
            if(Painting&&!input.readOnly&&Freehand)
            {
                input.mask=retouch.BrushMask(editTool,Category,editMirror);input.mirror=editMirror;
                input.dry=editTool is "Erase all" or "Eraser" or "Thin forest" or "Lift detail" or "Clear lava" or "Thaw";input.brushWidth=brushWidth;
                input.eraseAll=editTool=="Erase all";
                if(editTool=="Tile")
                    input.brushPreview=cells=>retouch.Preview(()=>Surface(()=>retouch.Stroke(cells,editTool,tileCode)));
                input.detailBrush=editTool=="Tile";
                if(input.eraseAll)input.finish=cells=>ApplyEdit(()=>retouch.Erase(cells));
                else input.finish=cells=>ApplyEdit(()=>Surface(()=>retouch.Stroke(cells,editTool,tileCode)));
            }
            input.pan=(v)=>{editCenter=v;};
            input.zoom=(v)=>{editZoom=v;};
            var marks=Hud.Node("Retouch marks",image.transform).gameObject.AddComponent<OzEditMarks>();
            marks.rectTransform.Fill();marks.raycastTarget=false;marks.pointer=input;input.marks=marks;
            input.resizeBrush=ResizeBrush;
            input.territories=grid.zones;
            input.arctic=grid.planet=="arctic";
            input.gridTool=editTool=="Borders";input.gridAxis=gridAxis;
            image.gameObject.AddComponent<RectMask2D>();
            input.Frame(editCenter,editZoom);
            input.enabled=interactive;
            if(frozen&&interactive&&renderedGrid!=null)input.Pending(renderedGrid,editView.Grid);
            if(!editCompare&&interactive)
            {
                if(editDialog=="")input.toolIcon=cameraTool!=CameraTool.Edit?cameraTool.ToString():editTool switch
                {
                    "Place"=>null,"Slow water"=>"Paint water","Rocks"=>"Paint rocks","Forest"=>"Paint forest",
                    "Borders" or "Wand" or "Box" or "Select section" or "Select"=>null,_=>editTool
                };
                marks.selection=TerrainSelection?terrainPick:editCells;
                marks.routes=editPaths?retouch.Routes:null;
                if(editTool=="Select section")input.roadSelection=retouch;
                input.canDragSelection=!input.readOnly&&editTool is "Wand" or "Box" or "Select section" or "Select";
                input.wand=editTool=="Wand";
                input.selectionKind=Category;
                if(editTool=="Fort turrets")marks.mounts=retouch.Mounts().Select(v=>v.tile).ToArray();
                if(editTool=="Tile")input.detailDrag=retouch.HasDetail;
            }
            input.layout=retouch;
            input.differences=editCompare?null:differences;input.mirror=editMirror&&!editCompare;
            const int edge=206;
            var inset=Sheet(board,"Navigator",w-edge-20,914-edge-20,edge+8,edge+8,StudioPanel);
            Hud.Border(inset,new Color32(93,100,118,255),1);
            var nav=DrawPortfolioImage(inset,image.texture,4,4,edge,edge);
            var overview=Hud.Node("Live changes",nav.transform).gameObject.AddComponent<OzEditMarks>();
            overview.rectTransform.Fill();overview.raycastTarget=false;overview.pointer=input;
            if(!editCompare&&interactive)marks.advice=overview.advice=adviceMarker;
            overview.overview=true;overview.selection=marks.selection;input.overview=overview;
            OzEditHighlight.Attach(input);
            nav.gameObject.AddComponent<RectMask2D>();
            nav.raycastTarget=interactive;
            AddLobbyTip(nav.rectTransform,hoverText,"Navigator     Click or drag to move the viewport. The frame shows the visible area.",hoverBox);
            var control=nav.gameObject.AddComponent<PortfolioMinimapNavigation>();
            input.navigator=control;
            control.ShowArea(image.uvRect);
            control.Navigate=uv=>input.Frame(uv,Mathf.Max(2,editZoom));
            if(interactive&&editDialog=="")
            {
                image.gameObject.AddComponent<OzEditCaption>().Bind(input,image,grid,WaterName);
                nav.gameObject.AddComponent<OzEditCaption>().Bind(input,nav,grid,WaterName);
            }
            }
            else
            {
                activePointer=null;
                Label(board,previewFailed?"Could not render this map":"Preparing "+map.title+"…",w/2-200,426,400,24,StudioText);
                if(previewFailed)EditButton(board,"Retry",w/2-64,480,128,()=>previewFailed=false);
            }
            EditButton(root,"-",left,1007,44,()=>activePointer.Frame(editCenter,editZoom*.8f),enabled:live,tip:"Zoom out");
            EditButton(root,"FIT",left+50,1007,74,()=>{
                editView.RenderOverview();activePointer.Frame(Vector2.one*.5f,1);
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
            EditButton(root,"DELETE  /  DEL",1492,1007,182,DeleteSelection,enabled:!editCompare&&!ProtectedSelection&&HasSelection,
                tip:ProtectedSelection?OzMapRetouch.ProtectedHint:"Delete selected items. Forts and flags are protected.");
            statusText=Hud.Label(root,"Status",editWork!=null?"Rendering terrain…":editCompare?"LAST SAVED VERSION":editMessage,18,OzUi.Amber).At(left+434,1028,OzH.L,true,w-866);
            statusText.graphic.raycastTarget=false;
            Label(root,editCompare?"":retouch.Access+"    |    "+retouch.Report,20,1058,1150,16,retouch.Warning?OzUi.Amber:OzUi.Ink2);
            if(!editCompare)Label(root,editTool=="Borders"?"BORDERS   /   Drag a divider to resize adjacent territories.":editTool=="Move flags"?"MOVE FLAGS   /   Drag a flag within its territory.":ProtectedSelection?"FORTS   /   Forts can be moved but cannot be deleted.":"SELECT   /   Drag within the active category     Shift adds     Ctrl removes     Del deletes",1180,1058,720,15,StudioText);
            EditButton(root,"EDIT GAME MAP",1690,1007,216,()=>{
                if(retouch.Dirty)editDialog="Switch map?";
                else OpenGameMapGallery();
            },enabled:!editCompare && editWork==null,tip:"Open a game map as a new draft.");
            hoverBox.transform.SetAsLastSibling();
            if(editDialog=="Select map")DrawOnlineGallery(editingGameMap:true);
            else if(editDialog=="Starting slots")
            {
                var allowed=retouch.Map.ProductionChoices();
                var current=retouch.Map.StartingVehicleChoices(editTeam==2).ElementAtOrDefault(editSlot);
                BuildArmyGallery(false,editSlot,current,t=>allowed.Contains(t)&&OzPortfolioMap.StartingArmyTypes.Contains(t),
                    type=>{editDialog="";SetEditorSlot(false,editTeam==2,editSlot,type);},
                    ()=>{editDialog="";PortfolioRefresh();});
            }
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
                RetouchIcon.Add(rect,icon,(width-30)*.5f,7,30,ink,enabled&&!selectedChoice);
                if(selectedChoice)Hud.Border(rect,StudioAccent,1.5f);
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
                if(model!=null)
                {
                    if(OzMapRetouch.Types[4].Contains(model)||model is "hut" or "grenades")
                    {
                        int key=-1000-Array.IndexOf(OzMapRetouch.Types[4].Concat(OzMapRetouch.Types[0]).ToArray(),model);
                        if(!resourceIcons.TryGetValue(key,out var texture))
                            resourceIcons[key]=texture=OzPortfolioKit.Preview.DetailIcon(null,model);
                        if(texture)
                        {
                            var portrait=Hud.Node("Model",rect).gameObject.AddComponent<RawImage>();
                            portrait.texture=texture;portrait.raycastTarget=false;portrait.rectTransform.TL(4,6,60,60);
                        }
                    }
                    else Portrait(rect,model,4,6,60,editTeam==2?Team.Blue:editTeam==1?Team.Red:Team.Neutral,false);
                }
                var text=Hud.Label(rect,"Caption",model==null?title:title.Replace(" ","\n"),width<100||tile||model!=null?16:18,ink);
                text.FillParent(OzH.C,tile||model!=null?68:4,0,4,0);text.graphic.raycastTarget=false;
            }
            tip??=title switch
            {
                "Move flags"=>"Drag a flag inside its territory.",
                "Select"=>SelectionHelp,
                "Erase all"=>"Restore natural ground. Forts and flags stay in place.",
                "Select section"=>"Select roads and junctions. Shift adds. Ctrl removes. Drag selected roads to move them.",
                "<"=>"Previous item or page.",
                ">"=>"Next item or page.",
                "Create bridges"=>"Drag between two banks to create a bridge. Start on its deck to extend it.",
                "Fill water"=>"Drag a rectangle to paint "+WaterName.ToLowerInvariant()+" on clear ground.",
                "Dress area"=>"Drag to decorate open tiles with a mix or a single resource at the selected density.",
                "Clear area"=>"Remove painted details in a rectangle. Keep naturally generated scenery.",
                "Tile"=>"Click a palette item to pick it up as a one-tile brush. Drag to paint.",
                "Hot lava" or "Crust" or "Clear lava"=>TerrainHelp(title),
                "Lift detail"=>"E   Remove only painted details. Preserve other terrain.",
                "Thin forest"=>"Brush over the forest to remove trees and keep the terrain.",
                "Bridge"=>"Click a bridge to change its condition. Drag along the bank to move the crossing.",
                "Draw road"=>"Drag to lay a two-tile road. E switches to the road eraser.",
                "Erase road"=>"E   Click to erase the highlighted road section. Units stay in place.",
                "Place"=>"Drag from the palette to place an item. A red cross marks an invalid drop.",
                "Add rocks"=>"Drag a rectangle. Rocks fill free ground and follow existing shores.",
                "Slow water"=>SurfaceTip,
                "Dry ground"=>"Drain "+SurfaceName+" inside a rectangle. Deep water remains.",
                "PAINT"=>"Freehand water and rocks, eraser, multiple selection, wand and rotation.",
                "GRID" or "Borders"=>"Move a border and its opposite or rebuild all territories at once.",
                "LAND"=>"Draw and move roads, fill rectangles, move rocks or edit bridges.",
                "PLACE"=>"Choose an item and owner, then click a clear tile. Mirror places the opposite team too.",
                "Rocks"=>"K   Paint rocks on clear ground. Roads, water and occupied tiles are protected.",
                "Eraser"=>"E   Restore ground in this category only.",
                "Forest"=>CategoryTips[12],
                "Box"=>"M   Select a rectangle in this category. Drag inside the selection to move it.",
                "Wand"=>"W   Click a tile to select the connected area in this category.",
                "Deselect"=>"Clear the terrain selection without changing the map.",
                "Grow"=>"G   Expand by one tile on free ground. Obstacles and shores stay in place.",
                "Shrink"=>"Remove one outer layer. Thin parts may disappear. Ctrl Z restores the selection contents.",
                "Rotate"=>"R   Turn the selection clockwise by 90 degrees around its centre.",
                "Erase"=>"Delete   Restore ground beneath the selection.",
                "Mirror both sides" or "MIRROR BOTH SIDES"=>"Repeat this action on the opposite side, rotated through 180 degrees.",
                "Owner"=>"Select a team and click a deployed unit or cannon to transfer it.",
                "Starting slots"=>"Choose a slot to open the lobby gallery.",
                "Fort turrets"=>"Drag a cannon onto a fort mount.",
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
                _ when title.StartsWith("REMOVE")=>"Restore ground under selected roads. Keep units and objects.",
                _ when title.StartsWith("Slot ")=>"Inspect this deployment slot before replacing its contents.",
                _=>null
            };
            if(icon!=null)tip=ToolName(title)+(tip==null?"":"     "+tip);
            if(tip!=null&&hoverBox)AddLobbyTip(rect,hoverText,tip,hoverBox);
            return rect;
        }
        int brushWidth=3;
        BorderSymmetry gridAxis;
        (int columns,int rows) gridChoice;
        HashSet<P> terrainPick=new();
        void ToggleMirror()
        {
            editMirror=!editMirror;
            terrainPick.Clear();ClearRoads();
        }
        void ChangeTab(int tab)
        {
            cameraTool=CameraTool.Edit;editTab=tab;editTool=EditTools[tab][0];editTeam=editKind=0;
            editType=Category switch{"Cannons"=>1,"Vehicles"=>2,"Robots"=>3,"Buildings"=>4,_=>0};
            ClearRoads();terrainPick.Clear();editMessage="";
            if(tab==4&&retouch.Grid.planet=="volcanic")editTool="Hot lava";
            if(tab==13||tab==14)brushWidth=1;
            else if(tab==2&&brushWidth==1)brushWidth=3;
        }
        void Shape(string operation,P delta=default)
        {
            HashSet<P> updated=null;
            ApplyEdit(()=>Surface(()=>updated=retouch.Reshape(terrainPick,operation,delta)),()=>terrainPick=updated);
        }
        void TerritoryTools(RectTransform panel)
        {
            EditButton(panel,"Center flags",15,202,369,()=>ApplyEdit(retouch.CenterFlags),
                tip:"Move each flag to the nearest free tile reachable from both forts in its territory.");
            Label(panel,"Border symmetry",16,263,366,19,StudioText);
            void Axis(string title,int left,int width,BorderSymmetry axis,string tip)=>
                EditButton(panel,title,left,298,width,()=>{gridAxis=axis;gridChoice=default;},selectedChoice:gridAxis==axis,tip:tip);
            Axis("Horizontal",15,140,BorderSymmetry.Horizontal,"Reflect across the horizontal axis, top to bottom.");
            Axis("Vertical",161,117,BorderSymmetry.Vertical,"Reflect across the vertical axis, left to right.");
            Axis("180 deg",284,100,BorderSymmetry.HalfTurn,"Repeat a divider move after a half turn.");
            Label(panel,"Columns x rows    /    "+OzMapRetouch.MinimumSide+" x "+OzMapRetouch.MinimumSide+" tiles minimum",16,359,368,17,StudioText);
            var current=retouch.GridSize();
            for(int y=2;y<=OzMapRetouch.MaximumBands;y++)
                for(int x=2;x<=OzMapRetouch.MaximumBands;x++)
                {
                    var choice=(x,y);
                    bool fits=retouch.CanRegrid(x,y,gridAxis);
                    var button=EditButton(panel,x+"x"+y,16+(x-2)*53,392+(y-2)*48,49,()=>gridChoice=choice,
                        enabled:fits,selectedChoice:gridChoice==choice&&fits,
                        tip:(current==choice?"Current dimensions. ":"")+(fits?"Preview "+x+" columns and "+y+" rows. Apply grid replaces borders and redistributes flags.":
                            "This layout conflicts with a fort, the minimum size or the chosen axis."));
                    if(current==choice)Hud.Border(button,new Color32(102,242,255,255),3);
                    var hover=button.gameObject.AddComponent<OzGridHover>();
                    hover.show=()=>activePointer&&activePointer.gridTool?activePointer:null;
                    hover.columns=x;hover.rows=y;hover.fits=fits;
                }
            EditButton(panel,"Apply grid",15,736,369,()=>ApplyEdit(()=>retouch.Regrid(gridChoice.columns,gridChoice.rows,editMirror,gridAxis)),
                true,retouch.CanRegrid(gridChoice.columns,gridChoice.rows,gridAxis),tip:"Replace borders and redistribute flags. Ctrl Z restores the layout.");
            Hud.Label(panel,"Grid hint","Cyan frame = current grid. Hover to preview borders. Drag a cyan divider to resize. Purple shows its partner.",18,OzUi.Ink2).Body(17,797,365);
        }
        void PaintTools(RectTransform panel)
        {
            if(editTab==3)
            {
                TerritoryTools(panel);
                return;
            }
            if(Freehand)
            {
                BrushSettings(panel);
            }
            else
            {
                EditButton(panel,"Deselect",15,322,369,terrainPick.Clear);
                Label(panel,terrainPick.Count+" tiles selected",16,391,366,21,OzUi.Ink);
                int i=0;
                foreach(string action in new[]{"Grow","Shrink","Rotate","Erase"})
                    EditButton(panel,action,15+i++*94,430,88,()=>Shape(action),enabled:terrainPick.Count!=0);
                Hud.Label(panel,"Select hint","Box selects "+(editTab==4?SurfaceName:Category.ToLowerInvariant())+" in a rectangle. Wand selects a connected area.\n\n"+SelectionHelp+"\n\nW  Wand     M  Box     R  Rotate\nG  Grow     Del  Erase",19,OzUi.Ink2).Body(17,514,364);
            }
        }
        void ResizeBrush(int delta)
        {
            brushWidth=Mathf.Clamp(brushWidth+delta,1,Math.Min(retouch.Grid.width,retouch.Grid.height));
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
                string title=ToolName(mode);
                EditButton(panel,title,18+i*123,522,118,()=>{
                    cameraTool=CameraTool.Edit;editTool=mode;terrainPick.Clear();editMessage="";
                },selectedChoice:editTool==mode,tip:TerrainHelp(mode));
            }
            string hint=TerrainHelp(editTool);
            Hud.Label(panel,"Biome tool",hint,19,OzUi.Ink2).Body(20,602,358);
            if(Freehand)Hud.Label(panel,"Brush keys","Ctrl + wheel   Brush size      E   Erase",18,StudioAccent).Body(20,820,358);
        }
        string TerrainHelp(string mode)=>mode switch
        {
            "Ice"=>"Paint fresh ice on clear land or water. Vehicles can cross it, crack it and break through during play.",
            "Thaw"=>"Brush over painted ice to restore shallow water.",
            "Ravine"=>"Drag a strip 4 to 13 tiles wide. Both slopes follow the strip. A ravine blocks passage.",
            "Fill ravine"=>"Click a ravine to restore the ground across its connected floor and slopes.",
            "Crust" or "Hot lava"=>"Paint lava or change its surface. Normal routes avoid both kinds. Ordered robots can enter under the lava rule.",
            "Clear lava"=>"Restore dry ground on lava tiles only.",
            "Eraser"=>"Restore dry ground under "+SurfaceName+".",
            _=>"Drag to paint "+WaterName.ToLowerInvariant()+". Robots move at 70% speed. Ordinary ground vehicles cannot cross."
        };
        void BrushSettings(RectTransform panel)
        {
            Label(panel,"Brush size",20,210,354,21,StudioText);
            var widthSlider=SliderRow(panel,"Width",258,Math.Min(retouch.Grid.width,retouch.Grid.height),out var wValue,
                "Drag or scroll to set the round brush diameter in tiles.");
            var preview=Hud.Node("Brush footprint",panel).gameObject.AddComponent<RetouchIcon>();
            preview.kind="Footprint";preview.color=StudioAccent;preview.raycastTarget=false;
            void UpdateBrush()
            {
                widthSlider.SetValueWithoutNotify(brushWidth);
                wValue.Set(brushWidth==1?"1 tile":brushWidth+" tiles");
                float size=Mathf.Min(15f*brushWidth,132f);
                preview.rectTransform.TL(200-size/2,438-size/2,size,size);
                if(activePointer)activePointer.brushWidth=brushWidth;
            }
            widthSlider.onValueChanged.AddListener(n=>{brushWidth=(int)n;UpdateBrush();});
            if(editTab==4){UpdateBrush();preview.enabled=false;TerrainOptions(panel);return;}
            if(editTab==13)
            {
                UpdateBrush();preview.enabled=false;ResourcePalette(panel,true);return;
            }
            Sheet(panel,"Brush sample",21,352,358,172,StudioBase);
            preview.transform.SetAsLastSibling();UpdateBrush();
            Hud.Label(panel,"Stroke hint",editTab==14?"Paint over objects or terrain to restore natural ground. Forts and flags are protected. Drag them in Forts or Territories.":editTab==12?CategoryTips[12]:"Drag to paint. Release to finish a stroke. Eraser restores ground in this category.",19,OzUi.Ink2).Body(20,602,354);
            Hud.Label(panel,"Keys","Ctrl + wheel    Brush size\n[   ]    Smaller / larger     E    Eraser",18,StudioAccent).Body(20,820,354);
        }
        void ResourcePalette(RectTransform panel,bool manual)
        {
            int y=350;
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
                    tileCode=item.Code;brushWidth=1;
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
            foreach(int index in new[]{14,0,2,4,12,5,3,6,7,8,1,9,10,11,13})
            {
                if(index==12&&retouch.Grid.planet!="jungle")continue;
                int y=12+55*i++;
                EditButton(rail,Categories[index],5,y,48,()=>{ChangeTab(index);editWide=false;},
                    enabled:!editCompare,selectedChoice:editTab==index,tip:index==4?SurfaceTip:CategoryTips[index],icon:Categories[index]);
                if(editTab==index)Sheet(rail,"Active",0,y+6,3,32,StudioAccent);
            }
        }
        void SetEditorSlot(bool gun,bool blue,int slot,string type)
        {
            ApplyEdit(()=>{
                retouch.Slot(gun,blue,slot,type);
                if(editMirror)retouch.Slot(gun,!blue,slot,type);
            });
        }
        void FortCards(RectTransform panel)
        {
            bool gun=editTool=="Fort turrets";
            bool blue=editTeam==2;
            for(int i=1;i<=2;i++)
            {
                int team=i;
                EditButton(panel,Owners[i].ToUpperInvariant(),15+(i-1)*188,202,181,()=>editTeam=team,selectedChoice:editTeam==team);
            }
            if(!gun)
            {
                var slots=retouch.Map.StartingVehicleChoices(blue);
                for(int i=0;i<4;i++)
                {
                    int slot=i;
                    string item=slots.ElementAtOrDefault(i)??"";
                    EditButton(panel,string.IsNullOrEmpty(item)?"Empty "+(i+1):UnitName(item),15+i%2*187,278+i/2*82,181,
                        ()=>{editSlot=slot;editDialog="Starting slots";},tip:"Open the lobby unit gallery for this slot.",model:item);
                }
                Hud.Label(panel,"Army help","Click a slot to choose a starting unit or empty it. Mirror applies the same choice to both teams.",19,OzUi.Ink2).Body(18,462,360);
                return;
            }
            var types=Choices();
            var allowed=retouch.Map.ProductionChoices();
            for(int i=1;i<types.Length;i++)
            {
                int index=i;
                string item=types[i];
                bool unlocked=allowed.Contains(item);
                void Choose(){editKind=index;cameraTool=CameraTool.Edit;}
                var card=EditButton(panel,UnitName(item),15+(i-1)%2*187,278+(i-1)/2*82,181,Choose,
                    enabled:unlocked,selectedChoice:i==editKind,model:item,
                    tip:unlocked?"Drag onto a highlighted mount or click a mount after selecting a cannon.":"Unavailable at this factory technology.");
                if(!unlocked)continue;
                var drag=card.gameObject.AddComponent<OzDragItem>();
                drag.target=()=>activePointer;drag.select=Choose;drag.finished=PortfolioRefresh;
            }
            EditButton(panel,"Clear mount",15,452,369,()=>editKind=0,selectedChoice:editKind==0,
                tip:"Choose this tool and click a mount to remove its cannon.");
            Hud.Label(panel,"Mount help","Drag a gun onto any highlighted mount. Mirror equips the other fort too. Drag the fort itself to move it.",19,OzUi.Ink2).Body(18,521,360);
        }
        void BuildEditTools()
        {
            var panel=Sheet(root,"Properties",74,78,400,914,StudioPanel);
            Label(panel,editTab==4?"Terrain  /  "+retouch.Grid.planet:Category,20,20,362,26,StudioText);
            Sheet(panel,"Divider",18,64,364,1,StudioRaised);
            string toolCaption=editTool=="Tile"?"Brush   /   "+retouch.Palette.First(p=>p.Code==tileCode).Label:editTool;
            if(editTab==4)toolCaption=ToolName(editTool);
            Label(panel,cameraTool==CameraTool.Edit?toolCaption:cameraTool.ToString(),20,147,360,20,StudioAccent);
            var options=editTab==4&&retouch.Grid.planet=="volcanic"?new[]{"Hot lava","Clear lava","Box","Wand"}:EditTools[editTab];
            var toolRow=Hud.Node("Tools",panel).TL(16,84,options.Length*61-6,44);
            for(int i=0;i<options.Length;i++)
            {
                string name=options[i];
                EditButton(toolRow,name,i*61,0,55,()=>{
                    if(Painting&&name is "Hot lava" or "Clear lava" or "Slow water" or "Rocks" or "Eraser" or "Forest" or "Thin forest")terrainPick.Clear();
                    cameraTool=CameraTool.Edit;editTool=name;ClearRoads();editKind=0;editMessage="";
                    if(name=="Place")editTeam=0;
                    if(name=="Starting slots"||name=="Fort turrets")editTeam=1;
                    if(name=="Fort turrets")editKind=1;
                },selectedChoice:editTool==name&&cameraTool==CameraTool.Edit,icon:name=="Rocks"?"Paint rocks":name=="Forest"?"Paint forest":name=="Slow water"?"Paint water":name);
            }
            if(Examining)
            {
                Hud.Label(panel,"Camera controls","Left or middle drag to pan. Right drag to rotate and tilt. Scroll to zoom.\n\nChoose any editing tool to restore the full map and resume editing.",20,OzUi.Ink2).Body(17,207,360);
                return;
            }
            if(editTool=="Move flags")
            {
                Hud.Label(panel,"Move flags help","Drag a flag directly onto clear ground in its territory. Mirror moves the opposite flag too.",19,OzUi.Ink2).Body(17,207,360);
                EditButton(panel,"Center flags",15,360,369,()=>ApplyEdit(retouch.CenterFlags));
                return;
            }
            if(editTool=="Select")
            {
                Label(panel,"Select "+ObjectCategory.ToLowerInvariant(),16,209,366,21,StudioText);
                Hud.Label(panel,"Selection instructions",ProtectedSelection?SelectionHelp:SelectionHelp+"\n\n"+(Category=="Eraser"?"Delete restores natural ground. Forts and flags are protected.":
                    "Only "+ObjectCategory.ToLowerInvariant()+" can be moved here. Drag directly on the map."),19,OzUi.Ink2).Body(17,263,360);
                EditButton(panel,"Deselect",15,492,369,ClearRoads);
                return;
            }
            if(editTool is "Ravine" or "Fill ravine"){TerrainOptions(panel);return;}
            if(editTool=="Create bridges")
            {
                EditButton(panel,"Intact",18,340,175,()=>brokenSpan=false,selectedChoice:!brokenSpan,tip:"Build an intact bridge.");
                EditButton(panel,"Destroyed",201,340,175,()=>brokenSpan=true,selectedChoice:brokenSpan,tip:"Start broken.");
            }
            if(editTool is "Dress area" or "Clear area"){AreaSettings(panel);return;}
            if(editTab==3||Painting&&(Freehand||editTool is "Box" or "Wand")){PaintTools(panel);return;}
            string hint=editTool switch{
                "Select section"=>"Click or drag over sections and junctions.\n"+SelectionHelp+"\nObjects stay in place.",
                "Bridge"=>"Red X destroys an intact bridge. Green wrench repairs a broken one. Click to switch. Mirror also changes a matching bridge. Drag sideways to move.",
                "Create bridges"=>"Drag between dry banks. Width is automatic. Blue guides the first 6 tiles. Release on green. Drag from a deck to extend it. Limit 34 tiles.",
                "Fill water"=>"Drag a rectangle to paint "+WaterName.ToLowerInvariant()+" on clear ground.",
                "Draw road"=>"Drag to draw a road with a square turn. Press E to erase a section or Ctrl Z to undo the whole drawing.",
                "Erase road"=>"Click a section or junction to restore natural ground. Units and objects stay in place. Ctrl Z undoes the edit.",
                "Add rocks"=>"Draw a box. Rocks adapt to water, roads and occupied tiles.",
                "Slow water"=>SurfaceTip,
                "Dry ground"=>"Draw a box to drain "+SurfaceName+".",
                _=>"Drag an object. Keep forts and flags in their territory."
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
            if(editTool=="Select section")
            {
                EditButton(panel,"REMOVE SELECTED ("+editCells.Count+")",15,335,369,
                    ()=>ApplyEdit(()=>retouch.Clear(retouch.WithOrphanJunctions(editCells))),true,editCells.Count!=0);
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
                    if(Category=="Robots")caption+=" ×"+OzPortfolioKit.SquadSize(item);
                    void SelectModel(){editKind=index;cameraTool=CameraTool.Edit;}
                    var card=EditButton(panel,caption,15+(i%2)*187,(army?276:203)+(i/2)*82,181,
                        SelectModel,selectedChoice:i==editKind,
                        tip:caption+"   Drag onto the map or select and click a clear tile. A red cross marks an invalid drop.",
                        model:item);
                    var drag=card.gameObject.AddComponent<OzDragItem>();
                    drag.target=()=>activePointer;
                    drag.select=SelectModel;
                    drag.finished=PortfolioRefresh;
                }
                hint=Category=="Robots"?"Each click places one full squad. The number on each card shows the squad size.":
                    "Drag a model onto the map, or select it and click to place. A red cross marks a blocked tile.";
            }
            if(editTool is "Starting slots" or "Fort turrets"){FortCards(panel);return;}
            int top=editTool switch
            {
                "Place"=>630,
                "Starting slots" or "Fort turrets"=>682,
                "Select section" or "Owner"=>486,
                _=>221
            };
            Hud.Label(panel,"Tool hint",hint,19,OzUi.Ink2).Body(18,top,362);
            if(Category=="Roads"&&retouch.Warning)AdvicePanel(panel);
            else Hud.Label(panel,"Camera keys","Wheel: zoom    Space + drag: pan\nExamine for camera controls",16,OzUi.Muted).Body(18,776,362);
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
                    editTool=tab==4&&retouch.Grid.planet=="volcanic"?"Hot lava":EditTools[tab][0];
                    editType=tab==9?2:0;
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
        internal static void Add(RectTransform parent,string name,float x,float y,float size,Color ink,bool accent)
        {
            string glyph=name switch
            {
                "Robots"=>"robot","Vehicles"=>"tank","Forts"=>"fort","Buildings"=>"factory",
                "Cannons"=>"cannon","Supplies"=>"grenade","Bridges" or "Create bridges"=>"bridge",
                "Fort turrets"=>"gatling","Territories"=>"map","Move flags"=>"flag","Decor"=>"cube",
                "Place"=>"pin","Owner"=>"star","Reset"=>"repeat","Hot lava"=>"flame",
                "Select" or "Select section"=>"crosshair","Box"=>"fit","Bridge"=>"wrench",_=>null
            };
            var sprite=glyph==null?null:OzKit.GetSprite(Hud.IconRel(glyph,size));
            if(accent)ink=name switch
            {
                "Forest" or "Paint forest" or "Decor"=>new Color32(153,219,153,255),
                "Paint water" or "Water" or "Fill water" or "Ice" or "Bridges" or "Create bridges"=>new Color32(128,217,247,255),
                "Erase all" or "Erase road" or "Eraser" or "Clear area" or "Lift detail" or "Clear lava"=>new Color32(255,154,119,255),
                "Robots" or "Vehicles" or "Forts" or "Buildings" or "Cannons" or "Supplies" or "Hot lava"=>new Color32(255,193,111,255),
                _=>ink
            };
            Graphic graphic;
            if(sprite)
            {
                var image=Hud.Img(parent,"Symbol",ink);image.sprite=sprite;image.preserveAspect=true;graphic=image;
            }
            else
            {
                var symbol=Hud.Node("Symbol",parent).gameObject.AddComponent<RetouchIcon>();
                symbol.kind=name;symbol.color=ink;graphic=symbol;
            }
            graphic.raycastTarget=false;graphic.rectTransform.TL(x,y,size,size);
            var shadow=graphic.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectDistance=new Vector2(0,-1.5f);shadow.effectColor=new Color(0,0,0,.7f);
        }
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
                case "Roads":Path(3,22,8,2);Path(21,22,16,2);Path(12,3,12,8);Path(12,13,12,20);break;
                case "Hot lava":case "Water":case "Slow water":
                    Path(12,2,5,12,5,17,9,21,15,21,19,17,19,12,12,2);Path(9,14,9,16,12,18);break;
                case "Paint rocks":
                    Path(2,21,3,12,8,7,13,10,18,20,2,21);Path(3,12,10,15,13,10);
                    Path(18,1,18,11);Path(13,6,23,6);break;
                case "Add rocks":
                    Box(2,2,20,20);Path(6,17,7,11,11,7,16,10,18,17,6,17);Path(7,11,13,13,16,10);break;
                case "Rocks":
                    Path(2,19,3,10,9,4,16,6,22,16,20,20,2,19);Path(3,10,12,12,16,6);Path(12,12,14,20);break;
                case "Create bridges":Path(2,17,22,17);Path(3,11,3,22);Path(21,11,21,22);Path(7,6,17,6);Path(12,1,12,11);break;
                case "Bridge":Path(2,8,2,3,7,3);Path(17,3,22,3,22,8);Path(2,16,2,21,7,21);Path(17,21,22,21,22,16);
                    Path(5,12,19,12);Path(7,8,7,16);Path(17,8,17,16);break;
                case "Bridges":
                    Path(1,14,23,14);Path(5,21,5,3);Path(19,21,19,3);Path(1,10,5,5,9,9,15,9,19,5,23,10);break;
                case "Territories":case "Borders":Box(3,3,18,18);Path(10,3,10,21);Path(3,11,10,11);Path(10,15,21,15);break;
                case "Fort turrets":Box(3,3,18,18);Ring(12,12,5,5);Path(12,12,19,5);break;
                case "Forts":
                    Path(3,4,3,21,21,21,21,4,17,4,17,9,14,9,14,4,10,4,10,9,7,9,7,4,3,4);Box(10,15,4,6);break;
                case "Buildings":Path(3,21,3,3,7,3,7,12,14,7,14,12,21,7,21,21,3,21);Path(7,16,11,16);Path(14,16,18,16);break;
                case "Cannons":Ring(10,14,6,6);Path(13,9,19,3,22,6,16,12);Path(2,20,20,20);break;
                case "Robots":Box(3,6,18,13);Path(12,6,12,1);Path(8,10,8,14);Path(16,10,16,14);Path(9,16,15,16);break;
                case "Starting slots":Box(2,3,8,8);Box(14,3,8,8);Path(2,16,22,16);Path(2,21,22,21);break;
                case "Vehicles":
                    Path(2,17,2,11,6,11,9,6,16,6,19,11,22,11,22,17,2,17);Ring(6,18,2,2);Ring(18,18,2,2);break;
                case "Supplies":Box(3,7,18,14);Path(8,7,8,3,16,3,16,7);Path(9,14,15,14);Path(12,11,12,17);break;
                case "Tiles":Box(2,2,8,8);Box(14,2,8,8);Box(2,14,8,8);Box(14,14,8,8);break;
                case "Tile":Path(3,14,11,14,11,22,3,22,3,14);Path(9,13,17,3,21,6,12,16);break;
                case "Decor":Path(2,12,12,3,22,12,19,12,19,21,5,21,5,12,2,12);Box(10,14,4,7);break;
                case "Dress area":Box(2,2,20,20);Path(6,17,16,7);Path(7,6,7,10);Path(5,8,9,8);Path(16,14,16,19);Path(13,17,19,17);break;
                case "Paint water":Path(9,4,2,15,4,20,9,22,14,20,16,15,9,4);Path(18,1,18,11);Path(13,6,23,6);break;
                case "Thin forest":case "Paint forest":
                    Path(8,3,2,13,5,13,1,19,15,19,11,13,14,13,8,3);Path(8,19,8,23);
                    Path(14,6,23,6);if(kind=="Paint forest")Path(19,1,19,11);break;
                case "Forest":Path(12,2,4,12,8,12,3,18,21,18,16,12,20,12,12,2);Path(12,18,12,23);break;
                case "Edit":Path(4,3,20,13,13,14,17,21,14,22,10,15,5,20,4,3);break;
                case "Pan":
                    Path(2,12,22,12);Path(12,2,12,22);Path(6,8,2,12,6,16);Path(18,8,22,12,18,16);Path(8,6,12,2,16,6);Path(8,18,12,22,16,18);break;
                case "Rename":case "Draw road":Path(3,21,4,16,17,3,21,7,8,20,3,21);Path(14,6,18,10);break;
                case "Undo":Path(9,3,3,9,9,15);Path(3,9,16,9,20,13,20,20);break;
                case "Redo":Path(15,3,21,9,15,15);Path(21,9,8,9,4,13,4,20);break;
                case "Reset":Path(4,3,4,10,11,10);Path(4,10,8,5,14,4,19,7,21,13,18,19,12,21,6,18);break;
                case "Select":case "Box":case "Select section":
                    Path(3,9,3,3,9,3);Path(15,3,21,3,21,9);Path(3,15,3,21,9,21);Path(15,21,21,21,21,15);break;
                case "Wand":Path(3,21,14,10,11,7,1,18,3,21);Path(17,2,17,7);Path(18,10,23,10);Path(18,14,21,17);Path(10,2,13,5);break;
                case "Erase all":case "Erase road":case "Clear lava":case "Lift detail":case "Clear area":case "Dry ground":case "Eraser":Path(2,14,14,2,22,10,11,21,9,21,2,14);Path(7,9,15,17);Path(9,21,22,21);break;
                case "Fill water":Path(2,13,11,4,19,12,10,21,2,13);Path(6,1,13,8);Ring(20,19,2,2);break;
                case "Move flags":Path(5,22,5,2,20,6,5,11);Path(11,17,22,17,18,13);Path(22,17,18,21);break;
                case "Ice":Path(12,1,12,23);Path(2,6,22,18);Path(2,18,22,6);break;
                case "Thaw":case "Fill ravine":Path(3,14,9,20,21,5);Path(2,5,8,5);break;
                case "Crust":Path(2,18,8,6,14,11,18,4,22,18,2,18);Path(8,6,12,14,9,18);break;
                case "Ravine":Path(4,2,9,10,5,22);Path(16,2,20,10,16,22);break;
                case "Owner":Ring(12,7,4,4);Path(4,21,4,17,8,14,16,14,20,17,20,21);break;
                default:Plus();break;
            }
        }
    }

    // Text is rendered by the HUD, independently of the resolution of the map texture.
    internal sealed class OzEditCaption : MonoBehaviour,IPointerMoveHandler,IPointerEnterHandler,IPointerExitHandler
    {
        OzEditPointer pointer;
        RawImage image;
        ZMapData grid;
        string water;
        RectTransform panel;
        OzText label;
        P last=new(-1,-1);
        OzPortfolioKit.Preview cameraView;
        internal void Bind(OzEditPointer source,RawImage surface,ZMapData map,string waterName,OzPortfolioKit.Preview view=null)
        {
            pointer=source;image=surface;grid=map;water=waterName;cameraView=view??source?.view;
        }
        string NameAt(P p,Vector2 viewport)
        {
            var hit=cameraView?.PickItem(viewport);
            if(hit==null&&(p.x<0||p.y<0||p.x>=grid.width||p.y>=grid.height))return null;
            if(hit==null)foreach(var o in grid.objects)
            {
                if(!OzMapRetouch.Bounds(o).Contains(p))continue;
                hit=o;
                if(o.ot!=2)break; // Prefer a turret over its fort.
            }
            if(hit!=null)
            {
                if(hit.ot==5&&hit.at?.Length!=1)return DuelMenus.UnitName(hit.Type)+" squad ×"+OzPortfolioKit.SquadSize(hit.Type);
                if(OzMapRetouch.Bridge(hit))return hit.health_percent==0?"Destroyed bridge":"Bridge";
                return hit.Type switch
                {
                    "repair"=>"Repair center","fort_front" or "fort_back"=>"Fort","flag"=>"Territory flag",
                    "rock"=>"Rock",_=>DuelMenus.UnitName(hit.Type)
                };
            }
            int i=p.y*grid.width+p.x;
            var detail=OzPortfolioMap.DetailAt(grid,i);
            if(detail!=null)return detail.Label;
            if(grid.LavaAt(p.x,p.y))return grid.LavaKind(p.x,p.y)==1?"Lava crust":"Hot lava";
            if(grid.tiles?.Length==grid.classes.Length)
            {
                int code=grid.tiles[i];
                if(code==ZMapData.FreshIce)return "Fresh ice";
                if(code==OzPortfolioMap.JungleForest)return "Forest";
                if(grid.planet=="jungle"&&code is OzPortfolioMap.GeneratedJungleRavineFloor or 75 or 70 or 74 or 77)return "Ravine";
            }
            if(grid.IceKind(p.x,p.y)>=2)return "Ice";
            return grid.ClassAt(p.x,p.y) switch
            {
                ZClass.Road=>"Road",ZClass.Water=>water,ZClass.DeepWater=>grid.planet=="city"?"Deep canal":"Deep water",
                ZClass.Impassable=>"Impassable terrain",_=>null
            };
        }
        public void OnPointerEnter(PointerEventData e)=>OnPointerMove(e);
        public void OnPointerMove(PointerEventData e)
        {
            if(e.dragging||pointer&&(pointer.dragging||pointer.navigating||pointer.paletteDrop||pointer.resizing)||!Application.isFocused)
            {Hide();return;}
            var rt=image.rectTransform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt,e.position,e.enterEventCamera,out var local);
            var pos=Rect.PointToNormalized(rt.rect,local);
            var uv=Rect.NormalizedToPoint(image.uvRect,pos);
            var viewport=uv;
            if(cameraView!=null)uv=cameraView.MapPointAt(uv);
            var tile=new P(Mathf.FloorToInt(uv.x*grid.width),Mathf.FloorToInt((1-uv.y)*grid.height));
            if(tile!=last)
            {
                last=tile;
                var text=NameAt(tile,viewport);
                if(text==null){if(panel)panel.gameObject.SetActive(false);return;}
                if(!panel)
                {
                    panel=Hud.Img(rt,"Map caption",new Color32(9,15,23,240)).rectTransform;
                    panel.pivot=Vector2.one*.5f;
                    label=Hud.Label(panel,"Name","",20,Color.white).FillParent();
                    label.graphic.raycastTarget=false;
                }
                panel.gameObject.SetActive(true);label.Set(text);
                panel.sizeDelta=new Vector2(Mathf.Min(rt.rect.width-6,label.WidthAt(text)+26),34);
                label.FillParent(OzH.C,6,0,6,0,panel.sizeDelta.x);
            }
            if(!panel||!panel.gameObject.activeSelf)return;
            float margin=panel.sizeDelta.x*.5f+3;
            float x=Mathf.Clamp(pos.x*rt.rect.width,margin,rt.rect.width-margin);
            float y=pos.y*rt.rect.height;
            panel.anchorMin=panel.anchorMax=Vector2.zero;
            panel.anchoredPosition=new Vector2(x,y<88?y+66:y-66);
        }
        void Hide(){last=new P(-1,-1);if(panel)panel.gameObject.SetActive(false);}
        public void OnPointerExit(PointerEventData e)=>Hide();
        void OnDisable()=>Hide();
        void OnApplicationFocus(bool focused){if(!focused)Hide();}
    }

    internal sealed class OzGridHover : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        internal Func<OzEditPointer> show;
        internal int columns,rows;
        internal bool fits;
        OzEditPointer target;
        public void OnPointerEnter(PointerEventData e)
        {
            target=show();
            if(target)target.PreviewGrid(this);
        }
        public void OnPointerExit(PointerEventData e)=>Clear();
        void OnDisable()=>Clear();
        void Clear()
        {
            if(target&&target.gridHover==this)target.PreviewGrid(null);
            target=null;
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
            select();if(target())target().paletteDrop=true;
        }
        public void OnDrag(PointerEventData e)=>target()?.DropItem(e,false);
        public void OnEndDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            var pointer=target();pointer?.DropItem(e,true);if(pointer)pointer.paletteDrop=false;
            finished();
        }
    }

    internal sealed class OzEditPointer : MonoBehaviour, IPointerDownHandler,IPointerUpHandler,IDragHandler,IScrollHandler,IPointerMoveHandler,IPointerEnterHandler,IPointerExitHandler
    {
        internal Func<P,P,bool,(RectInt footprint,string error)> inspect;
        internal Action<string> explain;
        internal RectInt footprint;
        PickMode previewMode;
        internal bool showing,blocked,creatingBridge,placing;
        internal bool ShortBridge=>creatingBridge&&Math.Max(footprint.width,footprint.height)<OzMapRetouch.MinSpan;
        internal HashSet<P> eraseCells;
        internal Vector2 cursor;
        P from,to,halfTile;
        internal Vector2 placementPoint;
        bool moving;
        internal OzMapRetouch layout,bridgeEditor;
        internal bool? repairBridge;
        internal bool pairedBridge;
        RenderTexture placementFrame;
        OzPortfolioMap proposal;
        bool repaintDetails,previewFailed;
        internal Func<HashSet<P>,OzPortfolioMap> brushPreview;
        internal bool detailBrush;
        internal void Propose(OzPortfolioMap candidate,bool details=false)
        {
            if(view==null||previewFailed)return;
            proposal=candidate;repaintDetails=details;
        }
        void ClearProposal()
        {
            proposal=null;
            if(placementFrame&&Image&&Image.texture==placementFrame)Image.texture=view?.Texture;
        }
        void LateUpdate()
        {
            if(proposal==null||view==null)return;
            var candidate=proposal;proposal=null;
            if(readOnly||navigating||!Application.isFocused)return;
            try
            {
                if(!placementFrame)placementFrame=RenderTexture.GetTemporary(view.Texture.descriptor);
                view.RenderPlacement(OzPortfolioKit.PreviewGrid(candidate),placementFrame,repaintDetails);
                Image.texture=placementFrame;
            }
            catch(Exception e)
            {
                ClearProposal();previewFailed=true;
                Debug.LogWarning("Placement preview unavailable: "+e.Message);
            }
        }
        void HideTarget()
        {
            ClearProposal();
            if(!showing)return;
            showing=false;RefreshMarks();explain(null);
        }
        void ShowTarget(Vector2 uv,bool drag)
        {
            if(inspect==null||readOnly)return;
            cursor=uv;RefreshMarks();
            placementPoint=MapPosition(uv);
            var snap=P.FloorToInt(placementPoint*2);
            var b=P.FloorToInt(placementPoint);
            var a=drag?Tile(start):b;
            if(showing&&(!placing||halfTile==snap)&&from==a&&to==b&&moving==drag&&previewDrop==paletteDrop&&previewMode==Mode)return;
            previewMode=Mode;previewDrop=paletteDrop;
            showing=true;from=a;to=b;moving=drag;halfTile=snap;
            ClearProposal();
            var result=inspect(a,b,drag);
            footprint=result.footprint;
            blocked=result.error!=null;
            if(bridgeEditor!=null)
            {
                RestoreArrow();
                if(!blocked&&!drag&&Application.isFocused&&bridgeEditor.Pick(a,"Bridges") is ZMapData.Obj bridge)
                {
                    repairBridge=bridge.health_percent==0;
                    pairedBridge=mirror&&bridgeEditor.OppositeBridge(bridge)!=null;
                    if(Cursor.visible){hidArrow=true;Cursor.visible=false;}
                }
            }
            if(creatingBridge)
            {
                int length=Math.Max(footprint.width,footprint.height);
                explain(!drag?"Drag from one bank to the other. Width is automatic.":
                    ShortBridge?$"Keep dragging  /  {Math.Max(Math.Abs(a.x-b.x),Math.Abs(a.y-b.y))+1} / {OzMapRetouch.MinSpan} tiles minimum":
                    result.error??$"{length} x 4 tiles  /  Release to apply");
                return;
            }
            explain(repairBridge.HasValue?(repairBridge.Value?"REPAIR BRIDGE":"DESTROY BRIDGE")+
                (pairedBridge?"  /  BOTH BRIDGES":"  /  THIS BRIDGE"):result.error);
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
        internal int brushWidth;
        internal bool mirror,dry,eraseAll;
        internal HashSet<P> mask,rockSites;
        internal Action<HashSet<P>> finish;
        internal readonly HashSet<P> stroke=new();
        readonly HashSet<P> dab=new();
        internal P last;
        internal BorderSymmetry gridAxis;
        internal bool brushCursor,arctic,gridTool,wand,selectionCursor,canDragSelection;
        bool previewDrop;
        internal bool paletteDrop,dragDetail;
        internal Func<P,bool> detailDrag;
        internal string selectionKind,toolIcon;
        RectTransform badge;
        void ToolAt(Vector2 uv)
        {
            if(toolIcon==null||!Application.isFocused)return;
            if(!badge)
            {
                badge=Hud.Node("Tool cursor",marks.transform);
                badge.sizeDelta=new Vector2(30,30);badge.pivot=Vector2.one*.5f;
                RetouchIcon.Add(badge,toolIcon,3,3,24,new Color32(170,245,255,255),false);
            }
            badge.gameObject.SetActive(!repairBridge.HasValue&&!navigating&&uv.x>=0&&uv.y>=0&&uv.x<=1&&uv.y<=1);
            badge.anchorMin=badge.anchorMax=uv;
            badge.anchoredPosition=new Vector2(uv.x>.94f?-30:30,uv.y<.08f?30:-30);
        }
        internal enum PickMode { Replace, Add, Subtract }
        internal static PickMode Mode=>Keyboard.current?.shiftKey.isPressed==true?PickMode.Add:
            Keyboard.current?.ctrlKey.isPressed==true?PickMode.Subtract:PickMode.Replace;
        internal static void Combine(HashSet<P> selected,HashSet<P> region)
        {
            if(Mode==PickMode.Subtract)selected.ExceptWith(region);
            else
            {
                if(Mode==PickMode.Replace)selected.Clear();
                selected.UnionWith(region);
            }
        }
        PickMode lastMode;
        void Update()
        {
            if(selectionCursor&&lastMode!=Mode){lastMode=Mode;RefreshMarks();}
        }
        internal OzMapRetouch roadSelection;
        internal bool MovingSelection=>dragging&&canDragSelection&&Mode==PickMode.Replace&&marks.selection.Contains(Tile(start));
        internal P SelectionDelta
        {
            get
            {
                if(!MovingSelection)return P.zero;
                var a=Tile(start);var delta=Tile(end)-a;
                return roadSelection?.RoadDelta(a,delta,mirror)??delta;
            }
        }
        internal bool resizing,verticalEdge;
        internal P edgeStart,edgeEnd;
        internal int edgeOffset;
        void GridAt(Vector2 uv,bool acquire)
        {
            if(!gridTool||readOnly||navigating||!Application.isFocused)return;
            cursor=uv;
            if(acquire)
            {
                RestoreArrow();
                float best=10;
                var size=Image.rectTransform.rect.size;
                Vector2 At(P tile)=>Vector2.Scale(size,Project(tile)-uv);
                var half=(At(P.right)+At(P.up))*.5f-At(P.zero);
                void Test(P a,P b,bool vertical)
                {
                    var q=At(a)-half;var v=At(b)-half-q;
                    float t=-Vector2.Dot(q,v)/Mathf.Max(.001f,v.sqrMagnitude);
                    if(t<0||t>1)return;
                    float distance=(q+t*v).magnitude;
                    if(distance>=best)return;
                    best=distance;edgeStart=a;edgeEnd=b;verticalEdge=vertical;resizing=true;
                }
                foreach(var zone in territories)
                {
                    var a=new P(zone.x,zone.y);
                    if(zone.x>layout.TerritoryBounds.xMin)Test(a,a+P.up*zone.h,true);
                    if(zone.y>layout.TerritoryBounds.yMin)Test(a,a+P.right*zone.w,false);
                }
                if(resizing)(edgeStart,edgeEnd)=layout.BorderSegment(edgeStart,verticalEdge);
                edgeOffset=0;
                if(resizing&&Cursor.visible){hidArrow=true;Cursor.visible=false;}
            }
            else if(resizing)
            {
                var delta=Tile(uv)-Tile(start);
                edgeOffset=verticalEdge?delta.x:delta.y;
            }
            RefreshMarks();
        }
        void SelectionAt(Vector2 uv)
        {
            if(!canDragSelection||navigating||!Application.isFocused)return;
            if(uv.x<0||uv.x>1||uv.y<0||uv.y>1){RestoreArrow();return;}
            if(Cursor.visible){hidArrow=true;Cursor.visible=false;}
            cursor=uv;selectionCursor=true;RefreshMarks();
        }
        bool hidArrow;
        void RestoreArrow()
        {
            if(hidArrow)Cursor.visible=true;
            hidArrow=brushCursor=selectionCursor=resizing=false;repairBridge=null;pairedBridge=false;
        }
        void OnDisable()
        {
            RestoreArrow();if(badge)badge.gameObject.SetActive(false);
            ClearProposal();
            if(placementFrame)RenderTexture.ReleaseTemporary(placementFrame);
            placementFrame=null;
        }
        void OnApplicationFocus(bool focused){if(!focused){HideTarget();RestoreArrow();if(badge)badge.gameObject.SetActive(false);RefreshMarks();}}
        public void OnPointerEnter(PointerEventData e)
        {
            if(gridTool)GridAt(UV(e),!dragging);
            if(inspect!=null&&!dragging&&!navigating)ShowTarget(UV(e),false);
            ToolAt(UV(e));
            if(canDragSelection)SelectionAt(UV(e));
            else if(mask!=null&&!readOnly&&!dragging&&!navigating)BrushAt(UV(e),false);
        }
        P Bounded(Vector2 uv)=>P.Min(P.Max(Tile(uv),P.zero),new P(width-1,height-1));
        void BrushAt(Vector2 uv,bool join)
        {
            var p=Bounded(uv);
            var tile=Tile(uv);
            if(tile!=p||uv.x<0||uv.x>1||uv.y<0||uv.y>1)
            {
                ClearProposal();RestoreArrow();
                if(!join)stroke.Clear();
                RefreshMarks();return;
            }
            if(!brushCursor&&Cursor.visible&&Application.isFocused){hidArrow=true;Cursor.visible=false;}
            brushCursor=true;
            if(join&&p==last)return;
            if(!join&&p==last&&brushPreview!=null&&(placementFrame&&Image.texture==placementFrame||proposal!=null))return;
            ClearProposal();
            dab.Clear();
            OzMapRetouch.Stamp(dab,join?last:p,p,brushWidth);
            last=p;
            if(!join)stroke.Clear();
            foreach(var q in dab)
            {
                if(mask.Contains(q))stroke.Add(q);
                if(!mirror||!eraseAll)continue;
                var opposite=layout.Opposite(q);
                if(mask.Contains(opposite))stroke.Add(opposite);
            }
            if(brushPreview!=null&&view!=null&&stroke.Count>0&&!dragDetail)
            {
                try{Propose(brushPreview(stroke),detailBrush);}
                catch(InvalidOperationException){/* The committed stroke reports validation errors. */}
            }
            RefreshMarks();
        }
        public void OnPointerMove(PointerEventData e)
        {
            if(canDragSelection)SelectionAt(UV(e));
            if(gridTool&&!dragging)GridAt(UV(e),true);
            if(!dragging&&!navigating)ShowTarget(UV(e),false);
            ToolAt(UV(e));
            if(mask!=null&&!dragging&&!navigating&&!readOnly)BrushAt(UV(e),false);
        }
        public void OnPointerExit(PointerEventData e)
        {
            if(badge)badge.gameObject.SetActive(false);
            HideTarget();RestoreArrow();RefreshMarks();
            if(mask==null||dragging)return;
            stroke.Clear();RefreshMarks();
        }
        internal Action<P,P> apply;
        internal Action<Vector2> pan;
        internal Action<int> resizeBrush;
        internal List<ZMapData.Zone> territories,previewZones;
        internal OzGridHover gridHover;
        internal void PreviewGrid(OzGridHover hover)
        {
            gridHover=hover;
            previewZones=hover?layout.GridPlan(hover.columns,hover.rows):null;
            if(marks)RefreshMarks();
        }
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
        void RefreshMarks(){marks.SetVerticesDirty();if(overview)overview.SetVerticesDirty();
            if(marks.highlight)marks.highlight.Refresh();}
        internal PortfolioMinimapNavigation navigator;
        internal int width,height;
        internal bool readOnly,dragging;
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
        P Tile(Vector2 uv)=>P.FloorToInt(MapPosition(uv));
        Vector2 MapPosition(Vector2 uv)
        {
            var p=Rect.NormalizedToPoint(Image.uvRect,uv);
            if(view!=null)p=view.MapPointAt(p);
            return new Vector2(p.x*width,(1-p.y)*height);
        }
        public void OnPointerDown(PointerEventData e)
        {
            if(dragging||navigating)return;
            dragging=!readOnly&&e.button==PointerEventData.InputButton.Left&&Keyboard.current?.spaceKey.isPressed!=true;
            navigating=!dragging;
            if(navigating){HideTarget();RestoreArrow();stroke.Clear();if(badge)badge.gameObject.SetActive(false);}
            cameraButton=e.button;
            bool recorded=pressFrame==Time.frameCount&&e.button==PointerEventData.InputButton.Left&&
                RectTransformUtility.RectangleContainsScreenPoint(Image.rectTransform,pressPosition,e.pressEventCamera);
            previousScreen=recorded?pressPosition:e.position;
            start=end=UV(previousScreen,e.pressEventCamera);
            if(gridTool&&dragging)GridAt(start,true);
            dragDetail=dragging&&detailDrag?.Invoke(Tile(start))==true;
            if(mask!=null&&dragging&&!dragDetail)BrushAt(start,false);
            RefreshMarks();
        }
        public void OnDrag(PointerEventData e)
        {
            if(dragging&&e.button!=PointerEventData.InputButton.Left)return;
            var pos=UV(e);ToolAt(pos);
            if(dragging)
            {
                end=pos;if(gridTool){GridAt(pos,false);return;}
                if(canDragSelection)SelectionAt(pos);
                if(mask!=null&&!dragDetail){BrushAt(pos,true);return;}
                ShowTarget(pos,true);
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
            Frame(Image.uvRect.center+(end-pos)*Image.uvRect.size,currentScale);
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
            if(mask!=null&&!dragDetail)
            {
                BrushAt(UV(e),true);
                finish(stroke);
                return;
            }
            if(!RectTransformUtility.RectangleContainsScreenPoint(Image.rectTransform,e.position,e.pressEventCamera)){RefreshMarks();return;}RefreshMarks();
            if(creatingBridge)
            {
                ShowTarget(UV(e),true);
                if(ShortBridge||blocked){RefreshMarks();return;}
            }
            if(gridTool)
            {
                GridAt(UV(e),false);
                if(resizing&&edgeOffset!=0)
                {
                    var anchor=edgeStart;
                    var target=anchor+(verticalEdge?P.right:P.up)*edgeOffset;
                    RestoreArrow();apply(anchor,target);
                }
                return;
            }
            placementPoint=MapPosition(UV(e));
            var a=Tile(start);var b=P.FloorToInt(placementPoint);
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
            else if(inspect!=null)ShowTarget(UV(e),false);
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

    // One map-space mask for both views. Large wand selections cost one quad per view.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OzEditHighlight : MaskableGraphic
    {
        const int Samples=8;
        OzEditMarks layer;
        Texture2D mask;
        OzEditHighlight navigator;
        readonly HashSet<P> destination=new();
        P lastDelta;
        int lastCount=-1;
        public override Texture mainTexture=>mask;

        internal static void Attach(OzEditPointer input)
        {
            if(!(input.marks.selection?.Count>0||input.differences?.Count>0))return;
            var texture=new Texture2D(input.width*Samples,input.height*Samples,TextureFormat.RGBA32,true)
                {name="Map selection",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            OzEditHighlight Add(OzEditMarks layer)
            {
                var h=Hud.Node("Highlighted areas",layer.transform.parent as RectTransform).gameObject.AddComponent<OzEditHighlight>();
                h.rectTransform.Fill();h.raycastTarget=false;h.layer=layer;h.mask=texture;
                h.transform.SetSiblingIndex(layer.transform.GetSiblingIndex());
                layer.highlight=h;
                return h;
            }
            var main=Add(input.marks);
            main.navigator=Add(input.overview);
            main.Refresh();
        }
        protected override void OnDestroy()
        {
            if(!ReferenceEquals(navigator,null)&&mask)Destroy(mask);
            base.OnDestroy();
        }
        internal void Refresh()
        {
            SetVerticesDirty();if(navigator)navigator.SetVerticesDirty();
            var pointer=layer.pointer;
            var delta=pointer.SelectionDelta;
            int count=layer.selection?.Count??0;
            // Each committed edit rebuilds the panel. Pointer motion only changes the destination.
            if(lastCount==count&&lastDelta==delta)return;
            lastCount=count;lastDelta=delta;
            var pixels=mask.GetPixelData<Color32>(0);
            for(int i=0;i<pixels.Length;i++)pixels[i]=default;
            int stride=mask.width;
            void Paint(HashSet<P> area,Color32 fill,Color32 rim)
            {
                if(area==null)return;
                foreach(var p in area)
                {
                    if(p.x<0||p.y<0||p.x>=pointer.width||p.y>=pointer.height)continue;
                    bool left=!area.Contains(p+P.left),right=!area.Contains(p+P.right);
                    bool top=!area.Contains(p+P.down),bottom=!area.Contains(p+P.up);
                    int start=Samples*(p.y*stride+p.x);
                    for(int y=0;y<Samples;y++)
                    for(int x=0;x<Samples;x++)
                    {
                        int edge=Math.Min(Math.Min(left?x:Samples,right?Samples-1-x:Samples),
                            Math.Min(top?y:Samples,bottom?Samples-1-y:Samples));
                        pixels[start+y*stride+x]=edge==0?new Color32(5,23,39,174):edge==1?rim:fill;
                    }
                }
            }
            Paint(pointer.differences,new Color32(255,66,156,64),new Color32(255,134,204,218));
            Paint(layer.selection,new Color32(0,204,255,102),new Color32(146,249,255,246));
            if(delta!=P.zero)
            {
                destination.Clear();
                foreach(var p in layer.selection)
                    destination.Add(pointer.roadSelection?.RoadDestination(p,delta,pointer.mirror)??p+delta);
                Paint(destination,new Color32(32,242,141,108),new Color32(163,255,190,248));
            }
            mask.Apply();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(!layer||!layer.pointer)return;
            var pointer=layer.pointer;
            var rect=rectTransform.rect;
            Vector2 Point(P p)=>rect.min+Vector2.Scale(rect.size,pointer.Project(p,layer.overview));
            var center=Point(P.zero);
            var dx=Point(P.right)-center;var dy=Point(P.up)-center;
            var a=center-(dx+dy)*.5f;
            var b=a+dx*pointer.width;var d=a+dy*pointer.height;
            mesh.AddVert(a,Color.white,Vector2.zero);mesh.AddVert(b,Color.white,Vector2.right);
            mesh.AddVert(b+d-a,Color.white,Vector2.one);mesh.AddVert(d,Color.white,Vector2.up);
            mesh.AddTriangle(0,1,2);mesh.AddTriangle(0,2,3);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OzEditMarks : MaskableGraphic
    {
        internal bool overview;
        internal OzEditPointer pointer;
        internal HashSet<P> selection;
        internal OzEditHighlight highlight;
        internal P[] mounts;
        internal P? advice;
        internal List<P>[] routes;
        int revision=-1;
        void LateUpdate()
        {
            if(pointer&&pointer.view!=null&&revision!=pointer.view.ViewRevision)
            {revision=pointer.view.ViewRevision;SetVerticesDirty();if(highlight)highlight.SetVerticesDirty();}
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
            void Dot(P p,Color tint,float size,bool scaled=false)
            {
                var v=pointer.Project(p,overview);
                if(overview&&!scaled)size=Mathf.Clamp(size*.35f,.85f,2);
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
            void FillTile(P p,Color tint)
            {
                int i=mesh.currentVertCount;
                if(i>=63000)return;
                var a=Corner(p.x,p.y);
                mesh.AddVert(a,tint,Vector2.zero);mesh.AddVert(a+dx,tint,Vector2.zero);
                mesh.AddVert(a+dx+dy,tint,Vector2.zero);mesh.AddVert(a+dy,tint,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
            if(pointer.changes.Count!=0)
            {
                foreach(var pair in pointer.changes)
                {
                    Color tint=pair.Value;tint.a=.38f;FillTile(pair.Key,tint);
                }
            }
            if((pointer.view!=null||pointer.enabled)&&pointer.territories!=null)
            {
                // Use replay territory coordinates, including the perimeter, at any yaw.
                Color32 shade=pointer.arctic?AnalysisMap.ArcticBorder:AnalysisMap.Team(0);
                bool comparing=pointer.previewZones!=null;
                float weight=comparing?1:overview?1:pointer.gridTool?3:1.5f;
                if(comparing)shade=new Color32(255,255,255,105);
                void Border(Vector2 a,Vector2 b)
                {
                    if(!comparing)Line(a,b,weight+2,new Color32(13,17,26,188));
                    Line(a,b,weight,shade);
                }
                foreach(var z in pointer.territories)
                {
                    var a=Corner(z.x,z.y);var b=Corner(z.x+z.w,z.y);
                    var c=Corner(z.x+z.w,z.y+z.h);var d=Corner(z.x,z.y+z.h);
                    Border(a,b);Border(a,d);
                    if(z.x+z.w==pointer.layout.TerritoryBounds.xMax)Border(b,c);
                    if(z.y+z.h==pointer.layout.TerritoryBounds.yMax)Border(c,d);
                }
            }
            if(pointer.previewZones!=null)
            {
                Color32 ink=pointer.gridHover.fits?new Color32(99,244,255,255):new Color32(255,123,109,245);
                void PreviewLine(Vector2 a,Vector2 b)
                {
                    Line(a,b,overview?3:6,Color.black);
                    Line(a,b,overview?1.5f:3,ink);
                }
                foreach(var z in pointer.previewZones)
                {
                    var a=Corner(z.x,z.y);var b=Corner(z.x+z.w,z.y);
                    var c=Corner(z.x+z.w,z.y+z.h);var d=Corner(z.x,z.y+z.h);
                    PreviewLine(a,b);PreviewLine(a,d);
                    if(z.x+z.w==pointer.layout.TerritoryBounds.xMax)PreviewLine(b,c);
                    if(z.y+z.h==pointer.layout.TerritoryBounds.yMax)PreviewLine(c,d);
                }
            }
            else if(pointer.gridTool||pointer.mirror)
            {
                var color=new Color32(213,112,255,230);
                var pivot=pointer.layout.TurnExtent;
                var center=originTile+dx*((pivot.x-1)*.5f)+dy*((pivot.y-1)*.5f);
                if(pointer.gridTool&&pointer.gridAxis!=BorderSymmetry.HalfTurn)
                {
                    var direction=pointer.gridAxis==BorderSymmetry.Vertical?dy:dx;
                    int count=pointer.gridAxis==BorderSymmetry.Vertical?pointer.layout.TerritoryBounds.height:pointer.layout.TerritoryBounds.width;
                    for(int i=0;i<count;i+=2)Line(center+direction*(i-count*.5f),center+direction*(i+1-count*.5f),overview?1:3,color);
                }
                else
                {
                    float arm=overview?3:7;
                    Line(center-Vector2.right*arm,center+Vector2.right*arm,2,color);
                    Line(center-Vector2.up*arm,center+Vector2.up*arm,2,color);
                }
            }
            if(mounts!=null)
                foreach(var tile in mounts)
                {
                    var a=Corner(tile.x,tile.y);var b=a+2*dx;var c=b+2*dy;var d=a+2*dy;
                    Line(a,b,3,OzUi.Amber);Line(b,c,3,OzUi.Amber);Line(c,d,3,OzUi.Amber);Line(d,a,3,OzUi.Amber);
                }

            if(advice.HasValue)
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
            if(routes!=null)for(int i=0;i<2;i++)foreach(var p in routes[i])Dot(p,i==0?new Color32(255,104,96,255):new Color32(96,196,255,255),3);
            if(pointer.showing&&pointer.creatingBridge)
            {
                var box=pointer.footprint;
                Color ink=pointer.blocked?new Color32(255,97,88,255):pointer.ShortBridge||!pointer.dragging?
                    new Color32(87,216,255,255):new Color32(83,255,162,255);
                void Deck(RectInt area)
                {
                    var wash=ink;wash.a=.32f;
                    foreach(var p in area.allPositionsWithin)FillTile(p,wash);
                    var a=Corner(area.xMin,area.yMin);var b=Corner(area.xMax,area.yMin);
                    var c=Corner(area.xMax,area.yMax);var d=Corner(area.xMin,area.yMax);
                    float w=overview?1:2;
                    Line(a,b,w,ink);Line(b,c,w,ink);Line(c,d,w,ink);Line(d,a,w,ink);
                }
                Deck(box);
                if(pointer.mirror&&box.min!=pointer.layout.TurnExtent-box.max)Deck(new RectInt(pointer.layout.TurnExtent-box.max,box.size));
            }
            else if(pointer.showing&&(pointer.blocked||!pointer.MovingSelection))
            {
                if(pointer.eraseCells!=null&&!pointer.blocked)
                    foreach(var p in pointer.eraseCells)FillTile(p,new Color32(255,97,88,112));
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
                    foreach(var p in pointer.footprint.allPositionsWithin)
                    {
                        if(pointer.rockSites!=null)
                        {
                            if(!pointer.rockSites.Contains(p))continue;
                            var opposite=pointer.layout.Opposite(p);
                            var color=pointer.mirror&&!pointer.rockSites.Contains(opposite)?
                                new Color(1,.33f,.25f,.48f):new Color(.14f,.85f,1,.4f);
                            FillTile(p,color);
                            if(pointer.mirror&&!pointer.footprint.Contains(opposite))FillTile(opposite,color);
                            continue;
                        }
                        Color tint=pointer.blocked?Color.red:pointer.repairBridge==false?
                            new Color(1,.26f,.12f,.58f):new Color(.22f,1,.65f,pointer.placing&&!overview?.16f:.36f);
                        if(selection?.Contains(p)!=true)FillTile(p,tint);
                        if(pointer.mirror&&(pointer.repairBridge==null||pointer.pairedBridge)&&pointer.eraseCells==null)
                            FillTile(pointer.layout.Opposite(p),tint);
                    }
                }
            }
            if(pointer.mask!=null)
            {
                var tint=pointer.dry?new Color(1,.33f,.25f,.42f):new Color(.14f,.85f,1,.4f);
                foreach(var tile in pointer.stroke)
                {
                    FillTile(tile,tint);
                    if(!pointer.mirror||pointer.eraseAll)continue;
                    var other=pointer.layout.Opposite(tile);
                    if(!pointer.stroke.Contains(other)&&pointer.mask.Contains(other))FillTile(other,tint);
                }
                if(pointer.brushCursor&&!overview)
                {
                    int w=pointer.brushWidth,h=pointer.brushWidth;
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
            else if(pointer.dragging&&!pointer.gridTool&&!pointer.MovingSelection&&!pointer.wand&&(pointer.inspect==null||pointer.footprint.width==0)&&!overview)
                Quad(Rect.NormalizedToPoint(r,Vector2.Min(pointer.start,pointer.end)),Rect.NormalizedToPoint(r,Vector2.Max(pointer.start,pointer.end)),new Color(.08f,.83f,1,.24f));
            if(pointer.resizing&&!overview)
            {
                var offset=(pointer.verticalEdge?P.right:P.up)*pointer.edgeOffset;
                var a=pointer.edgeStart+offset;var b=pointer.edgeEnd+offset;
                var from=Corner(a.x,a.y);var to=Corner(b.x,b.y);
                void Guide(P u,P v,Color ink)
                {
                    var first=Corner(u.x,u.y);var last=Corner(v.x,v.y);
                    Line(first,last,11,new Color(ink.r,ink.g,ink.b,.35f));
                    Line(first,last,7,Color.black);Line(first,last,4,ink);
                }
                var twinA=pointer.layout.MirrorCorner(a,pointer.gridAxis);
                var twinB=pointer.layout.MirrorCorner(b,pointer.gridAxis);
                if(!((twinA==a&&twinB==b)||(twinA==b&&twinB==a)))Guide(twinA,twinB,new Color32(238,153,255,255));
                Guide(a,b,new Color32(114,240,255,255));
                var center=Rect.NormalizedToPoint(r,pointer.cursor);
                var axis=Vector2.Perpendicular(to-from).normalized;
                var side=Vector2.Perpendicular(axis);
                void Arrow(float width,Color tint)
                {
                    Line(center-axis*16,center+axis*16,width,tint);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var tip=center+axis*(16*sign);var basePoint=center+axis*(9*sign);
                        Line(tip,basePoint-side*7,width,tint);Line(tip,basePoint+side*7,width,tint);
                    }
                }
                Arrow(6,Color.black);Arrow(3,Color.white);
            }
            if(pointer.repairBridge.HasValue&&!overview)
            {
                var at=Rect.NormalizedToPoint(r,pointer.cursor);
                bool repair=pointer.repairBridge.Value;
                void Bar(float x,float y,float u,float v)
                {
                    var a=at+new Vector2(x,y);var b=at+new Vector2(u,v);
                    Line(a,b,9,Color.black);
                    Line(a,b,5,repair?new Color32(92,255,162,255):new Color32(255,87,74,255));
                }
                if(repair)
                {
                    Bar(-14,-14,5,5);Bar(5,5,3,13);Bar(3,13,6,16);Bar(5,5,13,3);Bar(13,3,16,6);
                }
                else {Bar(-11,-11,11,11);Bar(-11,11,11,-11);}
            }
            if(pointer.selectionCursor&&!overview)
            {
                var tip=Rect.NormalizedToPoint(r,pointer.cursor);
                void Stroke(Vector2 a,Vector2 b,Color tint)
                {
                    Line(tip+a,tip+b,6,Color.black);
                    Line(tip+a,tip+b,2.5f,tint);
                }
                if(pointer.wand)
                {
                var tail=tip+new Vector2(-19,-19);
                Line(tip,tail,7,Color.black);
                Line(tip,tail,3,Color.white);
                foreach(var axis in new[]{Vector2.up,Vector2.right,Vector2.down,Vector2.left})
                {
                    Line(tip+axis*4,tip+axis*10,5,Color.black);
                    Line(tip+axis*4,tip+axis*10,2,OzUi.Amber);
                }
                }
                else
                {
                    void Edge(float x,float y,float u,float v)=>Stroke(new Vector2(x,y),new Vector2(u,v),Color.white);
                    Edge(-4,0,4,0);Edge(0,-4,0,4);
                    if(pointer.selectionKind=="Roads")
                    {
                        Edge(6,-24,11,-6);Edge(17,-24,22,-6);Edge(12,-21,13,-17);Edge(15,-13,16,-9);
                    }
                    else if(pointer.selectionKind=="Water")
                    {
                        Edge(14,-5,6,-17);Edge(6,-17,9,-23);Edge(9,-23,18,-23);Edge(18,-23,22,-17);Edge(22,-17,14,-5);
                    }
                    else if(pointer.selectionKind!="Rocks")
                    {
                        Edge(5,-6,5,-21);Edge(5,-21,20,-21);Edge(20,-21,20,-6);Edge(20,-6,5,-6);
                    }
                    else
                    {
                        Edge(5,-23,7,-12);Edge(7,-12,13,-7);Edge(13,-7,19,-10);Edge(19,-10,24,-23);
                        Edge(24,-23,5,-23);Edge(7,-12,14,-16);Edge(14,-16,19,-10);Edge(14,-16,16,-23);
                    }
                }
                var mode=OzEditPointer.Mode;
                if(mode!=OzEditPointer.PickMode.Replace)
                {
                    bool add=mode==OzEditPointer.PickMode.Add;
                    Color tint=add?new Color32(98,255,164,255):new Color32(255,118,98,255);
                    Stroke(new Vector2(10,6),new Vector2(24,6),tint);
                    if(add)Stroke(new Vector2(17,-1),new Vector2(17,13),tint);
                }
            }
        }
    }
}

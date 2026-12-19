using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenZVK.Update
{
    public sealed class SourceWindow : WizardForm
    {
        readonly GitHub github=new GitHub();CancellationTokenSource operation=new CancellationTokenSource();
        readonly ComboBox branch=new ComboBox(),commits=new ComboBox();readonly TextBox revision,workspace,existing,unity,details,activity;
        readonly Label gitInfo,buildInfo,resourceInfo,resourceActivity;
        readonly Button getGit,getUnity,editorArchive,refreshTools,older,browseWorkspace,browseExisting,browseUnity,openBuild;
        readonly string localResources,evidence;string requiredVersion="";int historyPage=1;bool loading,building;
        string otherEditors="";
        string actionLabel="Checking sources…";
        readonly Button openLog,resume;
        readonly Label phase;
        readonly string settingsFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenZ-VK","source-workspace.json");
        sealed class WorkspaceSettings { public string folder,branch,editor; }
        WorkspaceSettings saved=new WorkspaceSettings();
        bool HasSource { get { return workspace!=null&&File.Exists(Path.Combine(workspace.Text,"FORK_SOURCE.json")); } }
        void RememberWorkspace()
        {
            if(evidence!=null)return;
            Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
            saved.folder=workspace.Text;
            saved.branch=branch.Text;
            saved.editor=unity.Text;
            File.WriteAllText(settingsFile,Format.Json().Serialize(saved));
        }
        readonly ProgressBar transferProgress=new ProgressBar();
        internal Action ReturnToInstaller;
        public SourceWindow(string evidenceFolder=null,string proofWorkspace=null,string resourcesIndex=null):base("Build from sources","Choose a revision, prepare its resources, then compile it with Unity.",new[]{"Choose a revision","Prepare resources","Set up Unity & build"})
        {
            evidence=evidenceFolder;localResources=resourcesIndex;StartPosition=FormStartPosition.CenterParent;
            if(proofWorkspace==null&&File.Exists(settingsFile))
            {
                try{saved=Format.Json().Deserialize<WorkspaceSettings>(File.ReadAllText(settingsFile))??new WorkspaceSettings();}
                catch(Exception){saved=new WorkspaceSettings();}
            }
            var version=Pages[0];WizardUi.Label(version,"Build from source",0,0,980,38,22,true);WizardUi.Label(version,"Choose dev for the latest changes or main for stable sources.",0,48,980,28,11,false,WizardUi.Muted);
            branch.SetBounds(0,90,260,35);branch.Items.AddRange(new object[]{"main","dev"});branch.SelectedIndex=evidence!=null||saved.branch=="main"?0:1;WizardUi.Combo(branch);version.Controls.Add(branch);
            commits.SetBounds(0,150,735,35);WizardUi.Combo(commits);version.Controls.Add(commits);older=WizardUi.Button(version,"Older versions",755,146,225,42,async()=>await Execute(()=>LoadHistory(true)));
            WizardUi.Label(version,"About this version",0,197,980,25,11,true);details=WizardUi.Text(version,0,226,980,68,true,true,11);
            WizardUi.Label(version,"Specific commit ID (optional)",0,304,980,25,10,false,WizardUi.Muted);revision=WizardUi.Text(version,0,333,980,29);
            WizardUi.Label(version,"Working folder · choose an empty folder on first use",0,380,980,26,11,true);workspace=WizardUi.Text(version,0,411,735,29);workspace.Text=proofWorkspace??saved.folder??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenZ-VK","Source");browseWorkspace=WizardUi.Button(version,"Choose folder",755,405,225,42,()=>Browse(workspace));
            gitInfo=WizardUi.Label(version,"",0,473,730,40,11,false,WizardUi.Muted);
            getGit=WizardUi.Button(version,"Install Git · optional",755,472,225,40,()=>OpenWebsite("https://git-scm.com/download/win"));
            resume=WizardUi.Button(version,"Resume local project",737,85,243,40,async()=>await Resume());
            workspace.TextChanged+=(sender,args)=>RefreshNavigation();
            var resources=Pages[1];AddIcon(resources,WizardIcon.Folder,0,0);WizardUi.Label(resources,"Prepare the game resources",75,3,890,38,21,true);
            WizardUi.Label(resources,"Unchanged models, textures, maps and sound are reused. If a version needs new\nbase assets, this step prepares its matching package before you build.",0,72,980,70,12,false,WizardUi.Muted);
            resourceInfo=WizardUi.Label(resources,"",0,160,980,66,13,true,WizardUi.Green);
            WizardUi.Label(resources,"Optional: existing full Unity project to reuse",0,247,980,28,11,true);existing=WizardUi.Text(resources,0,286,735,29);browseExisting=WizardUi.Button(resources,"Choose project",755,281,225,42,()=>Browse(existing));
            WizardUi.Label(resources,"Leave this empty to use the published resource bundle. A local review package\nuses its bundled resources automatically. Existing projects are only read.",0,342,980,65,11,false,WizardUi.Muted);
            resourceActivity=WizardUi.Label(resources,"Next: set up the required Unity editor and compile the game.",0,435,980,73,12,true);
            var build=Pages[2];AddIcon(build,WizardIcon.Build,0,0);WizardUi.Label(build,"Set up Unity and compile",75,4,890,38,22,true);
            buildInfo=WizardUi.Label(build,"",0,68,980,92,12,true);
            unity=new TextBox();
            getUnity=WizardUi.Button(build,"Get Unity Hub",0,164,225,40,OpenUnityHub);
            editorArchive=WizardUi.Button(build,"Find required editor",245,164,225,40,OpenEditorArchive);
            refreshTools=WizardUi.Button(build,"Detect Unity again",490,164,225,40,RefreshEditor);
            browseUnity=WizardUi.Button(build,"Locate Unity.exe",735,164,245,40,LocateEditor);
            phase=WizardUi.Label(build,"Build activity",0,216,980,52,12,true,WizardUi.Green);
            activity=WizardUi.Text(build,0,272,980,165,true,true,10);
            openLog=WizardUi.Button(build,"Open Unity log",315,454,230,44,()=>{
                string path=SourceManager.BuildLog(workspace.Text);
                if(File.Exists(path))Process.Start("notepad.exe","\""+path+"\"");
            });
            openBuild=WizardUi.Button(build,"Open the build folder",0,454,300,44,()=>Process.Start(Path.Combine(workspace.Text,"builds","OpenZ-VK-Local")));
            transferProgress.SetBounds(30,4,980,16);transferProgress.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
            transferProgress.Visible=false;Navigation.Controls.Add(transferProgress);
            branch.SelectedIndexChanged+=async(s,e)=>{if(!loading)await Execute(()=>LoadHistory(false));};commits.SelectedIndexChanged+=(s,e)=>{var c=commits.SelectedItem as CommitChoice;if(c!=null){revision.Text=c.sha;details.Text=c.commit.message;}};
            revision.TextChanged+=(s,e)=>RefreshNavigation();
            var editorCheck=new System.Windows.Forms.Timer{Interval=3000};
            editorCheck.Tick+=(s,e)=>{if(Page==2&&!Busy&&!File.Exists(unity.Text))RefreshEditor();};editorCheck.Start();
            Shown+=async(s,e)=>
            {
                if(evidence==null&&HasSource&&await Reconnect())return;
                await Execute(()=>LoadHistory(false));
                if(evidence!=null)await CaptureWizard();
            };
            FormClosing+=(s,e)=>{e.Cancel=StopBusyOperation();};
            Disposed+=(s,e)=>{editorCheck.Dispose();operation.Cancel();operation.Dispose();github.Dispose();};ApplyToolState();RefreshNavigation();
        }
        internal bool StopBusyOperation()
        {
            if(!Busy)return false;
            if(!building)operation.Cancel();
            Footer.Text=building?"Unity is still working. The window can close when the build finishes.":"Stopping safely…";
            return true;
        }
        protected override void SwitchWorkflow()
        {
            if(!Busy&&ReturnToInstaller!=null)ReturnToInstaller();
        }
        void BuildStatus(string text)
        {
            if(InvokeRequired){BeginInvoke(new Action<string>(BuildStatus),text);return;}
            if(!building)return;
            phase.Text=text;
            Footer.Text="Unity is running. Use Open Unity log for details.";
            openLog.Enabled=File.Exists(SourceManager.BuildLog(workspace.Text));
        }
        async Task Rejoin(Process process)
        {
            using(process)
            {
                building=true;
                try
                {
                    ShowPage(2);
                    RefreshNavigation();
                    buildInfo.Text="Reconnected to Unity. The build is still running.";
                    SetAction("Building…");
                    string logPath=SourceManager.BuildLog(workspace.Text);
                    await Task.Run(()=>SourceManager.WatchBuild(process,logPath,Log,BuildStatus,ShowTransfer));
                    if(!HasCurrentBuild())throw new IOException("Unity stopped without a verified build for this revision. Check the log and retry.");
                    phase.Text="Build complete";
                    RefreshBuildState();
                    Footer.Text="Ready. Open the build folder to find your game.";
                }
                finally{building=false;}
            }
        }
        async Task<bool> Reconnect()
        {
            try
            {
                var session=SourceManager.LastBuild(workspace.Text);
                var process=SourceManager.ActiveBuild(session);
                if(process==null)return false;
                string folder=workspace.Text;
                requiredVersion=SourceManager.RequiredUnity(folder);
                saved.folder=folder;
                await Execute(()=>Rejoin(process),true);
                return true;
            }
            catch(Exception error){Log("Could not read the previous build state: "+error.Message);return false;}
        }
        async Task Resume()
        {
            if(!HasSource||Busy||await Reconnect())return;
            await Execute(async()=>{
                var source=Format.Json().Deserialize<SourceIdentity>(File.ReadAllText(Path.Combine(workspace.Text,"FORK_SOURCE.json")));
                if(String.IsNullOrEmpty(source.commit))throw new IOException("Source download was interrupted. Choose Get this version to resume.");
                if(ResourcesReady())
                {
                    EnterBuild();
                    if(!HasCurrentBuild()&&File.Exists(SourceManager.BuildLog(workspace.Text)))
                    {
                        phase.Text="Previous build did not finish for this revision. Review the log or retry.";
                        Log(phase.Text);
                    }
                }
                else {ShowPage(1);RefreshResourceState();Footer.Text="Resume preparation. Completed downloads will be checked and reused.";}
                await Task.FromResult(true);
            });
        }
        void SetAction(string text)
        {
            actionLabel=text;
            Next.Text=text;
            Footer.Text=text;
        }
        async Task Compile()
        {
            building=true;
            RefreshNavigation();
            SetAction("Building…");
            phase.Text="Starting Unity…";
            buildInfo.Text="Building your Windows game with Unity "+requiredVersion+". The first build can take longer.";
            try
            {
                string target=workspace.Text,editor=unity.Text;
                RememberWorkspace();
                await Task.Run(()=>new SourceManager(github).Build(target,editor,Log,operation.Token,BuildStatus,ShowTransfer));
                phase.Text="Build complete";
                RefreshBuildState();
                Footer.Text="Ready. Open the build folder to find your game.";
            }
            finally{building=false;}
        }
        async Task Prepare(bool buildAfter)
        {
            ShowPage(1);
            RefreshResourceState();
            SetAction("Preparing resources…");
            string target=workspace.Text,seed=existing.Text;
            await Task.Run(()=>new SourceManager(github).Resources(target,seed,Log,operation.Token,localResources,ShowTransfer));
            EnterBuild();
            if(buildAfter&&File.Exists(unity.Text))
            {
                operation.Token.ThrowIfCancellationRequested();
                ShowTransfer(0,0);
                await Compile();
            }
        }
        protected override async void OnNext()
        {
            if(Busy)return;
            if(Page==0)
            {
                if(HasSource&&await Reconnect())return;
                string target=workspace.Text,source=branch.Text,commit=revision.Text;
                bool update=HasSource;
                await Execute(async()=>{
                    activity.Clear();
                    SetAction("Getting sources…");
                    bool useGit=SourceManager.FindGit()!=null;
                    if(update)
                    {
                        var prior=Format.Json().Deserialize<SourceIdentity>(File.ReadAllText(Path.Combine(target,"FORK_SOURCE.json")));
                        useGit=prior.mode=="git";
                    }
                    RememberWorkspace();
                    Log(useGit?"Updating the Git workspace…":"Downloading a source snapshot…");
                    await Task.Run(()=>new SourceManager(github).Retrieve(target,source,commit,useGit,Log,operation.Token,ShowTransfer));
                    if(update)await Prepare(true);
                    else if(ResourcesReady())EnterBuild();
                    else {ShowPage(1);RefreshResourceState();Footer.Text="Prepare resources to continue to Unity setup.";}
                },true);
                return;
            }
            if(Page==1){await Execute(()=>Prepare(false),true);return;}
            if(!File.Exists(unity.Text)){RefreshEditor();return;}
            await Execute(Compile,true);
        }
        protected override void OnBack(){if(Busy&&!building){operation.Cancel();return;}if(Page==0&&ReturnToInstaller!=null){ReturnToInstaller();return;}base.OnBack();if(Page==1)RefreshResourceState();}
        protected override void RefreshNavigation()
        {
            if(Next==null||workspace==null)return;
            SwitchMode.Enabled=!Busy;
            resume.Visible=HasSource;resume.Enabled=!Busy;
            openLog.Enabled=File.Exists(SourceManager.BuildLog(workspace.Text));
            Back.Visible=Busy||Page>0||ReturnToInstaller!=null;Back.Enabled=Busy?!building:Page>0||ReturnToInstaller!=null;Back.Text=Busy?"Cancel":Page==0&&ReturnToInstaller!=null?"Install & update":"Back";
            bool editorReady=unity!=null&&File.Exists(unity.Text);
            Next.Text=Busy?actionLabel:Page==0?(HasSource?"Update & build":"Get this version"):Page==1?(ResourcesReady()?"Continue to Unity":"Prepare resources"):editorReady?"Build game":"Waiting for Unity";
            Next.Enabled=!Busy&&!loading&&(Page!=0||revision!=null&&!String.IsNullOrWhiteSpace(revision.Text))&&(Page!=2||editorReady);
            if(older!=null)older.Enabled=!Busy;if(branch!=null)branch.Enabled=!Busy;if(commits!=null)commits.Enabled=!Busy;
            if(browseWorkspace!=null)browseWorkspace.Enabled=!Busy;if(browseExisting!=null)browseExisting.Enabled=!Busy;if(browseUnity!=null)browseUnity.Enabled=!Busy;
            if(workspace!=null)workspace.ReadOnly=Busy;if(revision!=null)revision.ReadOnly=Busy;if(existing!=null)existing.ReadOnly=Busy;
            if(refreshTools!=null)refreshTools.Enabled=!Busy;if(openBuild!=null)openBuild.Enabled=!Busy&&HasCurrentBuild();
            if(getGit!=null)getGit.Enabled=!Busy&&SourceManager.FindGit()==null;
            if(getUnity!=null)getUnity.Enabled=!Busy;
            if(editorArchive!=null)editorArchive.Enabled=!Busy;
        }
        async Task Execute(Func<Task> run,bool transferring=false)
        {
            if(Busy)return;if(operation.IsCancellationRequested){operation.Dispose();operation=new CancellationTokenSource();}Busy=true;RefreshNavigation();
            actionLabel=Page==0?"Checking revisions…":"Preparing resources…";
            RefreshNavigation();
            int footerTop=Footer.Top;
            if(transferring){Footer.Top=transferProgress.Bottom+1;transferProgress.Style=ProgressBarStyle.Marquee;transferProgress.Show();}
            try{await run();}catch(OperationCanceledException){Log("Cancelled safely. Completed downloads and the previous source files are retained.");}catch(Exception error){Log("Could not finish: "+error.Message);Footer.Text=error.Message;if(Page==2){phase.Text="Build stopped. Check the activity below.";buildInfo.Text=error.Message;}}
            finally{transferProgress.Hide();Footer.Top=footerTop;Busy=false;ApplyToolState();RefreshNavigation();}
        }
        void ShowTransfer(long done,long total)
        {
            if(InvokeRequired){BeginInvoke(new Action<long,long>(ShowTransfer),done,total);return;}
            if(!Busy)return;
            transferProgress.Style=total>0?ProgressBarStyle.Continuous:ProgressBarStyle.Marquee;
            if(total>0)transferProgress.Value=(int)Math.Min(100,done*100/total);
        }
        void EnterBuild()
        {
            string version=SourceManager.RequiredUnity(workspace.Text);
            if(version!=requiredVersion)unity.Clear();
            if(SourceManager.UnityVersion(saved.editor)==version)unity.Text=saved.editor;
            phase.Text="Resources ready · Waiting for Unity setup";
            requiredVersion=version;
            ShowPage(2);
            RefreshEditor();
            Footer.Text=File.Exists(unity.Text)?"Resources and Unity are ready. Choose Build game.":"Resources are ready. Keep your other editors and install the required version alongside them.";
        }
        void RefreshEditor()
        {
            if(!File.Exists(unity.Text))
            {
                var detected=new SortedSet<string>(StringComparer.Ordinal);
                foreach(string path in SourceManager.UnityEditors(requiredVersion).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    string version=SourceManager.UnityVersion(path);
                    if(version==requiredVersion)
                    {
                        unity.Text=path;
                        if(!Busy)Footer.Text="Unity detected. Choose Build game.";
                        break;
                    }
                    if(version!=null)detected.Add(version);
                }
                otherEditors=String.Join(", ",detected.Take(3));
                if(detected.Count>3)otherEditors+=", …";
            }
            RefreshBuildState();
            if(File.Exists(unity.Text))phase.Text=HasCurrentBuild()?"Build complete":"Resources ready · Unity detected";
            RefreshNavigation();
        }
        void LocateEditor()
        {
            using(var dialog=new OpenFileDialog{Filter="Unity editor|Unity.exe",CheckFileExists=true})
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                string version=SourceManager.UnityVersion(dialog.FileName);
                if(version!=requiredVersion)
                {
                    Footer.Text=version==null?"Select the actual Editor\\Unity.exe for Unity "+requiredVersion+".":
                        "Found Unity "+version+". This revision requires "+requiredVersion+". You can install both side by side.";
                    return;
                }
                unity.Text=dialog.FileName;
                RememberWorkspace();
                phase.Text="Resources ready · Unity detected";
                Footer.Text="Unity "+requiredVersion+" selected. Choose Build game.";
                RefreshBuildState();
                RefreshNavigation();
            }
        }
        void ApplyToolState()
        {
            if(gitInfo==null)return;bool git=SourceManager.FindGit()!=null;
            gitInfo.Text=git?"Ready. Git was detected and will be used to retrieve sources.":"Optional. Install Git for clone/fetch, or continue without it and use source snapshots.";gitInfo.ForeColor=git?WizardUi.Green:WizardUi.Muted;
            getGit.Text=git?"Git is ready":"Install Git · optional";getGit.Enabled=!Busy&&!git;
            getUnity.Text=FindHub()!=null?"Open Unity Hub":"Download Unity Hub";
        }
        static string FindHub()
        {
            return new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData}
                .SelectMany(folder=>{
                    string root=Environment.GetFolderPath(folder);
                    return String.IsNullOrEmpty(root)?new string[0]:new[]{Path.Combine(root,"Unity Hub","Unity Hub.exe"),Path.Combine(root,"Programs","Unity Hub","Unity Hub.exe")};
                }).FirstOrDefault(File.Exists);
        }
        void OpenUnityHub()
        {
            OpenWebsite(FindHub()??"https://public-cdn.cloud.unity3d.com/hub/prod/UnityHubSetup.exe");
        }
        void OpenEditorArchive()
        {
            OpenWebsite("https://unity.com/releases/editor/archive");
        }
        void OpenWebsite(string target)
        {
            try{Process.Start(new ProcessStartInfo(target){UseShellExecute=true});}
            catch(System.ComponentModel.Win32Exception error){Footer.Text=error.Message;}
        }
        async Task LoadHistory(bool olderPage)
        {
            loading=true;historyPage=olderPage?historyPage+1:1;RefreshNavigation();
            try{var list=await new SourceManager(github).Commits(branch.Text,historyPage,operation.Token);if(!olderPage)commits.Items.Clear();foreach(var item in list)commits.Items.Add(item);if(commits.Items.Count>0&&commits.SelectedIndex<0)commits.SelectedIndex=0;Footer.Text="Choose a commit from main/dev, or paste its exact ID. Nothing is pushed to GitHub.";}
            finally{loading=false;RefreshNavigation();}
        }
        bool ResourcesReady()
        {
            if(workspace==null)return false;
            try{
                string pointer=Path.Combine(workspace.Text,"SOURCE_RESOURCES.json"),package=Path.Combine(workspace.Text,"source/Assets/OpenZ/Resources/OpenZ/resource_package.json");
                if(File.Exists(pointer)){
                    var pin=Format.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(pointer));
                    if(Convert.ToInt32(pin["schema"])>=2&&(!File.Exists(package)||(string)pin["version"]!=(string)Format.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(package))["version"]))return false;
                    string completed=Path.Combine(workspace.Text,".local/resources-state.json");
                    if(Convert.ToInt32(pin["schema"])>=2&&(!File.Exists(completed)||Format.Json().Deserialize<ResourceState>(File.ReadAllText(completed)).version!=(string)pin["version"]))return false;
                }
                return File.Exists(Path.Combine(workspace.Text,".local/resources-ready.txt"))&&File.Exists(Path.Combine(workspace.Text,"source/Assets/OpenZ/Scenes/MainMenu.unity"))&&File.Exists(Path.Combine(workspace.Text,"source/Packages/org.openz.datachannel/Plugins/x86_64/datachannel.dll"));
            }catch{return false;}
        }
        void RefreshResourceState(){resourceInfo.Text=ResourcesReady()?"The matching resource package is ready. No resource download is needed.":localResources!=null?"The required resource package will be prepared from this local review bundle.":"Prepare the package required by this version. Unchanged resources are kept.";}
        void RefreshBuildState()
        {
            bool done=HasCurrentBuild();
            bool editorReady=File.Exists(unity.Text);
            buildInfo.Text=done?"Your build finished successfully.\nOpen the build folder to find the game and keep the complete folder together.":
                editorReady?"Unity "+requiredVersion+" is ready. Click Build game to compile this revision.\n"+unity.Text:
                "Required for this revision: Unity "+requiredVersion+".\n"+
                (otherEditors.Length>0?"Other editors detected: "+otherEditors+".\n":"")+
                "In Unity Hub, install the required version with Windows Build Support, or locate its Unity.exe.";
            getUnity.Text=FindHub()!=null?"Open Unity Hub":"Download Unity Hub";
            openBuild.Enabled=done&&!Busy;
        }
        bool HasCurrentBuild()
        {
            try{
                string folder=Path.Combine(workspace.Text,"builds/OpenZ-VK-Local"),result=Path.Combine(folder,"BUILD_RESULT.txt");
                if(!File.Exists(result)||!File.ReadAllText(result).StartsWith("Succeeded")||!File.Exists(Path.Combine(folder,"openz-vk.exe")))return false;
                var source=Format.Json().Deserialize<SourceIdentity>(File.ReadAllText(Path.Combine(workspace.Text,"FORK_SOURCE.json")));
                var built=Format.Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(folder,"FORK_BUILD.json")));
                return !String.IsNullOrEmpty(source.commit)&&source.commit==(string)built["commit"];
            }catch{return false;}
        }
        static void Browse(TextBox field){using(var dialog=new FolderBrowserDialog{Description="Choose a regular folder for the Unity project"})if(dialog.ShowDialog()==DialogResult.OK)field.Text=dialog.SelectedPath;}
        void Log(string text){if(InvokeRequired){BeginInvoke(new Action<string>(Log),text);return;}activity.AppendText(text+Environment.NewLine);activity.SelectionStart=activity.TextLength;activity.ScrollToCaret();Footer.Text=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).LastOrDefault()??"";if(Page==1)resourceActivity.Text=Footer.Text;}
        async Task Save(string name){await Task.Delay(350);NativeCapture.Save(this,Path.Combine(evidence,name));}
        async Task CaptureWizard()
        {
            Directory.CreateDirectory(evidence);
            try
            {
                if(commits.Items.Count==0)throw new IOException("The actual GitHub version history did not load.");
                ShowPage(0);await Save("installer-sources-main.png");if(SourceManager.FindGit()!=null&&getGit.Enabled)throw new Exception("Installed Git setup button was not disabled.");
                branch.SelectedIndex=1;while(Busy||loading)await Task.Delay(100);await Save("installer-sources-dev.png");
                ShowPage(1);RefreshResourceState();await Save("installer-source-resources.png");EnterBuild();await Save("installer-source-build.png");
                if(Next.Enabled!=File.Exists(unity.Text))throw new Exception("Build availability does not match editor detection.");
                File.WriteAllText(Path.Combine(evidence,"source-ui-result.txt"),"PASS: revision choice, main/dev history, resource preparation and Unity readiness on the build page.");
            }
            catch(Exception error){File.WriteAllText(Path.Combine(evidence,"source-ui-result.txt"),"FAIL: "+error);Environment.ExitCode=1;}
            Close();
        }
    }
}

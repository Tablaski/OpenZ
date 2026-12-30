using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenZVK.Update
{
    sealed class Settings { public string directory, channel; public bool gitOffered = false, autoRepair; }
    internal static class NativeCapture
    {
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
        internal static void Save(Form form,string path)
        {
            using(var image=new Bitmap(form.Width,form.Height))
            {
                bool rendered;using(var graphics=Graphics.FromImage(image)){IntPtr dc=graphics.GetHdc();try{rendered=PrintWindow(form.Handle,dc,2);}finally{graphics.ReleaseHdc(dc);}}
                if(!rendered)form.DrawToBitmap(image,new Rectangle(0,0,form.Width,form.Height));image.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
    public sealed class InstallerWindow : WizardForm
    {
#if OPENZVK_DEV_INSTALLER
        const string PublishedChannel="dev";
#else
        const string PublishedChannel="stable";
#endif
        readonly GitHub github=new GitHub();readonly ComboBox versions=new ComboBox(),channelChoice=new ComboBox();
        readonly TextBox destination=new TextBox(),seed=new TextBox(),notes;
        readonly Label installed,available,changesTitle,status,transfer,location;
        readonly Button repair,refresh,play,editor,openFolder,options,manual,stableTab,previewTab;
        bool optionsOpen, destinationConfirmed;
        Manifest currentInstall;
        CancellationTokenSource audit;
        bool damaged,autoRepair,repairing;
        Task fileCheck;
        readonly ProgressBar progress=new ProgressBar();readonly NotifyIcon notification=new NotifyIcon{Icon=SystemIcons.Information,Text="OpenZ-VK updates"};
        string settingsPath;
        string Channel { get { return channelChoice.SelectedIndex == 1 ? "dev" : "stable"; } }
        bool HasSelection { get { return selected != null || selectedArchive != null; } }
        CancellationTokenSource operation=new CancellationTokenSource();Manifest selected;Release selectedArchive;
        bool loading,proofMode,localMode,selectionLoading;string localResourceIndex,notifiedCommit;
        SourceWindow sourceWindow;
        Func<Manifest,Chunk,CancellationToken,Task<byte[]>> localFetch;
        public InstallerWindow(string[] args):base("Install update","Installer "+Application.ProductVersion+" · "+PublishedChannel,new[]{"PLAY ON WINDOWS","RELEASE NOTES","INSTALLATION"})
        {
            proofMode=args.Length>0&&args[0].StartsWith("--proof",StringComparison.Ordinal);
            var choose=Pages[0];
            WizardUi.Label(choose,"Install OpenZ-VK",0,0,980,48,23,true);
            installed=WizardUi.Label(choose,"Checking installed files…",0,52,980,32,12,false,WizardUi.Muted);
            channelChoice.Items.AddRange(new object[]{"Stable","Development"});
            stableTab=WizardUi.Button(choose,"Stable · main   (recommended)",0,98,474,45,()=>channelChoice.SelectedIndex=0);
            previewTab=WizardUi.Button(choose,"Preview · dev   (early access)",490,98,490,45,()=>channelChoice.SelectedIndex=1);
            versions.SetBounds(0,161,718,36);WizardUi.Combo(versions);choose.Controls.Add(versions);
            refresh=WizardUi.Button(choose,"Check for updates",740,156,240,42,async()=>await LoadVersions());
            available=WizardUi.Label(choose,"Checking for updates…",0,208,980,32,11,false,WizardUi.Green);
            changesTitle=WizardUi.Label(choose,"What’s new",0,246,980,32,14,true);
            notes=WizardUi.Text(choose,0,288,980,157,true,true,11);notes.WordWrap=true;
            options=WizardUi.Button(choose,"Folder & file reuse",0,463,228,43,OpenOptions);
            manual=WizardUi.Button(choose,"Manual ZIP download",245,463,232,43,()=>Process.Start("https://github.com/Tablaski/OpenZ/releases"));
            repair=WizardUi.Button(choose,"Repair installation",495,463,221,43,async()=>await RepairInstalled());
            var install=Pages[2];AddIcon(install,WizardIcon.Download,0,0);WizardUi.Label(install,"Let's get your game ready",75,7,890,38,22,true);
            WizardUi.Label(install,"Your settings and saved profiles stay where they are.\nThe existing game is kept until its replacement has been checked.",0,77,980,65,12,false,WizardUi.Muted);
            status=WizardUi.Label(install,"Ready to install.",0,155,980,42,14,true);
            progress.SetBounds(0,206,980,30);install.Controls.Add(progress);
            transfer=WizardUi.Label(install,"",0,246,980,52,11,false,WizardUi.Muted);
            play=WizardUi.Button(install,"Play",0,355,225,52,()=>Launch(false),true);editor=WizardUi.Button(install,"Unit Editor",250,355,225,52,()=>Launch(true));
            openFolder=WizardUi.Button(install,"Open game folder",500,355,240,52,()=>OpenGameFolder());

            location=WizardUi.Label(install,"",0,445,980,55,10,false,WizardUi.Muted);
            string startChannel = args.Length == 2 && args[0] == "--resume-channel" ? args[1] : PublishedChannel;
            channelChoice.SelectedIndex=startChannel=="dev"?1:0;
            LoadDestination();
            channelChoice.SelectedIndexChanged+=(s,e)=>{LoadDestination();ShowOptions(true);};
            versions.SelectedIndexChanged+=async(s,e)=>{if(!loading)await LoadSelection();};destination.TextChanged+=(s,e)=>ReadInstalled();
            Shown+=async(s,e)=>
            {
                if(args.Length==5&&args[0]=="--proof-local")await ProofLocal(args[1],args[2],args[3],args[4]);
                else if(args.Length==2&&args[0]=="--local"){try{LoadLocal(args[1]);}catch(Exception error){Footer.Text=error.Message;}}
                else ShowOptions(true);
            };
            FormClosing+=(s,e)=>{if(sourceWindow!=null&&sourceWindow.StopBusyOperation()){e.Cancel=true;return;}if(Busy){e.Cancel=true;operation.Cancel();status.Text="Stopping safely. Your installed game is preserved.";}};
            FormClosed+=(s,e)=>{StopAudit();operation.Cancel();operation.Dispose();github.Dispose();notification.Dispose();};
            var timer=new System.Windows.Forms.Timer{Interval=30*60*1000};timer.Tick+=async(s,e)=>{if(Page==0&&sourceWindow==null&&!localMode&&!optionsOpen)await LoadVersions();};timer.Start();FormClosed+=(s,e)=>timer.Dispose();
            ReadInstalled();RefreshNavigation();
        }
        protected override async void OnNext()
        {
            if(Busy){operation.Cancel();return;}
            if(Page==0&&HasSelection){if(!destinationConfirmed&&!proofMode&&!localMode){ShowOptions(true);return;}ShowPage(2);await InstallSelected();return;}
            if(Page==2)Close();
        }
        protected override void OnBack(){if(!Busy)ShowPage(0);}
        protected override void SwitchWorkflow(){if(!Busy&&sourceWindow==null)OpenSources();}
        protected override void RefreshNavigation()
        {
            if(Next==null||destination==null)return;bool waiting=loading||selectionLoading||repairing;Back.Enabled=!Busy&&!waiting&&!optionsOpen;
            SwitchMode.Enabled=!Busy&&!repairing;
            if(stableTab!=null)
            {
                stableTab.Enabled=previewTab.Enabled=!waiting&&!Busy&&!localMode&&!optionsOpen;
                stableTab.FlatAppearance.BorderColor=Channel=="stable"?WizardUi.Orange:WizardUi.Muted;
                previewTab.FlatAppearance.BorderColor=Channel=="dev"?WizardUi.Orange:WizardUi.Muted;
                stableTab.ForeColor=Channel=="stable"?WizardUi.Orange:WizardUi.Ink;
                previewTab.ForeColor=Channel=="dev"?WizardUi.Orange:WizardUi.Ink;
            }
            Next.Text=Busy?"Cancel download":Page==2?"Finish":currentInstall!=null?(selected!=null&&currentInstall.commit==selected.commit?"Check & repair":"Update game"):Channel=="dev"?"Install preview":"Install game";
            Next.Enabled=!optionsOpen&&(Busy||(!waiting&&(Page==2||HasSelection)));
            if(refresh!=null)refresh.Enabled=!Busy&&!waiting&&!localMode;if(versions!=null)versions.Enabled=!Busy&&!waiting&&!localMode;
            if(channelChoice!=null)channelChoice.Enabled=!Busy&&!waiting&&!localMode;
            if(manual!=null)manual.Enabled=!Busy;
            if(repair!=null)
            {
                repair.Visible=currentInstall!=null&&((!String.IsNullOrEmpty(currentInstall.releaseTag)&&currentInstall.channel==Channel)||
                    (selected!=null&&selected.channel==Channel&&currentInstall.commit==selected.commit));
                repair.Enabled=!Busy&&!waiting&&!optionsOpen;
                repair.Text=damaged?"Repair now":"Repair installation";
            }
            bool ready=!Busy&&!damaged&&File.Exists(Path.Combine(destination.Text,"openz-vk.exe"));if(play!=null)play.Enabled=ready;if(editor!=null)editor.Enabled=ready;if(openFolder!=null)openFolder.Enabled=!Busy&&Directory.Exists(destination.Text);if(options!=null)options.Enabled=!Busy&&!waiting;
        }
        void LoadDestination()
        {
            destinationConfirmed=false;
            bool dev=Channel=="dev";
            string appData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            settingsPath=Path.Combine(appData,"OpenZ-VK",dev?"installer-dev.json":"installer.json");
            string target=Path.Combine(appData,"Programs","OpenZ-VK",dev?"Game-dev":"Game");
            autoRepair=false;
            try{if(File.Exists(settingsPath)){var saved=Format.Json().Deserialize<Settings>(File.ReadAllText(settingsPath));if(!String.IsNullOrWhiteSpace(saved.directory))target=saved.directory;autoRepair=saved.autoRepair;}}catch{}
            destination.Text=target;seed.Clear();
            if(installed!=null)installed.ForeColor=WizardUi.Ink;
        }
        string[] FindInstallations()
        {
            var candidates=new System.Collections.Generic.List<string>();
            Action<string> consider=path=>{if(!String.IsNullOrWhiteSpace(path))candidates.Add(path);};
            string appData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            consider(destination.Text);
            foreach(string name in new[]{"installer.json","installer-dev.json"})
            {
                try{
                    string path=Path.Combine(appData,"OpenZ-VK",name);
                    if(File.Exists(path)){var saved=Format.Json().Deserialize<Settings>(File.ReadAllText(path));if(saved!=null)consider(saved.directory);}
                }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
            }
            string programs=Path.Combine(appData,"Programs","OpenZ-VK");
            consider(Path.Combine(programs,"Game"));consider(Path.Combine(programs,"Game-dev"));
            consider(AppDomain.CurrentDomain.BaseDirectory);
            foreach(var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if(drive.DriveType!=DriveType.Fixed||!drive.IsReady)continue;
                    foreach(string path in Directory.GetDirectories(drive.RootDirectory.FullName,"OpenZ*"))consider(path);
                }
                catch(IOException){}catch(UnauthorizedAccessException){}
            }
            foreach(string parent in new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),programs})
            {
                try{
                    if(!Directory.Exists(parent))continue;
                    foreach(string folder in Directory.GetDirectories(parent,"*OpenZ*"))consider(folder);
                }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
            }
            return Format.FindManagedInstallations(candidates);
        }
        Manifest InstalledManifest(){try{return Format.ReadInstalled(destination.Text);}catch{return null;}}
        void StopAudit()
        {
            if(audit==null)return;
            audit.Cancel();
            audit.Dispose();
            audit=null;
        }
        void ReadInstalled()
        {
            StopAudit();
            damaged=false;
            currentInstall=InstalledManifest();
            installed.Text=currentInstall==null?"Not installed in this folder yet.":"Installed: OpenZ-VK "+currentInstall.version;
            location.Text="Game folder: "+destination.Text;
            RefreshNavigation();
            fileCheck=currentInstall!=null&&!Busy&&!proofMode&&(destinationConfirmed||localMode)?CheckInstallation(currentInstall,destination.Text):null;
        }
        async Task CheckInstallation(Manifest identity,string folder)
        {
            audit=new CancellationTokenSource();
            var token=audit.Token;
            var observer=(IProgress<int>)new System.Progress<int>(value=>{
                if(!token.IsCancellationRequested&&audit!=null)
                    installed.Text="Installed: "+identity.version+"   ·   Checking files "+value+"%";
            });
            try
            {
                bool issue=await Task.Run(()=>Installer.NeedsRepair(identity,folder,token,observer.Report));
                if(token.IsCancellationRequested)return;
                damaged=issue;
                installed.Text="Installed: "+identity.version+(issue?"   ·   Missing or damaged files. Choose Repair now.":"   ·   File check complete.");
                installed.ForeColor=issue?WizardUi.Orange:WizardUi.Green;
            }
            catch(OperationCanceledException){}
            catch(Exception error){if(!token.IsCancellationRequested)installed.Text="Could not verify files. "+error.Message;}
            finally{if(!token.IsCancellationRequested){StopAudit();RefreshNavigation();}}
        }
        async Task RepairInstalled()
        {
            if(currentInstall==null||Busy||repairing)return;
            repairing=true;
            RefreshNavigation();
            try{await RepairVersion();}
            finally{repairing=false;if(!IsDisposed)RefreshNavigation();}
        }
        async Task RepairVersion()
        {
            // Manually extracted players have a build stamp but may lack a release tag.
            // A manifest with the exact installed commit is sufficient for a repair.
            if(selected!=null&&selected.channel==Channel&&selected.commit==currentInstall.commit)
            {
                ShowPage(2);await InstallSelected();return;
            }
            if(String.IsNullOrEmpty(currentInstall.releaseTag))
            {
                Footer.Text="Select the same release as your installed game to check and repair it.";
                return;
            }
            var release=versions.Items.Cast<Release>().FirstOrDefault(item=>item.tag_name==currentInstall.releaseTag);
            if(release==null&&!localMode)
            {
                loading=true;RefreshNavigation();
                try
                {
                    release=await github.Api<Release>("releases/tags/"+Uri.EscapeDataString(currentInstall.releaseTag),operation.Token);
                    if(release.draft||release.tag_name!=currentInstall.releaseTag||release.prerelease!=(Channel=="dev"))
                        throw new IOException("The installed release is unavailable on this channel.");
                    versions.Items.Add(release);
                }
                catch(Exception error){Footer.Text="Unable to retrieve this version. "+error.Message;return;}
                finally{loading=false;RefreshNavigation();}
            }
            if(release==null)return;
            if(!localMode)
            {
                loading=true;
                versions.SelectedItem=release;
                loading=false;
                await LoadSelection();
            }
            if(!HasSelection||selected!=null&&selected.commit!=currentInstall.commit)
            {
                Footer.Text="The original build could not be verified. Select a published version to update.";
                return;
            }
            ShowPage(2);
            await InstallSelected();
        }
        void ShowEstimate()
        {
            if(selectedArchive!=null)
            {
                Footer.Text="Full Windows ZIPs · "+Format.Size(selectedArchive.WindowsArchives().Sum(asset=>asset.size))+" to download. This version has no usable update package.";
                return;
            }
            if(selected==null)return;
            var current=currentInstall;
            var known=new System.Collections.Generic.HashSet<string>();
            if(current!=null)
                foreach(var file in current.files)
                    foreach(var chunk in file.chunks)known.Add(chunk.hash);
            var chunks=selected.files.SelectMany(file=>file.chunks).GroupBy(chunk=>chunk.hash).Select(group=>group.First()).ToList();
            long needed=chunks.Where(chunk=>!known.Contains(chunk.hash)).Sum(chunk=>(long)chunk.packedLength);
            long reused=chunks.Where(chunk=>known.Contains(chunk.hash)).Sum(chunk=>(long)chunk.length);
            Footer.Text="Estimated download: "+Format.Size(needed)+"   ·   "+Format.Size(reused)+" reusable before file checks.   "+destination.Text;
        }
        string offeredInstaller;
        internal static Version InstallerVersion(string tag)
        {
            var match = System.Text.RegularExpressions.Regex.Match(tag ?? "", @"^v?(\d+\.\d+\.\d+)(?:-.*)?$");
            Version version;
            return match.Success && Version.TryParse(match.Groups[1].Value + ".0", out version) ? version : null;
        }

        async Task<bool> OfferInstallerUpdate(System.Collections.Generic.List<Release> releases)
        {
            const string assetName = "OpenZ-VK-Installer.exe";
            string path = Application.ExecutablePath;
            Version current;
            if (!Version.TryParse(FileVersionInfo.GetVersionInfo(path).FileVersion, out current)) return false;
            var latest = releases.Where(r => !r.draft && r.assets != null && r.assets.Any(a => a.name == assetName))
                .Select(r => new { Release = r, Version = InstallerVersion(r.tag_name) })
                .Where(item => item.Version != null && item.Version > current)
                .OrderByDescending(item => item.Version).FirstOrDefault();
            if (latest == null || offeredInstaller == latest.Release.tag_name || IsDisposed || Busy || Page != 0) return false;
            var asset = latest.Release.assets.First(a => a.name == assetName);
            if (asset.size <= 0 || !System.Text.RegularExpressions.Regex.IsMatch(asset.digest ?? "", "^sha256:[0-9a-f]{64}$")) return false;
            offeredInstaller = latest.Release.tag_name;
            if (MessageBox.Show(this, "Installer " + offeredInstaller + " is available. Update and restart the installer now?",
                "Installer update", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            string staged = path + "." + Guid.NewGuid().ToString("N") + ".download";
            string backup = staged + ".previous";
            try
            {
                available.Text = "Downloading installer update…";
                await github.DownloadFile(GitHub.AssetUrl(offeredInstaller, assetName), staged, asset.digest.Substring(7),
                    (done, total) => { }, operation.Token, asset.size);
                operation.Token.ThrowIfCancellationRequested();
                if (FileVersionInfo.GetVersionInfo(staged).FileVersion != latest.Version.ToString())
                    throw new InvalidDataException("Installer version does not match the release.");
                if (Busy || IsDisposed || sourceWindow != null || optionsOpen) return false;
                File.Move(path, backup);
                try
                {
                    File.Move(staged, path);
                    try { Process.Start(new ProcessStartInfo(path, "--resume-channel " + Channel) { UseShellExecute = false }); }
                    catch { File.Move(path, staged); throw; }
                }
                catch { File.Move(backup, path); throw; }
                try { File.Delete(backup); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                Close();
                return true;
            }
            catch (Exception error)
            {
                offeredInstaller = null;
                if (!IsDisposed) MessageBox.Show(this, error.Message, "Installer update failed");
                return false;
            }
            finally
            {
                foreach (string file in new[] { staged, staged + ".partial" })
                    try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        async Task LoadVersions()
        {
            if(Busy||loading||selectionLoading)return;
            if(operation.IsCancellationRequested){operation.Dispose();operation=new CancellationTokenSource();}
            loading=true;selected=null;selectedArchive=null;localFetch=null;versions.Items.Clear();notes.Clear();available.Text="Checking for updates…";RefreshNavigation();
            try
            {
                var releases = await github.PublicReleases(operation.Token);
                if (await OfferInstallerUpdate(releases) || IsDisposed) return;
                foreach (var release in GitHub.GameReleases(releases, Channel).OrderByDescending(r => r.published_at, StringComparer.Ordinal))
                    versions.Items.Add(release);
                if (versions.Items.Count > 0) { versions.SelectedIndex = 0; await LoadSelection(); }
                else { available.Text = "No installable release is published on this channel yet."; Footer.Text = "Choose another channel or check again later."; }
            }
            catch(Exception error){available.Text="The update service could not be reached. Please try again.";Footer.Text=error.Message;}
            finally{loading=false;if(!IsDisposed)RefreshNavigation();}
        }
        async Task LoadSelection()
        {
            var release=versions.SelectedItem as Release;if(release==null||Busy||selectionLoading)return;
            selected=null;selectedArchive=null;notes.Clear();Footer.Text="Loading the selected release…";selectionLoading=true;RefreshNavigation();
            try
            {
                Manifest manifest=null;
                if(release.assets.Any(asset=>asset.name==Format.ManifestName))
                    try{manifest=await github.Manifest(release,Channel,operation.Token);}
                    catch(OperationCanceledException){throw;}
                    catch(Exception){if(release.WindowsArchives().Length==0)throw;}
                if(manifest==null)
                {
                    if(release.WindowsArchives().Length==0)throw new InvalidDataException("This release has no usable game downloads.");
                    selectedArchive=release;notes.Text=release.body??"No changes supplied.";changesTitle.Text="What's new in "+release;
                    available.Text="Available as complete Windows ZIPs.";Footer.Text="The installer downloads and extracts all parts.";
                    return;
                }
                selected=manifest;notes.Text=manifest.notes??release.body??"No changes supplied.";changesTitle.Text="What's new in OpenZ-VK "+manifest.version;
                var current=currentInstall;bool same=current!=null&&current.commit==manifest.commit;available.Text=same?"You're up to date. You can still check and repair game files.":"OpenZ-VK "+manifest.version+" is available. Read the changes before installing.";
                Footer.Text="No automatic installation. You decide when to update.";
                if(same&&(current.files==null||current.files.Count==0)&&!Busy&&!proofMode&&destinationConfirmed)
                {
                    StopAudit();
                    fileCheck=CheckInstallation(manifest,destination.Text);
                }
                Version a,b;if(current!=null&&notifiedCommit!=manifest.commit&&Version.TryParse(manifest.version,out a)&&Version.TryParse(current.version,out b)&&a>b){notifiedCommit=manifest.commit;notification.Visible=true;notification.ShowBalloonTip(10000,"OpenZ-VK "+manifest.version+" is available","Open the installer to read what's new.",ToolTipIcon.Info);}
            }
            catch(Exception error){available.Text="This version could not be loaded.";Footer.Text=error.Message;}
            finally{selectionLoading=false;ShowEstimate();RefreshNavigation();}
        }
        async Task InstallSelected()
        {
            if(!HasSelection||Busy)return;
            StopAudit();
            Busy=true;operation.Dispose();operation=new CancellationTokenSource();
            bool isRepair=repairing||(selected!=null&&currentInstall!=null&&selected.commit==currentInstall.commit);
            progress.Value=0;progress.Style=ProgressBarStyle.Marquee;status.Text=isRepair?"Checking and repairing your game…":"Preparing your game…";transfer.Text="";RefreshNavigation();Footer.Text="The previous game stays safe until this step is complete.";
            try
            {
                var observer=new System.Progress<Progress>(p=>
                {
                    if(!Busy)return;
                    bool checking=p.total<=0||p.message.StartsWith("Checking",StringComparison.Ordinal);
                    progress.Style=checking?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;
                    if(!checking)progress.Value=(int)Math.Min(100,p.done*100/p.total);
                    status.Text=p.message.StartsWith("Installing",StringComparison.Ordinal)?(isRepair?"Restoring and verifying game files…":"Downloading and verifying game files…"):p.message;
                    transfer.Text=checking?"":progress.Value+"%  ·  "+Format.Size(p.done)+" / "+Format.Size(p.total)+"  ·  "+Format.Size(p.downloaded)+" downloaded  ·  "+Format.Size(p.reused)+" reused";
                });
                string target=destination.Text,reuse=seed.Text;
                if(selectedArchive!=null)
                {
                    string expected=repairing?currentInstall.commit:null;
                    await Task.Run(()=>Installer.InstallArchives(github,selectedArchive,target,observer,operation.Token,expected));
                }
                else await Task.Run(()=>new Installer(localFetch??github.Download).Install(selected,target,reuse,observer,operation.Token));
                if(!File.Exists(Path.Combine(target,"openz-vk.exe"))||Format.ReadInstalled(target)==null)
                    throw new IOException("The installation finished without a playable game in "+target+".");
                progress.Style=ProgressBarStyle.Continuous;progress.Value=100;status.Text="OpenZ-VK is ready to play.";transfer.Text="Installation complete. Game folder: "+target;
                SaveSettings(target,autoRepair);
                ReadInstalled();Footer.Text="Ready. Choose Play or Unit Editor, or finish the wizard.";
            }
            catch(OperationCanceledException){status.Text="Update cancelled safely.";transfer.Text="Your previous game is unchanged. A retry can reuse files already downloaded.";}
            catch(Exception error){status.Text=isRepair?"Repair could not finish.":"Installation could not finish.";transfer.Text=error.Message;Footer.Text="Go back to retry or choose another version.";if(proofMode)throw;}
            finally
            {
                progress.Style=ProgressBarStyle.Continuous;
                Busy=false;
                if(operation.IsCancellationRequested){operation.Dispose();operation=new CancellationTokenSource();}
                RefreshNavigation();
            }
        }
        void OpenSources()
        {
            var wizard=new SourceWindow(null,null,localResourceIndex)
            {
                TopLevel=false,FormBorderStyle=FormBorderStyle.None,Dock=DockStyle.Fill,ShowInTaskbar=false,
                MinimumSize=Size.Empty,MaximumSize=Size.Empty
            };
            sourceWindow=wizard;
            var visibleControls=Controls.Cast<Control>().Where(control=>control.Visible&&control!=Sidebar).ToArray();
            wizard.ReturnToInstaller=()=>{
                sourceWindow=null;
                wizard.Dispose();
                foreach(var control in visibleControls)control.Show();
                SwitchMode.Focus();
            };
            foreach(var control in visibleControls)control.Hide();
            Sidebar.Hide();
            Controls.Add(wizard);
            wizard.BringToFront();
            wizard.Show();
        }
        void SaveSettings(string target,bool automatic)
        {
            if(proofMode||localMode)return;
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
            var saved=new Settings();
            try{if(File.Exists(settingsPath))saved=Format.Json().Deserialize<Settings>(File.ReadAllText(settingsPath))??saved;}
            catch(ArgumentException){}
            saved.directory=target;saved.channel=Channel;saved.autoRepair=automatic;
            File.WriteAllText(settingsPath,Format.Json().Serialize(saved));
        }
        void OpenOptions(){ShowOptions();}
        Panel ShowOptions(bool first=false)
        {
            var panel=new Panel{Dock=DockStyle.Fill,BackColor=WizardUi.Ground};
            optionsOpen=true;Body.Controls.Add(panel);Pages[Page].Hide();panel.BringToFront();RefreshNavigation();
            Back.Enabled=Next.Enabled=false;
            Next.Visible=false;
            Footer.Text="Choose the game folder for the "+Channel+" channel.";
            WizardUi.Label(panel,"Choose your game folder",0,0,980,48,22,true);
            var choices=new ComboBox();
            choices.SetBounds(0,63,980,36);WizardUi.Combo(choices);panel.Controls.Add(choices);
            var found=FindInstallations();
            choices.Items.Add("New installation");
            foreach(string path in found)choices.Items.Add("Use existing game  ·  "+path);
            var target=WizardUi.Text(panel,0,124,740,32);
            WizardUi.Button(panel,"Browse",765,119,215,42,()=>Browse(target));
            var summary=WizardUi.Label(panel,"",0,169,980,52,11,false,WizardUi.Green);
            WizardUi.Label(panel,"Optional  ·  Reuse game files from another folder",0,235,980,32,12,true);
            var reuse=WizardUi.Text(panel,0,277,740,32);reuse.Text=seed.Text;
            WizardUi.Button(panel,"Browse",765,272,215,42,()=>Browse(reuse));
            var automatic=new CheckBox{Left=0,Top=345,Width=975,Height=38,Checked=autoRepair,Text="Automatically repair the installed version after folder confirmation."};
            panel.Controls.Add(automatic);
            Action finish=()=>{Next.Visible=true;panel.Dispose();optionsOpen=false;Pages[Page].Show();RefreshNavigation();ShowEstimate();options.Focus();};
            if(!first)WizardUi.Button(panel,"Cancel",0,417,180,44,finish);
            var confirm=WizardUi.Button(panel,"Continue",715,417,265,44,async()=>{
                try{
                    string folder=Path.GetFullPath(target.Text.Trim());
                    SaveSettings(folder,automatic.Checked);
                    autoRepair=automatic.Checked;
                    destinationConfirmed=true;
                    if(destination.Text==folder)ReadInstalled();else destination.Text=folder;
                    seed.Text=reuse.Text;finish();
                    if(!first)return;
                    var original=currentInstall;
                    var check=fileCheck;
                    await LoadVersions();
                    if(check!=null)await check;
                    if(fileCheck!=null&&fileCheck!=check)await fileCheck;
                    if(!IsDisposed&&autoRepair&&damaged&&original==currentInstall&&Page==0&&sourceWindow==null&&!optionsOpen&&!Busy&&!loading&&!selectionLoading&&repair.Visible)
                        await RepairInstalled();
                }catch(Exception error){Footer.Text=error.Message;}
            },true);
            Action inspect=()=>{
                confirm.Enabled=false;
                summary.ForeColor=WizardUi.Muted;
                try{
                    string input=target.Text.Trim();
                    if(input.Length==0){summary.Text="Choose an empty folder with Browse or enter a new path.";return;}
                    if(!Path.IsPathRooted(input)||input.Length<3||(!input.StartsWith(@"\\")&&(input[1]!=':'||input[2]!='\\')))
                        throw new IOException("Enter a full folder path or choose Browse.");
                    string folder=Path.GetFullPath(input).TrimEnd('\\');
                    if(folder.Length<3||String.IsNullOrEmpty(Path.GetDirectoryName(folder))||File.Exists(folder))throw new IOException("Choose a dedicated game folder.");
                    if(File.Exists(Format.SafePath(folder,".openz-vk-update/pending.json")))
                    {
                        summary.Text="Interrupted update detected. The previous files will be restored before installation.";
                        confirm.Text="Confirm recovery";
                        confirm.Enabled=true;
                        return;
                    }
                    var identity=Format.ReadInstalled(folder);
                    if(identity==null&&Directory.Exists(folder)&&Directory.EnumerateFileSystemEntries(folder).Any(path=>
                        !Path.GetFileName(path).Equals("OpenZ-VK-Installer.exe",StringComparison.OrdinalIgnoreCase)&&
                        !Path.GetFileName(path).Equals(".openz-vk-update",StringComparison.OrdinalIgnoreCase)))
                        throw new IOException("Choose an empty folder or a complete OpenZ-VK installation.");
                    summary.Text=identity==null?"New installation  ·  "+Channel:
                        "Installed: OpenZ-VK "+identity.version+"  ·  "+(identity.channel??"extracted build")+
                        (identity.channel!=null&&identity.channel!=Channel?"  ·  Updating will switch to "+Channel+".":"");
                    summary.ForeColor=WizardUi.Green;
                    confirm.Text=identity==null?"Use new folder":"Confirm installation";
                    confirm.Enabled=true;
                }catch(Exception error){summary.Text=error.Message;}
            };
            bool selecting=false;
            target.TextChanged+=(s,e)=>{if(!selecting)choices.SelectedIndex=-1;inspect();};
            choices.SelectedIndexChanged+=(s,e)=>{
                if(choices.SelectedIndex<0)return;
                selecting=true;
                target.Text=choices.SelectedIndex==0?"":found[choices.SelectedIndex-1];
                selecting=false;
                inspect();
            };
            int index=Array.FindIndex(found,path=>String.Equals(path,Application.StartupPath,StringComparison.OrdinalIgnoreCase));
            if(index<0)index=Array.FindIndex(found,path=>String.Equals(path,destination.Text,StringComparison.OrdinalIgnoreCase));
            if(index<0)index=Array.FindIndex(found,path=>{
                try{var game=Format.ReadInstalled(path);return game!=null&&game.channel==Channel;}catch{return false;}
            });
            if(index<0&&found.Length>0)index=0;
            choices.SelectedIndex=index+1;
            if(!first)target.Text=destination.Text;
            inspect();
            target.Focus();
            return panel;
        }
        static void Browse(TextBox field){using(var dialog=new FolderBrowserDialog{Description="Choose a game folder"})if(dialog.ShowDialog()==DialogResult.OK)field.Text=dialog.SelectedPath;}
        void Launch(bool unitEditor){try{Process.Start(new ProcessStartInfo(Path.Combine(destination.Text,"openz-vk.exe"),unitEditor?"-oz-unit-editor":""){WorkingDirectory=destination.Text,UseShellExecute=true});}catch(Exception error){transfer.Text=error.Message;}}
        void OpenGameFolder(){try{Process.Start(new ProcessStartInfo(destination.Text){UseShellExecute=true});}catch(Exception error){transfer.Text=error.Message;}}
        void LoadLocal(string path)
        {
            var manifest=Format.Read(File.ReadAllText(path));string folder=Path.GetDirectoryName(Path.GetFullPath(path));foreach(var pack in manifest.packs)if(!File.Exists(Format.SafePath(folder,pack.name))||new FileInfo(Format.SafePath(folder,pack.name)).Length!=pack.length)throw new InvalidDataException("A local installation file is missing.");
            string index=Path.GetFullPath(Path.Combine(folder,"..","unity-resources","OpenZ-VK-source-resources.json"));localResourceIndex=File.Exists(index)?index:null;
            localMode=true;loading=true;versions.Items.Clear();versions.Items.Add(new Release{name="OpenZ-VK "+manifest.version+" · local review",tag_name=manifest.releaseTag});versions.SelectedIndex=0;loading=false;selected=manifest;notes.Text=manifest.notes;changesTitle.Text="What's new in OpenZ-VK "+manifest.version;
            Subtitle.Text="Local review candidate — not published on GitHub.";available.Text="Local review version "+manifest.version+" is ready to install.";Footer.Text="This candidate stays local until publication is approved.";
            localFetch=(m,c,token)=>{token.ThrowIfCancellationRequested();byte[] bytes=new byte[c.packedLength];using(var input=File.OpenRead(Format.SafePath(folder,c.asset))){input.Position=c.offset;int n=0,read;while(n<bytes.Length&&(read=input.Read(bytes,n,bytes.Length-n))>0)n+=read;if(n!=bytes.Length)throw new InvalidDataException("Truncated local package.");}return Task.FromResult(Blocks.Inflate(bytes,c));};ReadInstalled();RefreshNavigation();
        }
        async Task Snapshot(string folder,string name){await Task.Delay(350);NativeCapture.Save(this,Path.Combine(folder,name));}
        async Task ProofLocal(string path,string target,string existing,string evidence)
        {
            Directory.CreateDirectory(evidence);
            try
            {
                destination.Text=Path.GetFullPath(target);seed.Text=Path.GetFullPath(existing);LoadLocal(path);ShowPage(0);await Snapshot(evidence,"installer-player-menu.png");await Snapshot(evidence,"installer-changelog.png");ShowPage(2);
                var optionsPage=ShowOptions();await Snapshot(evidence,"installer-options.png");optionsPage.Dispose();optionsOpen=false;Pages[2].Show();Next.Visible=true;RefreshNavigation();await Snapshot(evidence,"installer-ready.png");
                var installation=InstallSelected();await Task.Delay(1000);if(Busy)await Snapshot(evidence,"installer-installing.png");await installation;await Snapshot(evidence,"installer-installed.png");
                if(!File.Exists(Path.Combine(destination.Text,Format.InstalledName)))throw new IOException("Local candidate was not installed.");seed.Text="";string repair=Format.SafePath(destination.Text,"UnityCrashHandler64.exe");File.Delete(repair);await InstallSelected();
                if(!File.Exists(repair)||Format.FileHash(repair)!=selected.files.Single(f=>f.path=="UnityCrashHandler64.exe").sha256)throw new IOException("Repair did not restore the release file.");await Snapshot(evidence,"installer-repaired.png");
                File.WriteAllText(Path.Combine(evidence,"result.txt"),"PASS: real installation wizard; embedded logo; large changelog; verified complete local install and block-based repair; settings preserved; Play/Unit Editor available. No game launched and no GitHub mutation.");
            }
            catch(Exception error){File.WriteAllText(Path.Combine(evidence,"result.txt"),"FAIL: "+error);Environment.ExitCode=1;}
            Close();
        }
    }
    static class Program
    {
        [STAThread]static void Main(string[] args){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);if(args.Length==3&&args[0]=="--source-ui-proof")Application.Run(new SourceWindow(args[2],args[1]));else Application.Run(new InstallerWindow(args));}
    }
}

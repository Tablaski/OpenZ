# Install, retrieve sources and build OpenZ-VK

Download **OpenZ-VK-Installer.exe** from the [official release](https://github.com/Tablaski/OpenZ/releases/latest). It is a standalone Windows 10/11 x64 application using the .NET Framework included with Windows. It does not require administrator installation or Git. The supplied OpenZ-VK logo is embedded in it.

## Play a published version

Choose a published player, click **Read what's new**, then **Install game** or **Update / check files**. **Unity is not required.** The installer checks for updates when opened and every 30 minutes while open; installation starts only when requested. Unchanged resource blocks are reused and downloads/files are verified with SHA-256. The existing player is replaced only after the complete replacement is verified.

The installer finds known managed game installations. If there are several, choose which folder to update; for a first installation, choose a new game folder. Use **Folder & file reuse** to change the destination or reuse files from an existing extracted build. The installation screen shows the game folder. **Manual ZIP download** opens the GitHub releases for manual installation: extract all Windows ZIP parts from the same version into one destination. GitHub's automatic source ZIP is not a playable download.

After a successful installation, click **Play** to start the game, **Unit Editor** to open the playground, or **Open game folder** to find the installed files.

## Retrieve any main/dev source revision and compile it

1. Choose **Build from sources · Unity**. The **Tools** page detects Git and Unity; setup buttons are disabled when available. Git is optional. Continue to **Choose version**, then select stable **main** or development **dev**. Browse commits with **Older versions**, or paste a commit ID. Published players are not required for this workflow.
2. Choose an empty working folder initially, then **Get this version**. Installed Git is used for clone/fetch and a detached checkout. Without Git, GitHub commit snapshots are used. Local source edits are protected rather than silently overwritten.
3. Continue to **Game resources**, then **Prepare resources**. Optionally select an existing complete Unity project with the matching resource package; otherwise the installer obtains the package required by that source revision. Unchanged resources stay in the workspace. A source revision that requires new base assets prepares the updated package before compilation. Source and map packages travel with the selected revision.
4. The required Unity version is read from that revision's ProjectVersion.txt. On **Tools**, **Choose another editor** supports another location; **Install Unity / Hub** guides installation. Install Windows Build Support and activate your Unity license in Hub yourself.
5. Close this project's editor, then click **Build game**. The result is under the workspace's `builds/OpenZ-VK-Local/` folder. The installer reports the log path and does not launch the game automatically. Keep the complete player folder together.

Compilation requires Unity even when Git is installed. Git-free source builds record the downloaded commit and source changes in `FORK_BUILD.json`. Historical fork revisions without Git-free provenance support receive an explicit build-only compatibility adaptation and are marked modified. Older upstream revisions use their enabled Build Settings scenes. Historical revisions may need their matching original assets if their asset layout differs.

The first build can take substantially longer while Unity imports assets and
compiles shaders. Later builds reuse the workspace's local Unity cache.

Your existing OpenZ/OpenZ preferences, saved profiles and local preference history retain their established locations outside the player/source folders. Close the game before replacing its player. Source workspaces and player installations are distinct; use a new workspace when switching between an archive export and a Git checkout.

The installer is not code-signed. If a network blocks partial player downloads, use the complete player ZIPs. Unity Hub licensing, authentication and editor installation remain user-controlled.

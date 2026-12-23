using System.Collections;
using System.Collections.Generic;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                               
                                                                                                                                 
                                     
                            
                                                                                                                                 
                                                                                                                               
                                                                   
                                                                                                                                 
                                                                                                                                
                                                                                                                               
                                                                                                                                   
                                                                                                                                 
                                                                                                                                 
                                                                                                                              
                                                                                                                                 
                                                                                    
                                                                                                                                   
                                                                                                  
                                                                                                                                   
                                              
                                                                                                                                  
                                                                                                                                   
                                                                                                                                 
                                                                               
               
                  
    [DefaultExecutionOrder(-49)]
    public sealed class OpenZEnding : MonoBehaviour
    {
        public static OpenZEnding I { get; private set; }
        public static bool Enabled = true, AutoCreate = true, PrewarmOnLoad = true, DriveCamera = true, DeathWave = true, Flee = true;
        public static float GlideSeconds = 1.8f, FortZoom = 78f, PushInZoom = 62f, PushInSeconds = 10f, CamNorth = 9f;
                                                                                                                                              
                                                                                                                                      
                                                                                                                                             
                                                                                                                                           
                                                                                                                                            
                                                                    
        public static bool Orbit = true;
        public static float OrbitDegrees = 40f, OrbitSeconds = 10.5f;                                                                                                
                                                                                                                     
        public static string OrbitInfo = "";
        public static float WaveOuterSpeed = 35f, WaveMax = 4.5f, WaveSafety = 8f, NoStrikeAfter = 0.6f;
        public static int MaxDeathsPerFrame = 5, BuildingCost = 3;
        public static float FleeShare = 0.72f, FleeSpeedMin = 2.6f, FleeSpeedMax = 3.7f;

                                                                                                                        
                                                                                                                                      
        public static bool Holds(int id) => I && I.doomedIds.Contains(id);
                                                                                           
        public static bool WaveRunning => I && I.running && I.doomed.Count > 0;
                                                                              
        public static float WaveEndTime => I ? I.waveEnd : -100f;
                                                                                                                   
        public static float RealSinceFall => I && I.running ? I.realSinceFall : 0f;
        public static bool Running => I && I.running;
                                                                                                                                  
                                                                                                                                    
                                                                                                                                              
        public static bool LockCamera = true;
        public static bool LocksCamera => LockCamera && Enabled && I && I.running && !GateBattery.Running;
                                                                                                              
        public static bool HoldFortToss => Enabled && I && I.running && !I.impacted && OpenZNukeStrike.Enabled && I.realSinceFall < 12f + OpenZNukeStrike.HoldSeconds;                                                                
                                                                                                                                          
        public static bool QuietVoices(string id) => Enabled && I && I.running && !(id != null && (id.Contains("nuke") || id == "ann_fort_lost"));
                                                                                                                                        
        public static void OnEndScreen() { if (I) I.EndScreen(); }

                                                                                                                     
        sealed class Doomed
        {
            public ZEvent e; public ZObject o; public UnitView v; public Animator anim; public float dist0, jitter;
            public bool fleeInit, fleeing, slump, slumped, blocked; public Vector3 dir; public float speed, start, runFor, slumpAt;
            public int insideRect = -1;
        }

        ZGame game; CombatView combatView; bool lookedCv;
        bool running, impacted, flushing, endScreen; Team loser = Team.Neutral;
        Vector3 fortCentre, origin; float startTime, waveT0 = -1f, waveEnd = -100f, realSinceFall;
        readonly List<Doomed> doomed = new List<Doomed>();
        readonly HashSet<int> doomedIds = new HashSet<int>(), releasedIds = new HashSet<int>();
        readonly Dictionary<int, float> releasedAt = new Dictionary<int, float>();
        readonly List<ZEvent> heldDebris = new List<ZEvent>();
        readonly List<RectInt> blockRects = new List<RectInt>();
        int scannedUpTo, scanFrame = -1;
        float worstMs, worstAt, impactReal = -1f; bool worstLogged;                                                                 
                                                                                                                                      
                                                                                                                                     
        const float ProfileSeconds = 30f;
        long probeFixedStamp; double probeFixedMs, probeRuleMs, probeCpuMs, probeGpuMs; int probeFixed, probeFrames, probeTicks, probeTimed;
        float probeWorst, probeSum, probeNextLine = 1f; readonly FrameTiming[] probeTimings = new FrameTiming[1];
                 
        RtsCamera cam; Transform camTarget, camPrevFollow; Vector3 camFrom, camTo; float glide; bool camActive;
        float watchGate = -1f;
        float orbitT = -1f, orbitSign = 1f; Vector3 orbitCentre;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded; }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!AutoCreate || I) return;
            var g = ZGame.I ? ZGame.I : FindFirstObjectByType<ZGame>();
            if (!g) return;
            g.gameObject.AddComponent<OpenZEnding>();
        }

        void Awake()
        {
            if (I && I != this) { Destroy(this); return; }
            I = this; game = GetComponent<ZGame>(); if (!game) game = ZGame.I;
        }

        void OnEnable() { OpenZNukeStrike.Impacted -= OnImpact; OpenZNukeStrike.Impacted += OnImpact; }
        void OnDisable() { OpenZNukeStrike.Impacted -= OnImpact; ReleaseCamera(); }
        void OnDestroy() { if (I == this) I = null; if (camTarget) Destroy(camTarget.gameObject); }

        void Start() { if (PrewarmOnLoad) OzStartAhead.Run(this, Prewarm(), "the ending's prewarm"); }                                                                                                                                    

                                                                                                                 
        void Update()
        {
            if (!game) game = ZGame.I;
            if (!Enabled || game == null || game.World == null) return;
                                                                                                                                             
                                                                                                                                              
                                                                                                                                           
                                               
            if (running && Time.timeScale > 0f) realSinceFall += Time.captureFramerate > 0 ? 1f / Time.captureFramerate : Time.unscaledDeltaTime;
            if (running && realSinceFall > 0f && realSinceFall < 20f && Time.unscaledDeltaTime * 1000f > worstMs) { worstMs = Time.unscaledDeltaTime * 1000f; worstAt = realSinceFall; }
            if (running && !worstLogged && realSinceFall >= 12f) { worstLogged = true; LogWorst(); }
            if (running) StepProfile();
            Scan(true);
            if (!running) return;
            if (!impacted && waveT0 < 0f)
            {                                                                              
                bool noStrike = Time.time - startTime > NoStrikeAfter && !OpenZNukeStrike.Active && OpenZNukeStrike.LastImpactTime < startTime;
                if (noStrike || Time.time - startTime > WaveSafety + OpenZNukeStrike.HoldSeconds) StartWave(fortCentre);                                             
            }
            float dt = Time.deltaTime;
            if (Flee && dt > 0f) StepFlee(dt);
            if (waveT0 >= 0f || flushing) ReleaseDue();
            ReleaseDebris();
            scannedUpTo = game.World.Events.Count;                                                                                           
            StepCamera();
        }

        void LateUpdate()
        {
            if (!Enabled || game == null || game.World == null) return;
            Scan(false);                                                                                                                
        }

                                                                                                                              
        void Scan(bool fromUpdate)
        {
            var ev = game.World.Events;
            if (!lookedCv) { lookedCv = true; combatView = FindFirstObjectByType<CombatView>(); }
            int from;
            if (fromUpdate) from = combatView && combatView.enabled ? 0 : (ev.Count < scannedUpTo ? 0 : scannedUpTo);                                            
            else from = scanFrame == Time.frameCount ? Mathf.Min(scannedUpTo, ev.Count) : 0;
            List<int> remove = null;
            for (int i = from; i < ev.Count; i++)
            {
                var e = ev[i];
                if (e.type == ZEventType.TeamEliminated)
                {
                    var team = (Team)(int)e.value;
                    if (!running && team != Team.Neutral) Begin(team, e);
                    continue;
                }
                if (!running || !DeathWave) continue;
                if (e.type == ZEventType.Death)
                {
                    var o = game.World.GetAny(e.objId);
                    if (o == null || o.Owner != loser || o.IsFort || releasedIds.Contains(o.Id) || doomedIds.Contains(o.Id) || waveEnd > 0f) continue;
                    if (o.Kind == ZKind.MapItem) continue;
                    Hold(e, o); (remove ??= new List<int>()).Add(i);
                }
                else if (e.type == ZEventType.MissileExploded && e.flag2 && (doomedIds.Contains(e.objId) || (releasedAt.TryGetValue(e.objId, out var ra) && Time.time - ra < 3f)))
                {                                                                                                                       
                    heldDebris.Add(e); (remove ??= new List<int>()).Add(i);
                }
            }
            if (remove != null) for (int k = remove.Count - 1; k >= 0; k--) ev.RemoveAt(remove[k]);
            scannedUpTo = ev.Count; scanFrame = Time.frameCount;
        }

        void Hold(ZEvent e, ZObject o)
        {
            var d = new Doomed { e = e, o = o, v = game.Views.TryGetValue(o.Id, out var v) ? v : null };
            d.jitter = ((o.Id * 0.6180339f) % 1f - 0.5f) * 0.12f;
            doomed.Add(d); doomedIds.Add(o.Id);
        }

        void Begin(Team team, ZEvent e)
        {
            running = true; loser = team; impacted = false; flushing = false; endScreen = false;
            startTime = Time.time; realSinceFall = 0f; waveT0 = -1f; waveEnd = -100f;
            worstMs = Time.unscaledDeltaTime * 1000f; worstAt = 0f; worstLogged = false; impactReal = -1f;
            ZRuleProf.Ending.Mark(); probeNextLine = 1f; probeFixedStamp = 0; probeFrames = 0; probeSum = 0f; probeWorst = 0f; probeFixed = 0; probeFixedMs = 0; probeTicks = 0; probeRuleMs = 0; probeCpuMs = 0; probeGpuMs = 0; probeTimed = 0;
            var c = ZGame.PxToWorld(e.x, e.y); c.y = game.GroundY(c.x, c.z); fortCentre = c;
            var fort = game.World.GetAny(e.objId); if (fort != null) { fortCentre = game.CenterWorld(fort); }
                                                                                
            blockRects.Clear();
            foreach (var o in game.World.Objects)
                if (o.Kind == ZKind.Building || (o.Kind == ZKind.MapItem && o.Type == "rock" && !o.Destroyed))
                    blockRects.Add(new RectInt(o.LocX, o.LocY, Mathf.Max(8, o.WidthPix), Mathf.Max(8, o.HeightPix)));
            BeginCamera();
            Debug.Log($"[OpenZ] ending: {team} eliminated at {fortCentre}; camera {(camActive ? "glides to the fort" : "untouched")}");
        }

        void OnImpact(Vector3 at, bool ours)
        {
            if (!running || impacted) return;
            impacted = true; impactReal = realSinceFall;
            if (waveT0 < 0f) StartWave(at);
        }

        void StartWave(Vector3 at)
        {
            origin = at; waveT0 = Time.time;
            foreach (var d in doomed) d.dist0 = Flat(PosOf(d) - origin).magnitude;
            doomed.Sort((a, b) => a.dist0.CompareTo(b.dist0));
            Debug.Log($"[OpenZ] ending: death wave from {at}, {doomed.Count} held deaths (nearest {(doomed.Count > 0 ? doomed[0].dist0 : 0f):F0} m, farthest {(doomed.Count > 0 ? doomed[doomed.Count - 1].dist0 : 0f):F0} m)");
            if (doomed.Count == 0) waveEnd = Time.time;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        Vector3 PosOf(Doomed d)
        {
            if (d.v && d.v.gameObject.activeInHierarchy) return d.v.transform.position;
            return game.CenterWorld(d.o);
        }

                                                                                                                                        
        public static float Delay(float dist)
        {
            if (dist <= 4f) return 0.02f + dist * 0.005f;
            if (dist <= 95f) { float x = (dist - 4f) / 91f; return 1.8f * (1f - Mathf.Pow(1f - x, 1f / 3f)); }
            return Mathf.Min(WaveMax, 1.8f + (dist - 95f) / Mathf.Max(1f, WaveOuterSpeed));
        }

        void ReleaseDue()
        {
            float el = waveT0 >= 0f ? Time.time - waveT0 : 0f;
            int budget = flushing ? 14 : MaxDeathsPerFrame, done = 0;
            for (int i = 0; i < doomed.Count; i++)
            {
                var d = doomed[i];
                if (!flushing)
                {
                    float dist = Flat(PosOf(d) - origin).magnitude;
                    if (el < Mathf.Max(0f, Delay(dist) + d.jitter)) continue;
                }
                int cost = d.o.Kind == ZKind.Building ? BuildingCost : 1;
                if (done > 0 && cost > budget) break;
                Release(d); doomed.RemoveAt(i); i--; done++; budget -= cost;
                if (budget <= 0) break;
            }
            if (doomed.Count == 0 && waveEnd < 0f) { waveEnd = Time.time; Debug.Log($"[OpenZ] ending: death wave over {Time.time - waveT0:F2} s after the impact"); }
        }

        void Release(Doomed d)
        {
            int id = d.o.Id;
            doomedIds.Remove(id); releasedIds.Add(id); releasedAt[id] = Time.time;
            if (d.o.Kind == ZKind.Robot && d.v && d.v.isActiveAndEnabled && !d.v.Dying)
            {
                var anim = d.v.GetComponentInChildren<Animator>(); if (anim) anim.speed = 1f;
                var p = d.v.transform.position;
                var blast = origin + Random.insideUnitSphere * 0.8f; blast.y = p.y - 2.5f;                                               
                d.v.Die(false, true, blast);
            }
            else if ((d.o.Kind == ZKind.Vehicle || d.o.Kind == ZKind.Cannon) && !d.o.IsShuttle && d.v && d.v.isActiveAndEnabled && !d.v.Dying)                                                                                                              
                d.v.Die(false, true, d.v.transform.position);                                                                                                        
            var e = d.e; e.flag = false; e.flag2 = true;                                                                                              
            game.World.Events.Add(e);
        }

        void ReleaseDebris()
        {
            for (int i = heldDebris.Count - 1; i >= 0; i--)
            {
                var e = heldDebris[i];
                bool due = flushing || (!doomedIds.Contains(e.objId) && releasedAt.TryGetValue(e.objId, out var t) && Time.time - t >= 3.2f);
                if (!due) continue;
                game.World.Events.Add(e); heldDebris.RemoveAt(i);
            }
        }

        void EndScreen()
        {
            endScreen = true;
            ReleaseCamera();
            if (doomed.Count > 0 || heldDebris.Count > 0) flushing = true;                                                              
        }

                                                                                                                                
        void StepFlee(float dt)
        {
            float since = Time.time - startTime;
            foreach (var d in doomed)
            {
                if (d.o.Kind != ZKind.Robot || !d.v || !d.v.isActiveAndEnabled || d.v.Dying) continue;
                var tr = d.v.transform;
                if (!d.fleeInit) InitFlee(d, tr);
                if (since < d.start) continue;
                var anim = d.anim;
                if (d.slump || d.blocked || since - d.start > d.runFor)
                {
                    if (!d.slumped) { d.slumped = true; d.slumpAt = Time.time; Play(anim, d, "landing", "idle", 0.25f, 0.45f); }
                    else if (anim && Time.time - d.slumpAt > 0.5f && anim.speed > 0.06f) anim.speed = 0.04f;                             
                    continue;
                }
                if (!d.fleeing) { d.fleeing = true; Play(anim, d, "run_forward", "walking", 0.15f, 1.15f); if (anim && anim.layerCount > 1) anim.SetLayerWeight(1, 0f); }
                var pos = tr.position;
                var px = ZGame.WorldToPx(pos);
                var cls = game.World.Map.ClassAt(px.x >> 4, px.y >> 4);
                float speed = d.speed * (cls == ZClass.Water ? 0.55f : 1f);
                var next = pos + d.dir * speed * dt;
                if (!Walkable(next, d)) { d.blocked = true; continue; }
                next.y = game.GroundY(next.x, next.z);
                tr.position = next;
                float yaw = Mathf.Atan2(d.dir.x, d.dir.z) * Mathf.Rad2Deg + UnitAim.ModelYaw(d.v.gameObject, d.o, 180f);
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-dt * 10f));
            }
        }

        void InitFlee(Doomed d, Transform tr)
        {
            d.fleeInit = true;
            d.anim = d.v.GetComponentInChildren<Animator>();
            float h1 = (d.o.Id * 0.7548776f) % 1f, h2 = (d.o.Id * 0.5698403f + 0.17f) % 1f, h3 = (d.o.Id * 0.3819660f + 0.61f) % 1f;
            var away = Flat(tr.position - fortCentre);
            if (away.sqrMagnitude < 0.25f) away = new Vector3(Mathf.Cos(h1 * 6.283f), 0f, Mathf.Sin(h1 * 6.283f));
            d.dir = Quaternion.Euler(0f, (h2 - 0.5f) * 60f, 0f) * away.normalized;
            d.speed = Mathf.Lerp(FleeSpeedMin, FleeSpeedMax, h3);
            d.start = 0.15f + 0.75f * h2;                                                                                             
            d.runFor = 1.8f + 2.4f * h1;
            d.slump = h3 > FleeShare;
            var px = ZGame.WorldToPx(tr.position);
            for (int i = 0; i < blockRects.Count; i++) if (blockRects[i].Contains(new Vector2Int(px.x, px.y))) { d.insideRect = i; break; }
        }

        bool Walkable(Vector3 p, Doomed d)
        {
            var px = ZGame.WorldToPx(p);
            var cls = game.World.Map.ClassAt(px.x >> 4, px.y >> 4);
            if (cls == ZClass.Impassable || cls == ZClass.DeepWater) return false;
            var q = new Vector2Int(px.x, px.y);
            for (int i = 0; i < blockRects.Count; i++) if (i != d.insideRect && blockRects[i].Contains(q)) return false;
            return true;
        }

        static void Play(Animator anim, Doomed d, string want, string fallback, float fade, float speed)
        {
            if (!anim || !anim.isActiveAndEnabled) return;
            bool tough = d.o.Type == "tough";
            string s = Has(anim, want) ? want : Has(anim, fallback) ? fallback : tough && Has(anim, "bazooka_idle") ? "bazooka_idle" : null;
            if (s == null) return;
            anim.CrossFadeInFixedTime(s, fade, 0, ((d.o.Id * 0.137f) % 1f) * 0.3f);
            anim.speed = speed;
        }

        static bool Has(Animator a, string s) => a.HasState(0, Animator.StringToHash(s)) || a.HasState(0, Animator.StringToHash("Base Layer." + s));

                                                                                                                  
                                                                                         
        static int nextRun = (System.Environment.TickCount & int.MaxValue) % 3;
        int run, direction;
        float mast, bearing;
        Camera blastLens;

        static float EaseShot(float x)
        {
            x = Mathf.Clamp01(x);
            return x*x*x*(10f+x*(-15f+6f*x));
        }

        void PlanBlastView()
        {
            run = nextRun;
            nextRun = (run+1)%3;
            blastLens = cam.GetComponent<Camera>();
                                                                        
                                                                           
            Vector2 size = new Vector2(cam.mapSizeMeters.x,cam.mapSizeMeters.y);
            float best = float.MaxValue;
            for (int n=-10;n<=10;n++)
            {
                int sign = n<0 ? -1 : n>0 ? 1 : run==1 ? -1 : 1;
                float mid = n*12f;
                float penalty = Mathf.Abs(mid)*.05f + ((sign<0)==(run==1) ? 0f : 1.4f);
                float high = 0f;
                for (int j=-4;j<=4;j++)
                {
                    var ray = Quaternion.Euler(0,mid+j*10f,0)*Vector3.back;
                    for (int d=12;d<=66;d+=6)
                    {
                        var p = fortCentre + ray*d;
                        float margin = Mathf.Min(Mathf.Min(p.x,size.x-p.x),Mathf.Min(-p.z,size.y+p.z));
                        if (margin<4f) { penalty += (4f-margin)*.09f; continue; }
                        high = Mathf.Max(high,game.TerrainY(p.x,p.z)-fortCentre.y);
                    }
                }
                penalty += high*2f;
                if (penalty>=best) continue;
                best=penalty; bearing=mid; direction=sign; mast=Mathf.Clamp(high,0f,9f);
            }
        }

        internal static bool DirectBlast => Enabled && DriveCamera && Orbit && I && I.running &&
            I.camActive && !I.endScreen && I.cam && I.cam.follow==I.camTarget && !GateBattery.Running;

        internal static void FrameBlast(RtsCamera view, Vector3 jitter)
        {
            if (DirectBlast && I.cam==view && I.blastLens) I.PlaceBlast(view,jitter);
        }

        void PlaceBlast(RtsCamera view, Vector3 jitter)
        {
            float eta=OpenZNukeStrike.SecondsToImpact;
            if (!impacted && eta<0f) return;
            float age=impacted ? Mathf.Max(0f,Time.time-OpenZNukeStrike.LastImpactTime) : -eta;
            if (age<=-2.28f || age>=7.32f) return;
            float t=impacted ? realSinceFall-impactReal : -eta;
            bool reverse=run==1, plunge=run==2;
                                                                          
                                                                            
            float approach=EaseShot((t+2.28f)/(plunge?4.12f:reverse?3.04f:3.58f));
            float departure=EaseShot((age-(plunge?3.24f:reverse?4.02f:3.7f))/(plunge?4.08f:reverse?3.30f:3.62f));
            float blend=approach*(1f-departure);
            var tr=view.transform;
            var pivot=impacted ? origin : fortCentre;
            var rel=tr.position-jitter-pivot;
            float yaw0=Mathf.Atan2(-rel.x,-rel.z)*Mathf.Rad2Deg;
            float r0=new Vector2(rel.x,rel.z).magnitude;
            float arc, bank, low, width;
            float crown=1f-Mathf.Exp(-.428f*Mathf.Max(0f,age));
            float rise=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2.4f,6.55f,age));
            if (plunge)
            {
                                                                       
                                                             
                arc=-63f+121f*EaseShot((t+.10f)/6.92f);
                bank=3.1f-6.1f*EaseShot((t-.05f)/3.7f);
                low=8.1f+21f*rise;
                width=12.8f+2.8f*crown+3.8f*rise;
            }
            else if (reverse)
            {
                                                                       
                                                                            
                arc=-48f+91f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-1.35f,6.85f,t));
                bank=-2.3f+3.2f*EaseShot((t-.15f)/3.2f);
                low=8.65f+7.15f*rise;
                width=17.15f-2.55f*crown+2.92f*rise;
            }
            else
            {
                                                                        
                                                                        
                arc=-48f+94f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.54f,5.63f,t));
                bank=2.2f-3.6f*EaseShot((t+.5f)/3.54f);
                low=9.9f-2.5f*crown+14f*rise;
                width=12.15f+3.24f*crown+2.9f*rise;
            }
                                                                                
                                                                           
            float yaw=yaw0+(Mathf.DeltaAngle(yaw0,bearing)+direction*arc)*blend;
            float roll=bank*direction*blend*(1f-EaseShot((age-2.3f)/2.45f));
            float aim=4.2f+7.3f*crown+3.75f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(3.55f,5.47f,age));
            float tan=Mathf.Tan(blastLens.fieldOfView*Mathf.Deg2Rad*.5f);
            float fit=Mathf.Max(1f,1.42f/Mathf.Max(.6f,blastLens.aspect));
            float range=Mathf.Clamp(width*fit/Mathf.Max(.12f,tan),38f,74f);
            float skirt=EaseShot((age-3.24f)/1.82f)*(1f-EaseShot((age-5.64f)/1.68f));
            float radius=Mathf.Lerp(r0,range,blend)*(1f+(plunge?.215f:.19f)*skirt);
            float y=Mathf.Lerp(rel.y,low+mast,blend);
            var eye=pivot+Quaternion.Euler(0f,yaw,0f)*new Vector3(0f,y,-radius);
            float pitch=Mathf.Atan2(y-aim*blend+1.24f*skirt,radius)*Mathf.Rad2Deg;
            float basePitch=Mathf.Atan2(rel.y,r0)*Mathf.Rad2Deg;
            float bias=Mathf.DeltaAngle(basePitch,tr.eulerAngles.x)*(1f-blend);
            yaw+=Mathf.DeltaAngle(yaw0,tr.eulerAngles.y)*(1f-blend);
            tr.SetPositionAndRotation(eye+jitter,Quaternion.Euler(pitch+bias,yaw,roll));
        }


        void BeginCamera()
        {
            if (!DriveCamera || GateBattery.Running) return;
            cam = FindFirstObjectByType<RtsCamera>(); if (!cam) return;
            if (!camTarget) camTarget = new GameObject("OpenZ_EndingCamTarget").transform;
            camPrevFollow = cam.follow;
            camFrom = new Vector3(cam.focus.x, 0f, cam.focus.z);
            camTo = new Vector3(fortCentre.x, 0f, fortCentre.z + CamNorth);                                                                                 
            camTarget.position = camFrom; cam.follow = camTarget;
            cam.ZoomTo(FortZoom);
            glide = 0f; camActive = true; orbitT = -1f;
            if (Orbit) PlanBlastView();
        }

                                                                             
                                                                           
                                                                        
        internal static float CameraStep => Time.captureDeltaTime>0f
            ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        void StepCamera()
        {
            if (!camActive || !cam || !camTarget) return;
            if (GateBattery.Running || endScreen) { ReleaseCamera(); return; }
            if (orbitT >= 0f && cam.follow != camTarget) { ReleaseCamera(); return; }                                                                   
            if (Time.timeScale > 0f) glide += CameraStep;
            float k = Mathf.Clamp01(glide / Mathf.Max(0.1f, GlideSeconds));
            float e = k * k * k * (k * (k * 6f - 15f) + 10f);                                                                         
            camTarget.position = Vector3.Lerp(camFrom, camTo, e);
            if (Orbit && orbitT < 0f && waveT0 >= 0f && k >= 1f)
            {                                                                                           
                orbitT = 0f; watchGate = -1f;
                orbitCentre = new Vector3(cam.focus.x, 0f, cam.focus.z - CamNorth);                                                                   
                orbitSign = OrbitSign(orbitCentre);
                if (blastLens && Mathf.Abs(bearing)<60f) orbitSign=direction;
                cam.yawHeld = true; cam.unclamped = true;
            }
            if (orbitT >= 0f)
            {
                if (Time.timeScale > 0f) orbitT += CameraStep;
                float u = Mathf.Clamp01(orbitT / Mathf.Max(1f, OrbitSeconds));
                float eo = u * u * u * (u * (u * 6f - 15f) + 10f);                                                                      
                float yaw = orbitSign * OrbitDegrees * eo;
                cam.yaw = yaw;
                float age=impacted?Time.time-OpenZNukeStrike.LastImpactTime:0;
                if(watchGate<0 && age>5.45f)
                {
                    watchGate=0;
                    var lens=Camera.main;
                    if(lens && game && game.World.GameOver && !OpenZVictory.FinalePlaying)
                    {
                        foreach(var kv in game.Views)
                        {
                            var v=kv.Value;
                            if(!v || !v.isActiveAndEnabled || v.Dying || v.Obj==null ||
                                v.Obj.Owner!=game.World.Winner || v.Obj.Kind!=ZKind.Robot ||
                                !v.GetComponent<OpenZCheer>())continue;
                            var p=lens.WorldToViewportPoint(v.transform.position);
                            if(p.z>0 && p.x>.11f && p.x<.89f && p.y>-.025f && p.y<.24f)
                                watchGate=Mathf.Max(watchGate,Mathf.Clamp((.245f-p.y)*42f,0f,5.6f));
                        }
                    }
                }
                float descent=Mathf.SmoothStep(0f,Mathf.Max(0,watchGate),Mathf.InverseLerp(5.96f,7.68f,age));
                camTarget.position = orbitCentre + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, CamNorth-descent);
            }
            if (waveEnd > 0f)
            {                                                                    
                float p = Mathf.Clamp01((Time.time - waveEnd) / Mathf.Max(0.5f, PushInSeconds));
                cam.ZoomTo(Mathf.Lerp(FortZoom, PushInZoom, p * p * (3f - 2f * p)));
            }
        }

                                                                                                                                              
                                        
        float OrbitSign(Vector3 centre)
        {
            var c = cam ? cam.GetComponent<Camera>() : null;
            float fov = c ? c.fieldOfView : 32f, aspect = c ? c.aspect : 16f / 9f;
            float plus = OffMap(centre, OrbitDegrees, fov, aspect), minus = OffMap(centre, -OrbitDegrees, fov, aspect);
            float sign = minus + 0.5f < plus ? -1f : 1f;
            OrbitInfo = $"orbit {(sign > 0 ? "+" : "-")}{OrbitDegrees:0} deg over {OrbitSeconds:0} s round {centre}: off-map corner metres +{plus:0.0} / -{minus:0.0}";
            Debug.Log("[OpenZ] ending: " + OrbitInfo);
            return sign;
        }

        float OffMap(Vector3 centre, float yaw, float fov, float aspect)
        {
            float h = FortZoom, back = h / Mathf.Tan(cam.pitch * Mathf.Deg2Rad);
            var rot = Quaternion.Euler(cam.pitch, yaw, 0f);
            var focus = centre + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, CamNorth);
            var pos = focus + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, h, -back);
            float ty = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), tx = ty * aspect, sum = 0f;
            foreach (var (u, v) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f), (0f, 1f) })
            {
                var d = rot * new Vector3(u * tx, v * ty, 1f);
                if (d.y > -1e-3f) { sum += 999f; continue; }
                var g = pos + d * (-pos.y / d.y);
                float ox = Mathf.Max(0f, Mathf.Max(-g.x, g.x - cam.mapSizeMeters.x)), oz = Mathf.Max(0f, Mathf.Max(g.z, -cam.mapSizeMeters.y - g.z));
                sum += Mathf.Sqrt(ox * ox + oz * oz);
            }
            return sum;
        }

        void ReleaseCamera()
        {
            if (cam) { cam.yawHeld = false; }                                                                                                                          
            if (!camActive) return;
            camActive = false;
            if (cam && cam.follow == camTarget) cam.follow = camPrevFollow;
        }

                                                                                                                                          
        static readonly string[] WarmClips =
        {
            "v3-aircraft-engine-a", "legacy-nuclear-launch", "demo-flyby-whoosh", "v3-bomb-release-a", "nuke-descent-20260909",
            "legacy-nuke", "legacy-nuke-long", "explosion-v1-20260909", "explosion-v2-20260909", "explosion-v3-20260909", "v3-collapse-large-a",
            "v3-collapse-large-b", "building-collapse-20260909", "building-settle-20260909", "final-metal-land-a", "final-metal-land-b",
            "v3-collapse-small-a", "v3-collapse-small-b", "v3-collapse-medium-a", "v3-collapse-medium-b",
        };

        IEnumerator Prewarm()
        {
            yield return null; yield return null;
            while (game == null || game.World == null) { if (!game) game = ZGame.I; yield return null; }
            float t0 = Time.realtimeSinceStartup; int buildings = 0;
                                                                                                                                           
            var plane = Resources.Load<GameObject>("OpenZ/FX/airstrike_plane");
            var bomb = Resources.Load<GameObject>("OpenZ/FX/legacy_nuke");
            Resources.Load<GameObject>("OpenZ/FX/combat_fx");
            var nukeShader = Shader.Find("OpenZ/Nuke"); var addShader = Shader.Find("OpenZ/FxAdditive");
            yield return null;
                                                                                                                     
            foreach (var kv in new List<KeyValuePair<int, GameObject>>(game.StaticViews))
            {
                if (!kv.Value || game.World == null) continue;
                var o = game.World.Get(kv.Key);
                if (o == null || o.Kind != ZKind.Building || o.IsBridge || o.Destroyed) continue;
                var br = BuildingBreaker.For(kv.Value, o);
                if (!br.IsPrepared) { br.Prepare(); buildings++; yield return null; }
            }
                                                           
            var ca = CombatAudio.I;
            if (ca) foreach (var n in WarmClips) { var c = ca.Clip(n); if (c && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData(); }
                                                                                                                                     
            yield return WarmRender(plane, bomb, nukeShader, addShader);
            Debug.Log($"[OpenZ] ending prewarm: {buildings} building debris sets, strike assets, warm render, {WarmClips.Length} clips in {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms (spread over frames)");
        }

        IEnumerator WarmRender(GameObject plane, GameObject bomb, Shader nukeShader, Shader addShader)
        {
            var c = Camera.main; if (!c) yield break;
            var root = new GameObject("OpenZ_Warmup").transform;
            var mats = new List<Material>();
            try
            {
                if (plane) Instantiate(plane, root, false);
                if (bomb) Instantiate(bomb, root, false);
                var sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
                void Ball(Material m, bool shadows)
                {
                    if (!m || !sphere) return;
                    var g = new GameObject("warm_" + m.name); g.transform.SetParent(root, false);
                    g.AddComponent<MeshFilter>().sharedMesh = sphere;
                    var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
                    r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                }
                if (nukeShader) { var m = new Material(nukeShader); mats.Add(m); Ball(m, false); }
                if (addShader) { var m = new Material(addShader) { renderQueue = 3100 }; mats.Add(m); Ball(m, false); }
                foreach (var m in BuildingBreaker.WarmMaterials()) Ball(m, true);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            }
            catch (System.Exception e) { Debug.LogWarning("[OpenZ] ending warm render: " + e.Message); }
            for (int f = 0; f < 4; f++)
            {
                if (!c) break;
                                                                                                                                   
                root.SetPositionAndRotation(c.transform.position + c.transform.forward * (c.nearClipPlane + 0.6f) + c.transform.right * (f * 1e-4f), c.transform.rotation);
                root.localScale = Vector3.one * 1e-5f;
                yield return null;
            }
            Destroy(root.gameObject);
            foreach (var m in mats) Destroy(m);
        }

        void LogWorst() => Debug.Log($"[OpenZ] ending hitch meter: worst frame {worstMs:F0} ms at +{worstAt:F2} s after the fort fell (impact at +{impactReal:F2} s)");

                                                                                                                                     
        void FixedUpdate()
        {
            if (!running || realSinceFall >= ProfileSeconds) return;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (probeFixedStamp != 0) probeFixedMs += (now - probeFixedStamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;                                                    
            probeFixedStamp = now; probeFixed++;
        }

                                                                                                                                                          
        void StepProfile()
        {
            if (realSinceFall >= ProfileSeconds + 1f) return;
            if (probeFixedStamp != 0)
            {                                                                                                         
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - probeFixedStamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency - ZGame.RuleMsLastFrame;
                if (ms > 0) probeFixedMs += ms;
                probeFixedStamp = 0;
            }
            float frameMs = Time.unscaledDeltaTime * 1000f;
            probeFrames++; probeSum += frameMs; if (frameMs > probeWorst) probeWorst = frameMs;
            probeTicks += ZGame.RuleTicksLastFrame; probeRuleMs += ZGame.RuleMsLastFrame;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, probeTimings) > 0 && probeTimings[0].cpuFrameTime > 0)
            { probeCpuMs += probeTimings[0].cpuMainThreadFrameTime; probeGpuMs += probeTimings[0].gpuFrameTime; probeTimed++; }
            if (realSinceFall < probeNextLine) return;
            int bodies = 0, awake = 0, parts = 0;
            foreach (var b in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) { if (b.isKinematic) continue; bodies++; if (!b.IsSleeping()) awake++; }
            foreach (var p in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) parts += p.particleCount;
            float n = Mathf.Max(1, probeFrames);
            Debug.Log($"[OpenZ] ending profile +{probeNextLine:F0} s: {probeFrames} frames, average {probeSum / n:F0} ms, worst {probeWorst:F0} ms; per frame {probeFixed / n:F1} fixed updates taking {probeFixedMs / n:F1} ms and {probeTicks / n:F1} rule ticks taking {probeRuleMs / n:F1} ms, {ZRuleProf.Ending.Take()}"
                      + (probeTimed > 0 ? $"; main thread {probeCpuMs / probeTimed:F1} ms, graphics card {probeGpuMs / probeTimed:F1} ms" : "")
                      + $"; moving bodies {awake} of {bodies}, particles {parts}, largest time step {Time.maximumDeltaTime:F2} s");
            probeNextLine += 1f; probeFrames = 0; probeSum = 0f; probeWorst = 0f; probeFixed = 0; probeFixedMs = 0; probeTicks = 0; probeRuleMs = 0; probeCpuMs = 0; probeGpuMs = 0; probeTimed = 0;
        }

                                                                                
        public static string Status()
        {
            if (!I) return "OpenZEnding: none";
            var s = $"OpenZEnding: running {I.running}, loser {I.loser}, impacted {I.impacted}, held {I.doomed.Count}, released {I.releasedIds.Count}, debris held {I.heldDebris.Count}, wave end {I.waveEnd:F1}, real since fall {I.realSinceFall:F1} s, camera {(I.camActive ? "driven" : "free")}, worst frame {I.worstMs:F0} ms at +{I.worstAt:F2} s (impact +{I.impactReal:F2} s)";
            Debug.Log("[OpenZ] " + s);
            return s;
        }
    }
}

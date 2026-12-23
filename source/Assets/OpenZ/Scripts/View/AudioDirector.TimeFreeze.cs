                                                                                                                                         
                                                                
using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                            
                      
                                                                                                                                               
                                                                                                                                               
                                                                                                                                           
                                                                                                                                    
                                                                                                                                              
                                                                                                                                                
                                                                                                                                             
                                                                 
                                                                                                                                               
                                                                                                                                                
                                                                                                                                                   
                                                                                                                                               
                                                            
                  
    public partial class AudioDirector
    {
        AudioSource timeFreezeSrc;
                                                                                                              
        public static int OwnUiPlays;
        public static string LastOwnUi = "-";

        /// <summary>One take of a 2D UI event on the director's own source. False = no such event / no clips (the caller falls back to UI()).</summary>
        public static bool PlayOwnUi(string id, float extraDb = 0f)
        {
            if (!I && !EnsureLive()) return false;
            var me = I; if (!me || !me.Loaded || id == null) return false;
            id = Canon(id);
            var d = me.Def(id);
            if (d == null || Silent.Contains(id) || d.loaded == null || d.loaded.Count == 0) return false;
            int idx = me.Pick(d, null);
            if (idx < 0 || idx >= d.loaded.Count || !d.loaded[idx]) return false;
            var clip = d.loaded[idx];
            if (!me.timeFreezeSrc)
            {
                var go = new GameObject("AudioDirector_TimeFreeze"); go.transform.SetParent(me.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.ignoreListenerPause = true; s.priority = 0; s.bypassReverbZones = true; s.dopplerLevel = 0f;
                me.timeFreezeSrc = s;
            }
            float gain = idx < d.gains.Count ? d.gains[idx] : 0f;
            float vol = Mathf.Clamp01(Db(d.volDb + gain + OzMixTrim.AdDb(d.id) + extraDb) * me.masterVolume * Db(me.BusGainDb(d.bus)));
            var src = me.timeFreezeSrc;
            src.ignoreListenerPause = true; src.volume = 1f;
            src.pitch = d.pitchMul * (1f + (d.pitchVar > 0f ? Random.Range(-d.pitchVar, d.pitchVar) : 0f));
            src.PlayOneShot(clip, vol);
            me.lastUi[id] = Time.unscaledTime;
            OzSoundLog.Add("AD", id, OzGcCache.NameOf(clip), "PLAY own UI source (tactical pause)", vol, me.ListenerPos);
            OwnUiPlays++; LastOwnUi = id + " " + clip.name + " " + vol.ToString("0.000");
            return true;
        }
    }
}

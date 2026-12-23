using System;
using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                                 
                                                                                                                                                  
                                                                                                                                               
                            
                                                                                                                                                  
                                                                                                                                                 
                                                                                                                                                
                                                                                                       
                                                                                                                                          
                                                                                                                                           
                                                                                                                                                 
                                                                                                                                           
                                                                                                              
                                                                                                                                                 
                                                                                                                                           
                                    
                                                                                                                                                   
                                                                                                                                             
                                                                                                                                               
                                                                                                         
               
                                                                            
                  
    public sealed class OzRadarBarsRule
    {
        /// <summary>The fade (s, unscaled time): 0.35 s, always (the lead's decision 6; CALM MODE does not shorten it: a fade, not a flash).</summary>
        public const float FadeSeconds = 0.35f;
        /// <summary>The longest frame step the fade takes (s): a hitch or an unpause never jumps.</summary>
        public const float MaxStep = 0.1f;
                                                                                                                                                  
                                                                                                           
        public const double HoldSec = 0.6;
        /// <summary>At or under this factor an enemy bar is not drawn at all (no layout, no draw).</summary>
        public const float Hidden = 0.004f;
        /// <summary>The unit panel's small health label while it shows an enemy without a radar (the label style of UI/OpenZHud.HeroRegen.cs), and
        /// its short form where the long one would reach the health value (measured once by the panel, as the hero line does).</summary>
        public const string LabelNeedsRadar = "HEALTH · NEEDS RADAR", LabelNeedsRadarShort = "NEEDS RADAR", LabelHealth = "HEALTH";

                                                                                                                    
        public const int NoChange = 0, NewMatch = 1, RuleChanged = 2, RadarGained = 3, RadarLost = 4;

        /// <summary>The fade's progress 0..1 (1 = enemy bars shown) and the drawn factor K = smootherstep(P).</summary>
        public float P { get; private set; } = 1f;
        public float K { get; private set; } = 1f;
                                                                                                                                                                
        public bool RuleOn { get; private set; }
        public bool Owns { get; private set; }
        public Team Human { get; private set; } = Team.Red;
        /// <summary>The radar truth of this frame as it came in (not held; false while the rule is off).</summary>
        public bool Raw { get; private set; }
                                                                                                                                             
        public bool Pending { get; private set; }
        public double PendingSince { get; private set; }
        /// <summary>How often the truth changed while the rule acted (this instance's life; a contested flag counts 5 a second).</summary>
        public int Flips { get; private set; }
        /// <summary>Why the rule is off (null = on).</summary>
        public string Why { get; private set; } = "no match yet";
        bool started;

        public void Reset() { P = 1f; K = 1f; RuleOn = false; Owns = false; Raw = false; Pending = false; PendingSince = 0; Flips = 0; Human = Team.Red; Why = "no match yet"; started = false; }

        /// <summary>One frame. why = the off reason (null = the rule acts), owns = the player's side owns a standing radar (the truth, this
        /// frame), dt = the frame's unscaled time, fade = the fade's length (s), fresh = a new match (snap to the end state), now = the game time
        /// (s; the sim clock, stopped in the pause; NaN or infinite = no clock: a change counts at once). Returns what changed (the constants).</summary>
        public int Advance(string why, bool owns, Team human, float dt, float fade, bool fresh, double now)
        {
            bool on = why == null, raw = on && owns;
            int ch = NoChange;
            if (fresh || !started) { ch = NewMatch; Owns = raw; Pending = false; }
            else if (on != RuleOn) { ch = RuleChanged; Owns = raw; Pending = false; }                    // a switch: at once (the fade still eases it)
            else if (on)
            {
                if (raw != Raw) Flips++;
                if (raw == Owns) Pending = false;                                                         // back as it was before the hold ran out: nothing happened
                else
                {
                    bool clock = !double.IsNaN(now) && !double.IsInfinity(now);
                    if (!Pending || !clock || !(now >= PendingSince)) { Pending = true; PendingSince = clock ? now : 0; }
                    if (!clock || now - PendingSince >= HoldSec) { Owns = raw; Pending = false; ch = raw ? RadarGained : RadarLost; }
                }
            }
            started = true; RuleOn = on; Raw = raw; Why = why; Human = human;
            float target = !on || Owns ? 1f : 0f;
            P = ch == NewMatch ? target : Step(P, target, dt, fade);
            K = Ease(P);
            return ch;
        }

        /// <summary>The factor an object's health bar is drawn with: K for an enemy, 1 for the player's own and neutral objects.</summary>
        public float Alpha(Team owner) => IsEnemy(owner, Human) ? K : 1f;
                                                                                                                                                        
        public bool Hides(Team owner) => RuleOn && !Owns && IsEnemy(owner, Human);
                                                                                                                                                     
                                                                                                                                                  
        public bool BarOff(Team owner) => !(Alpha(owner) > Hidden);

                                                                                                                                                   
        public static bool IsEnemy(Team owner, Team human) => owner != Team.Neutral && owner != human;

        /// <summary>smootherstep: 6t^5 - 15t^4 + 10t^3 (0 at 0, 1/2 at 1/2, 1 at 1, flat at both ends, symmetric).</summary>
        public static float Ease(float t)
        {
            if (!(t > 0f)) return 0f;
            if (t >= 1f) return 1f;
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        /// <summary>p moved toward target by dt / seconds (dt capped at MaxStep; a NaN or negative dt does not move it; seconds 0 = at once).</summary>
        public static float Step(float p, float target, float dt, float seconds)
        {
            if (!(seconds > 0f)) return target;
            if (!(dt > 0f)) dt = 0f; else if (dt > MaxStep) dt = MaxStep;
            float d = dt / seconds;
            return p < target ? Math.Min(target, p + d) : Math.Max(target, p - d);
        }

                                                                                                         
        public static string WhyOff(bool radarDotsSwitch, bool unitEditor, bool zodExact, bool humanSide)
        {
            if (!radarDotsSwitch) return "DV33's switch is off (PlayerPrefs oz_radar_dots 0: every unit and every bar shown)";
            if (unitEditor) return "the Unit editor";
            if (zodExact) return "'Zod exact' (the Zod Engine shows an enemy's health on mouse-over with no radar)";
            if (!humanSide) return "no human side (a computer match)";
            return null;
        }

                                                                                                                                         
        public static string PanelLabel(bool barOff) => barOff ? LabelNeedsRadar : LabelHealth;

                                                                                                                                             
                                                                                                                                             
        public sealed class LogPace
        {
            public readonly float Every;
            float next = float.NegativeInfinity;
            /// <summary>Changes since the last line that got no line of their own.</summary>
            public int Held { get; private set; }
            public LogPace(float every) { Every = every; }
            public void Reset() { next = float.NegativeInfinity; Held = 0; }
                                                                                                                                              
            public bool Change(float now, bool force) { if (force || !(now < next)) return true; Held++; return false; }
                                                                                                                                      
            public bool Quiet(float now) => Held > 0 && !(now < next);
            public void Wrote(float now) { next = now + Every; Held = 0; }
        }
    }
}

using UnityEngine;

namespace OpenZ
{
                 
                                                                                                                                      
                                                                                                                                   
                                                                                                                             
                                                                                                                                    
                                                                                                                                 
                                                                                                   
                  
    public static class UnitSheen
    {
        public static Vector4 Value = new Vector4(2.6f, 0.15f, 0.32f, 0.08f);   // 10:10 look check: 2.2 / 0.12 read barely different from matte at RTS zoom
        static readonly int Id = Shader.PropertyToID("_OZSheen");

        public static void Apply(bool on) => Shader.SetGlobalVector(Id, on ? Value : new Vector4(1f, 0f, 0f, 0f));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { bool on = true; try { on = PlayerPrefs.GetInt("oz_sheen", 1) == 1; } catch { } Apply(on); }
    }
}

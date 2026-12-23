using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenZ
{
                 
                                                                                                                                       
                                                                                                                                     
                                                    
                                                                                                                                   
                                                                                                                                        
                                                                                                                              
                                                                                                                        
                                                                                     
                                                                                                                                   
                                                                                                                                    
                                                                                                 
                                                             
                  
    public static class OzL16GravelJoins
    {
        public const string PictureRes = "OpenZ/Ground/L16_gravel_joins";
                                                                                                                                        
                                                                                                                                         
                                                                                                                 
        public static float Amount = 1f, Strength = 0.85f, StudsOff = 1f;
        /// <summary>Stored colour (sRGB, as the ground's own tints) of the pale earth over the asphalt (the path's earth colours are
        /// set against the grass showing through; over the grey asphalt this one gives the same tone).</summary>
        public static Vector3 Dust = new Vector3(0.490f, 0.445f, 0.335f);
        public static bool On { get; private set; }
        static Texture2D pic;
        static readonly int IdMask = Shader.PropertyToID("_OzJoinMask"), IdRule = Shader.PropertyToID("_OzJoinRule"), IdEarth = Shader.PropertyToID("_OzJoinEarth");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded;
            Apply();
        }

        static void Loaded(Scene s, LoadSceneMode m) => Apply();

        /// <summary>On level 16 the path mouths, elsewhere none.</summary>
        public static void Apply()
        {
            bool l16 = ZGame.I && ZGame.I.level == "L16";
            if (l16 && !pic) pic = Resources.Load<Texture2D>(PictureRes);
            On = l16 && pic;
            Shader.SetGlobalTexture(IdMask, On ? pic : Texture2D.blackTexture);
            Shader.SetGlobalVector(IdRule, On ? new Vector4(Amount, Strength, 0f, StudsOff) : Vector4.zero);
            Shader.SetGlobalVector(IdEarth, new Vector4(Dust.x, Dust.y, Dust.z, 1f));
            if (l16) Debug.Log(On ? $"[OpenZ] L16 gravel path mouths on: picture {pic.width}x{pic.height}, amount {Amount}, strength {Strength}, studs off {StudsOff}"
                                  : "[OpenZ] L16 gravel path mouths: the picture is missing (" + PictureRes + "), the roads stay as they are");
        }

        public static string Status() => $"[OzL16GravelJoins] {(On ? "ON" : "off")} amount {Amount} strength {Strength} studs off {StudsOff} dust {Dust}"
            + $" (the gravel paths: {(OzL16GravelTracks.On ? "on" : "off")}, amount {OzL16GravelTracks.Amount})";
    }
}

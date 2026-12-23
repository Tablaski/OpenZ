using System;

namespace OpenZ.Sim
{
                 
                                                                                                                                                    
                                                                                    
                                                                                                                                              
                                                                                                                                            
                                                                                                                                             
                                                                                                                                                 
                                                                                                                                           
                                                             
                                                                                                                                                    
                                                                                                                                                 
                                                                                                                                                        
                  
    public sealed partial class ZWorld
    {
        /// <summary>DV209 on: level 17's two traffic-light items on their kerb tiles (ZDetailPropsData). Off = the tiles before 1.5 (41, 98) / (68, 98).</summary>
        public static bool TrafficLightsKerbDeviation = false;
        static readonly string[] TrafficLightUids = { "C01", "C02" };
        static readonly int[][] TrafficLightTilesBefore = { new[] { 41, 98 }, new[] { 68, 98 } };

        /// <summary>The footprint tiles of detail prop k of a set: the data's, or with DV209 off level 17's two lights' tiles before 1.5.</summary>
        static int[] DetailPropTiles(ZDetailPropsData.Set set, int k)
        {
            var t = set.Tiles[k];
            if (TrafficLightsKerbDeviation || !ReferenceEquals(set, ZDetailPropsData.L17)) return t;
            int i = Array.IndexOf(TrafficLightUids, set.Uids[k]);
            return i >= 0 ? TrafficLightTilesBefore[i] : t;
        }

        /// <summary>DV209 on: level 17's two light items block no tile at the kerb, as at their old tiles (not passable at load: 0 tiles blocked),
        /// so every path stays as it was (counted: without this the two kerb tiles would close, 2 tiles newly blocked).</summary>
        static bool DetailPropKeepsPath(ZDetailPropsData.Set set, int k) =>
            TrafficLightsKerbDeviation && ReferenceEquals(set, ZDetailPropsData.L17) && Array.IndexOf(TrafficLightUids, set.Uids[k]) >= 0;

        /// <summary>Holds DV209 off (the probes), puts the value back on Dispose.</summary>
        public static IDisposable TrafficLightsKerbOff() => new TrafficLightsKerbHold(false);
        /// <summary>Holds DV209 on (its parity row), puts the value back on Dispose.</summary>
        public static IDisposable TrafficLightsKerbOn() => new TrafficLightsKerbHold(true);
        sealed class TrafficLightsKerbHold : IDisposable
        {
            readonly bool was = TrafficLightsKerbDeviation;
            public TrafficLightsKerbHold(bool on) { TrafficLightsKerbDeviation = on; }
            public void Dispose() { TrafficLightsKerbDeviation = was; }
        }
    }
}

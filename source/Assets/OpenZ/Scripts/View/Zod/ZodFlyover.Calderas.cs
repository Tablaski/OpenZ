using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodShotList
    {
        static ZodShotList CalderaBriefing(string level,bool blue)
        {
            // Follow the deployed crossing, including the offset southern span on L06.
            // the first pass shows a decision, then the team arrives at its own gate.
            float halfX=level=="L05"?70f:level=="L06"?80f:86f;
            float halfZ=level=="L05"?120f:level=="L06"?116f:110f;
            Vector3 V(float x,float y,float z) => blue ? new Vector3(2f*halfX-x,y,-2f*halfZ-z) : new Vector3(x,y,z);
            ZodCineShotDef[] route;
            if(level=="L05")
            {
                route=new[]{
                    Glide34("basalt_rim",5.21f,V(24,22,-113),V(43,23,-122),V(54,5,-45),V(65,7,-38),43,41),
                    Glide34("lava_forks",5.32f,V(54,62,-173),V(80,67,-168),V(64,0,-125),V(78,2,-116),45,43),
                    Home34(3.42f,blue)};
            }
            else if(level=="L06")
            {
                var bridge=blue
                    ? Glide34("sulphur_span",5.07f,new Vector3(132,48,-135),new Vector3(99,43,-125),new Vector3(91,1,-166),new Vector3(81,1,-176),46,45)
                    : Glide34("sulphur_span",5.07f,new Vector3(45,42,-217),new Vector3(72,49,-205),new Vector3(79,1,-177),new Vector3(89,1,-164),47,46);
                var pools=Glide34("thermal_shelf",4.29f,new Vector3(38,28,-127),new Vector3(51,34,-102),new Vector3(115,9,-103),new Vector3(125,10,-112),46,47);
                route=blue ? new[]{pools,bridge,Home34(3.08f,true)} : new[]{bridge,Home34(2.84f,false)};
            }
            else
            {
                var steel=blue
                    ? Glide34("east_crossing",5.02f,new Vector3(76,37,-143),new Vector3(102,44,-155),new Vector3(112,1,-107),new Vector3(127,0,-103),46,44)
                    : Glide34("west_crossing",5.02f,new Vector3(84,39,-126),new Vector3(59,42,-147),new Vector3(34,1,-87),new Vector3(36,1,-99),45,44);
                var races=Glide34("twin_races",5.31f,new Vector3(73,95,-56),new Vector3(92,99,-67),new Vector3(76,1,-96),new Vector3(90,1,-105),47,45);
                route=blue ? new[]{steel,races,Home34(3.16f,true)} : new[]{steel,Home34(2.94f,false)};
            }
            return new ZodShotList {level=level+(blue?"B":""),open=1.09f,lastMin=2.53f,maxTotal=17.4f,shots=route};
        }
    }
}

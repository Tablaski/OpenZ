// OpenZ, GPL-3.0. Two approaches to the canal junction in the final city.
namespace OpenZ
{
    using UnityEngine;

    public sealed partial class ZodShotList
    {
        static ZodShotList City20(bool blue)
        {
            // The camera crosses the island on opposite diagonals. The crane at
                                                                                      
            var shots = blue
                ? new[] {
                    Glide34("north_service",4.78f,new Vector3(178.8f,54.1f,-58.3f),new Vector3(176.2f,42.7f,-44f),new Vector3(214.6f,3.8f,-46.4f),new Vector3(215.7f,4.2f,-43.9f),34.8f,34.8f),
                    Glide34("parade_route",4.76f,new Vector3(198.6f,32.9f,-171f),new Vector3(170.6f,30.8f,-189.5f),new Vector3(185.2f,-.1f,-214.5f),new Vector3(181.7f,0.4f,-213f),40.5f,40.5f),
                    Glide34("council_island",3.42f,new Vector3(187.7f,41.7f,-131.6f),new Vector3(161.4f,53.6f,-131.9f),new Vector3(158.4f,-0.5f,-158f),new Vector3(156.7f,0.2f,-154.9f),40.9f,40.9f),
                    Glide34("service_yard",2.36f,new Vector3(171.3f,16.9f,-61.2f),new Vector3(172.9f,14.3f,-47.2f),new Vector3(197.8f,1.4f,-53.9f),new Vector3(197.4f,1.2f,-54.4f),39.7f,39.7f),
                    Home34(2.356f,true) }
                : new[] {
                    Glide34("count_the_bridges",4.01f,new Vector3(110.6f,22f,-168f),new Vector3(131.6f,48.2f,-165.4f),new Vector3(143.1f,0f,-154.7f),new Vector3(153.4f,0f,-152.4f),47.3f,47.3f),
                    Glide34("where_is_the_deck",1.76f,new Vector3(105.9f,12.3f,-229.1f),new Vector3(122f,11.5f,-228.6f),new Vector3(115.8f,0f,-215.9f),new Vector3(117.1f,-1f,-213.3f),39.7f,39.7f),
                    Glide34("reboot_road",2.88f,new Vector3(83.1f,18.3f,-202f),new Vector3(84.1f,16.3f,-214.3f),new Vector3(103.3f,2f,-210.1f),new Vector3(104.5f,1.3f,-208.4f),48.4f,48.4f),
                    Glide34("the_last_fort",1.68f,new Vector3(188.1f,44f,-79.9f),new Vector3(203.1f,36.8f,-83.3f),new Vector3(210f,5.1f,-43.7f),new Vector3(212f,5.9f,-44.9f),36.6f,36.6f),
                    Home34(2.06f,false) };
            return new ZodShotList {level=blue ? "L20B" : "L20",open=.65f,lastMin=2f,maxTotal=21f,shots=shots};
        }
    }
}

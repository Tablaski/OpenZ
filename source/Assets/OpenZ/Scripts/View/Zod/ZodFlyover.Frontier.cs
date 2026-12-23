// OpenZ (GPL-3.0). Approaches to the seven new fronts, in world metres.
// These are separate from the looping level-selection films and album.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodShotList
    {
        readonly struct FrontierFrame
        {
            public readonly Vector3 look, camera;
            public readonly float fov;
            readonly float yaw, pitch, distance;
            internal FrontierFrame(float x, float south, float d, float elevation, float heading, float lens)
            {
                look=new Vector3(x,1.8f,-south);
                camera=look-Quaternion.Euler(elevation,heading,0)*Vector3.forward*d;
                fov=lens; yaw=heading; pitch=elevation; distance=d;
            }
            public FrontierFrame Bank(float angle,float push)
            {
                return new FrontierFrame(look.x,-look.z,distance+push,pitch+2,yaw+angle,fov+1);
            }
        }

        static ZodCineShotDef FrontierGlide(string name,float seconds,FrontierFrame a,FrontierFrame b)
        {
            return Glide34(name,seconds,a.camera,b.camera,a.look,b.look,a.fov,b.fov,8);
        }

        static ZodShotList FrontierBriefing(string level, bool blue)
        {
            FrontierFrame own,enemy,start,finish;
            string label;
            switch(level)
            {
                case "L09":
                    own=new FrontierFrame(88f,30f,96f,42f,10f,40f); enemy=new FrontierFrame(89f,164f,94f,45f,-11f,40f);
                    label="ice_causeway";
                    start=blue ? new FrontierFrame(73f,48f,90f,41f,38f,41f) : new FrontierFrame(103f,120f,105f,38f,25f,42f);
                    finish=blue ? new FrontierFrame(65f,61f,83f,37f,56f,41f) : new FrontierFrame(94f,105f,90f,42f,12f,43f);
                    break;
                case "L11":
                    own=new FrontierFrame(54f,41f,97f,28f,-14f,44f); enemy=new FrontierFrame(108f,155f,94f,41f,-3f,40f);
                    label="weather_station";
                    start=blue ? new FrontierFrame(54f,46f,87f,29f,203f,44f) : new FrontierFrame(127f,125f,94f,38f,-24f,42f);
                    finish=blue ? new FrontierFrame(61f,64f,92f,39f,180f,42f) : new FrontierFrame(130f,104f,86f,32f,-4f,43f);
                    break;
                case "L12":
                    own=new FrontierFrame(91f,35f,101f,43f,9f,40f); enemy=new FrontierFrame(86f,211f,97f,45f,-9f,40f);
                    label="hot_springs";
                    start=blue ? new FrontierFrame(82f,61f,102f,39f,34f,41f) : new FrontierFrame(44f,138f,97f,36f,-48f,42f);
                    finish=blue ? new FrontierFrame(74f,71f,87f,34f,11f,42f) : new FrontierFrame(57f,122f,84f,33f,-29f,41f);
                    break;
                case "L13":
                    own=new FrontierFrame(140f,41f,93f,42f,9f,40f); enemy=new FrontierFrame(151f,194f,88f,44f,12f,40f);
                    label="jungle_crossing";
                    start=blue ? new FrontierFrame(35f,70f,95f,34f,-27f,43f) : new FrontierFrame(116f,136f,99f,34f,37f,42f);
                    finish=blue ? new FrontierFrame(45f,90f,87f,41f,-5f,42f) : new FrontierFrame(132f,117f,84f,39f,19f,42f);
                    break;
                case "L14":
                    own=new FrontierFrame(122f,35f,99f,39f,11f,41f); enemy=new FrontierFrame(63f,214f,106f,40f,-9f,42f);
                    label="bridge_works";
                    start=blue ? new FrontierFrame(139f,69f,101f,32f,204f,41f) : new FrontierFrame(66f,160f,91f,37f,-15f,43f);
                    finish=blue ? new FrontierFrame(139f,83f,89f,37f,184f,42f) : new FrontierFrame(55f,143f,84f,42f,-5f,42f);
                    break;
                case "L15":
                    own=new FrontierFrame(125.25f,61.17f,124f,29f,-11f,45f); enemy=new FrontierFrame(125f,115f,102f,25f,14f,43f);
                    label="sunken_causeway";
                    start=blue ? new FrontierFrame(196f,62f,99f,35f,-42f,43f) : new FrontierFrame(136f,124f,101f,35f,43f,43f);
                    finish=blue ? new FrontierFrame(183f,85f,91f,38f,-21f,42f) : new FrontierFrame(128f,105f,89f,39f,24f,42f);
                    break;
                case "L19":
                    own=new FrontierFrame(205.59f,35.47f,111f,26f,-15f,43f); enemy=new FrontierFrame(44f,192f,123f,24f,145f,44f);
                    label="harbour";
                    start=blue ? new FrontierFrame(193f,59f,114f,31f,217f,44f) : new FrontierFrame(51f,176f,105f,31f,42f,42f);
                    finish=blue ? new FrontierFrame(175f,65f,91f,37f,196f,42f) : new FrontierFrame(47f,158f,92f,35f,18f,42f);
                    break;
                default: throw new System.ArgumentOutOfRangeException(nameof(level),level,"No campaign camera track");
            }

            var sweep=FrontierGlide(blue?"the_world":label,blue?4.7f:5.2f,start,finish);
            if(!blue)
                return new ZodShotList {level=level,open=1.05f,lastMin=2.2f,maxTotal=17.4f,
                    shots=new[]{sweep, Home34(2.85f,false)}};

                                                                         
                                                                          
            var dawn=FrontierGlide("blue_base_dawn",3.2f,own.Bank(-6,8),own);
            sweep.cutWord="same";sweep.cutAt=1;sweep.cutCue=2;
            var target=FrontierGlide("red_fort",4.2f,enemy.Bank(9,11),enemy);
            target.dip=.30f;target.whoosh=true;target.cutWord="where";target.cutCue=4;
            var release=BlueHomeShot();
            release.distA=93;release.fovA=35;release.pitchA=48;
            return new ZodShotList {level=level+"B",open=BlueOpen,lastMin=BlueLastMin,maxTotal=BlueMaxTotal,
                shots=new[]{dawn,sweep,target,release}};
        }
    }
}

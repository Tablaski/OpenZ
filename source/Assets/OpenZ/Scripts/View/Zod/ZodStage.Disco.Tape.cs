// OpenZ, GPL-3.0
using UnityEngine;

namespace OpenZ
{
    public sealed partial class ZodStage
    {
        static readonly Vector3 TapeMark = new Vector3(.041f,.835f,.626f);
        static readonly Vector3 PlayMark = new Vector3(.083f,.341f,-.008f);
        Transform playDisco,vumeterDisco;
        readonly Transform[] tapeSpools = new Transform[2];

        void TapeMachine()
        {
            var head=DiscoNode(discoSet,"Cassette deck");
            head.localPosition=TapeMark;
            var parts=new DiscoMesh(this);
            parts.Block(discoRust,0,-.416f,0,.92f,.827f,.634f,.04f);
            parts.Block(discoTrim,0,-.022f,0,.964f,.039f,.654f,.01f);
            parts.Block(discoInk,0,-.096f,0,.936f,.034f,.649f,.01f);
            parts.Block(discoInk,0,-.754f,0,.936f,.044f,.649f,.01f);
            foreach(float sign in new []{-1f,1f})
            {
                parts.Block(discoIron,.392f*sign,-.427f,.319f,.082f,.61f,.014f,.02f);
                parts.Block(discoInk,.347f*sign,-.09f,.33f,.068f,.152f,.033f,.01f);
                parts.Block(discoAlloy,.347f*sign,-.09f,.354f,.052f,.095f,.018f,.006f);
                parts.Block(discoInk,.322f*sign,.011f,0,.109f,.023f,.206f,.004f);
            }
            parts.Block(discoIron,0f,.16f,0f,.849f,.279f,.255f,.044f);
            parts.Block(discoTrim,0f,.163f,.114f,.82f,.241f,.036f,.03f);
            parts.Block(discoRubber,0,.17f,.128f,.401f,.238f,.027f,.009f);
            parts.Block(discoAlloy,0,.175f,.144f,.384f,.213f,.011f,.006f);
            parts.Block(discoInk,0,.141f,.152f,.262f,.126f,.015f,.009f);
            parts.Block(discoGold,0,.101f,.161f,.234f,.018f,.005f);
            parts.Block(discoTrim,0,.114f,.162f,.235f,.006f,.005f);
            parts.Block(discoInk,0,.144f,.163f,.109f,.025f,.006f);
            parts.Block(discoRubber,.063f,.241f,.153f,.223f,.068f,.012f,.008f);
            parts.Block(discoScale,.063f,.241f,.162f,.205f,.054f,.006f,.003f);
            for(int i=0;i<18;i++)
            {
                float y=i%3==0?.019f:.011f;
                parts.Block(discoLabel,-.029f+i*.0107f,.262f-y*.5f,.166f,.002f,y,.002f);
            }
            parts.Block(discoGold,.029f,.236f,.167f,.004f,.041f,.002f);
            for(int i=0;i<3;i++) parts.Block(discoInk,-.062f-.012f*i,.233f,.156f,.007f,.049f,.012f,.001f);
            parts.Dial(discoInk,-.143f,.236f,.151f,.037f,.031f);
            parts.Dial(discoAlloy,-.143f,.236f,.180f,.026f,.009f);
            parts.Block(discoInk,-.143f,.253f,.189f,.004f,.017f,.002f);

            for(int i=0;i<2;i++)
            {
                float x=i==0?.291f:-.291f;
                var origin=new Vector3(x,.159f,.133f);
                parts.Dial(discoInk,x,.159f,.118f,.111f,.016f,28);
                parts.Ring(discoAlloy,origin,.082f,.003f,.093f,.021f);
                parts.Ring(discoTrim,origin,.093f,.021f,.103f,.019f);
                parts.Ring(discoAlloy,origin,.103f,.019f,.108f,.002f);
                for(int k=-5;k<=5;k++)
                {
                    float xx=Mathf.Sqrt(.086f*.086f-.000225f*k*k);
                    parts.Block(discoIron,x,.159f+k*.015f,.142f,2f*xx,.006f,.004f);
                    parts.Block(discoRubber,x+k*.015f,.159f,.141f,.005f,2f*xx,.003f);
                }
                float ax=i==0?.077f:-.077f;
                parts.Dial(discoRubber,ax,.152f,.160f,.035f,.009f);
                var wheel=new DiscoMesh(this);
                wheel.Dial(discoLabel,0,0,0,.025f,.003f);
                wheel.Dial(discoInk,0,0,.003f,.014f,.003f);
                for(int k=0;k<3;k++)
                {
                    wheel.rotation=Quaternion.Euler(0,0,k*120);
                    wheel.Block(discoLabel,0,.012f,.007f,.007f,.014f,.002f);
                }
                tapeSpools[i]=wheel.Finish(head,"Tape spindle");
                tapeSpools[i].localPosition=new Vector3(ax,.152f,.169f);

                for(int k=0;k<4;k++)
                    parts.Dial(discoInk,x+(k%2==0?1:-1)*.083f,.159f+(k<2?1:-1)*.088f,.131f,.005f,.005f,8);
            }
            parts.Block(discoRubber,0f,.295f,-.008f,.477f,.032f,.181f,.012f);
            for(int i=0;i<5;i++)
            {
                float x=(i-2)*.083f;
                if(i==3)continue;
                parts.Block(discoInk,x,.322f,-.008f,.075f,.036f,.117f,.006f);
                parts.Block(discoAlloy,x,.341f,-.008f,.069f,.003f,.102f,.001f);
                parts.Block(i==4?discoRust:discoInk,x,.344f,-.007f,.017f,.002f,i==0?.032f:.021f);
                if (i==0 || i==2)parts.Block(discoInk,x+.021f,.344f,-.007f,.008f,.002f,.021f);
            }
            for(int i=-1;i<=1;i+=2)
            {
                parts.Block(discoAlloy,i*.385f,.279f,-.039f,.026f,.046f,.158f,.005f);
                for(int j=0;j<7;j++)
                    parts.Block(discoRubber,i*(.252f+.017f*j),.299f,-.011f,.008f,.005f,.117f);
            }
            parts.Finish(head,"Road case · radio and tape transport");

            var play=new DiscoMesh(this);
            play.Block(discoRubber,0f,0,0,.076f,.048f,.126f,.009f);
            play.Block(discoGold,0f,.018f,0,.077f,.016f,.123f,.004f);
            play.Wedge(discoInk,new Vector3(.021f,.027f,-.034f),
                new Vector3(-.025f,.027f,.001f),new Vector3(.021f,.027f,.034f));
            playDisco=play.Finish(head,"Play");
            playDisco.localPosition=PlayMark;
            var led=new DiscoMesh(this);
            led.Block(discoLamp,-.197f,.315f,.068f,.025f,.009f,.013f);
            led.Block(discoLamp,.151f,.23f,.166f,.014f,.013f,.003f);
            vumeterDisco=led.Finish(head,"Play signal");
            vumeterDisco.gameObject.SetActive(false);

        }
    }
}

using OpenZ.Sim;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OpenZ
{
                                                                                 
    internal sealed class OzHabitat
    {
        public Vector3[][] ParrotRoutes=JungleFaunaData.ParrotRoutes;
        public float[] ParrotAlt=JungleFaunaData.ParrotAlt;
        public Vector2[] GroundSpots=JungleFaunaData.GroundSpots;
        public Vector2[] TreeSpots=JungleFaunaData.TreeSpots;
        public Vector2Int[] TreeSpotTiles=JungleFaunaData.TreeSpotTiles;
        public Vector3[][] TreeSeats=JungleFaunaData.TreeSeats;
        public int[] GroupSize=JungleFaunaData.GroupSize;
        public Vector2[] TroopTrees=JungleFaunaData.TroopTrees;
        public Vector2Int[] TroopTiles=JungleFaunaData.TroopTiles;
        public Vector3[][] TroopSeats=JungleFaunaData.TroopSeats;
        public Vector2[][][] TroopWays=JungleFaunaData.TroopWays;
        public Vector2[] Dens=JungleFaunaData.Dens;
        public Vector2[][] DenWalks=JungleFaunaData.DenWalks;
        public Vector2[] DenSwims=JungleFaunaData.DenSwims;
        internal OzHabitat(){}
        internal OzHabitat(int id,int size)
        {
            switch(id)
            {
                case 13:
                    GroundSpots=new[]{new Vector2(29,-109),new Vector2(127,-19),new Vector2(103,-217),new Vector2(63,-31),new Vector2(149,-169),new Vector2(99,-113),new Vector2(67,-169),new Vector2(155,-109),new Vector2(21,-223),new Vector2(17,-33),new Vector2(167,-45)};
                    Dens=new[]{new Vector2(193,-65),new Vector2(189,-3),new Vector2(79,-127),new Vector2(163,-151),new Vector2(193,-153),new Vector2(195,-123),new Vector2(73,-205)};
                    DenWalks=new[]{new[]{new Vector2(193,-65),new Vector2(193,-67),new Vector2(193,-69),new Vector2(193,-71),new Vector2(193,-73)},new[]{new Vector2(189,-3),new Vector2(189,-5),new Vector2(189,-7),new Vector2(189,-9),new Vector2(189,-11)},new[]{new Vector2(79,-127),new Vector2(79,-125),new Vector2(79,-123),new Vector2(79,-121),new Vector2(79,-119)},new[]{new Vector2(163,-151),new Vector2(163,-149),new Vector2(163,-147),new Vector2(163,-145),new Vector2(163,-143)},new[]{new Vector2(193,-153),new Vector2(193,-151),new Vector2(193,-149),new Vector2(193,-147),new Vector2(193,-145)},new[]{new Vector2(195,-123),new Vector2(193,-123),new Vector2(191,-123),new Vector2(189,-123)},new[]{new Vector2(73,-205),new Vector2(73,-203),new Vector2(73,-201),new Vector2(73,-199),new Vector2(73,-197)}};
                    DenSwims=new[]{new Vector2(float.NaN,0),new Vector2(181,-3),new Vector2(87,-127),new Vector2(float.NaN,0),new Vector2(float.NaN,0),new Vector2(float.NaN,0),new Vector2(float.NaN,0)};
                    TroopWays=new[]{new[]{new[]{new Vector2(121,-169),new Vector2(123,-169),new Vector2(125,-169),new Vector2(127,-169),new Vector2(129,-169),new Vector2(131,-169),new Vector2(133,-169)},new[]{new Vector2(121,-171),new Vector2(123,-173),new Vector2(125,-175)},new[]{new Vector2(117,-171),new Vector2(115,-173),new Vector2(113,-175)}},new[]{new[]{new Vector2(55,-169),new Vector2(57,-169),new Vector2(59,-169),new Vector2(61,-169),new Vector2(63,-169),new Vector2(65,-169),new Vector2(67,-169)},new[]{new Vector2(51,-169),new Vector2(49,-169),new Vector2(47,-169),new Vector2(45,-169),new Vector2(43,-169)},new[]{new Vector2(55,-171),new Vector2(57,-173),new Vector2(59,-175)}},new[]{new[]{new Vector2(177,-203),new Vector2(175,-205),new Vector2(173,-207),new Vector2(171,-209)},new[]{new Vector2(179,-203),new Vector2(179,-205),new Vector2(179,-207),new Vector2(179,-209),new Vector2(179,-211)},new[]{new Vector2(181,-199),new Vector2(183,-197),new Vector2(185,-195)}},new[]{new[]{new Vector2(19,-21),new Vector2(19,-23),new Vector2(19,-25),new Vector2(19,-27),new Vector2(19,-29),new Vector2(19,-31),new Vector2(19,-33)},new[]{new Vector2(21,-17),new Vector2(23,-15),new Vector2(25,-13),new Vector2(27,-11)},new[]{new Vector2(21,-19),new Vector2(23,-19),new Vector2(25,-19),new Vector2(27,-19),new Vector2(29,-19)}},new[]{new[]{new Vector2(135,-225),new Vector2(137,-227),new Vector2(139,-229),new Vector2(141,-231)},new[]{new Vector2(135,-223),new Vector2(137,-223),new Vector2(139,-223),new Vector2(141,-223)},new[]{new Vector2(133,-225),new Vector2(133,-227),new Vector2(133,-229),new Vector2(133,-231)}}};
                    ParrotRoutes=new[]{new[]{new Vector3(143,-34,10),new Vector3(88,-106,18),new Vector3(61,-67,14),new Vector3(37,-149,16),new Vector3(112,-202,11)},new[]{new Vector3(33,-190,15),new Vector3(92,-142,12),new Vector3(147,-173,18),new Vector3(172,-125,14),new Vector3(82,-67,16)},new[]{new Vector3(116,-122,16),new Vector3(53,-151,18),new Vector3(106,-218,12),new Vector3(145,-137,19),new Vector3(33,-53,14)}};
                    break;
                case 14:
                    GroundSpots=new[]{new Vector2(103,-117),new Vector2(95,-229),new Vector2(111,-15),new Vector2(49,-71),new Vector2(63,-171),new Vector2(175,-53),new Vector2(185,-213),new Vector2(33,-15),new Vector2(5,-243),new Vector2(123,-167),new Vector2(47,-221)};
                    Dens=new[]{new Vector2(163,-89),new Vector2(107,-83),new Vector2(175,-73),new Vector2(125,-63),new Vector2(145,-177),new Vector2(53,-101),new Vector2(29,-187)};
                    DenWalks=new[]{new[]{new Vector2(163,-89),new Vector2(161,-89),new Vector2(159,-89),new Vector2(157,-89)},new[]{new Vector2(107,-83),new Vector2(107,-85),new Vector2(107,-87),new Vector2(107,-89),new Vector2(107,-91)},new[]{new Vector2(175,-73),new Vector2(175,-75),new Vector2(175,-77),new Vector2(175,-79),new Vector2(175,-81)},new[]{new Vector2(125,-63),new Vector2(123,-61),new Vector2(121,-59),new Vector2(119,-57)},new[]{new Vector2(145,-177),new Vector2(147,-177),new Vector2(149,-177),new Vector2(151,-177)},new[]{new Vector2(53,-101),new Vector2(53,-103),new Vector2(53,-105),new Vector2(53,-107),new Vector2(53,-109),new Vector2(53,-111),new Vector2(53,-113),new Vector2(53,-115)},new[]{new Vector2(29,-187),new Vector2(27,-187),new Vector2(25,-187),new Vector2(23,-187),new Vector2(21,-187)}};
                    DenSwims=new[]{new Vector2(173,-89),new Vector2(float.NaN,0),new Vector2(float.NaN,0),new Vector2(float.NaN,0),new Vector2(145,-189),new Vector2(float.NaN,0),new Vector2(29,-177)};
                    TroopWays=new[]{new[]{new[]{new Vector2(105,-195),new Vector2(103,-193),new Vector2(101,-191),new Vector2(99,-189)},new[]{new Vector2(107,-195),new Vector2(107,-193),new Vector2(107,-191),new Vector2(107,-189),new Vector2(107,-187)},new[]{new Vector2(109,-199),new Vector2(111,-201),new Vector2(113,-203)}},new[]{new[]{new Vector2(59,-169),new Vector2(61,-169),new Vector2(63,-169),new Vector2(65,-169),new Vector2(67,-169),new Vector2(69,-169),new Vector2(71,-169)},new[]{new Vector2(59,-171),new Vector2(61,-173),new Vector2(63,-175),new Vector2(65,-177)},new[]{new Vector2(57,-171),new Vector2(57,-173),new Vector2(57,-175),new Vector2(57,-177),new Vector2(57,-179)}},new[]{new[]{new Vector2(145,-231),new Vector2(147,-229),new Vector2(149,-227),new Vector2(151,-225),new Vector2(153,-223)},new[]{new Vector2(143,-231),new Vector2(143,-229),new Vector2(143,-227),new Vector2(143,-225),new Vector2(143,-223),new Vector2(143,-221),new Vector2(143,-219)},new[]{new Vector2(141,-235),new Vector2(139,-237),new Vector2(137,-239)}},new[]{new[]{new Vector2(33,-109),new Vector2(35,-109),new Vector2(37,-109),new Vector2(39,-109),new Vector2(41,-109),new Vector2(43,-109)},new[]{new Vector2(29,-109),new Vector2(27,-109),new Vector2(25,-109),new Vector2(23,-109),new Vector2(21,-109)},new[]{new Vector2(31,-107),new Vector2(31,-105),new Vector2(31,-103)}},new[]{new[]{new Vector2(167,-23),new Vector2(169,-23),new Vector2(171,-23),new Vector2(173,-23)}}};
                    ParrotRoutes=new[]{new[]{new Vector3(146,-35,10),new Vector3(90,-109,18),new Vector3(62,-69,14),new Vector3(38,-154,16),new Vector3(114,-208,11)},new[]{new Vector3(34,-196,15),new Vector3(94,-146,12),new Vector3(150,-179,18),new Vector3(176,-129,14),new Vector3(84,-69,16)},new[]{new Vector3(118,-126,16),new Vector3(54,-156,18),new Vector3(108,-226,12),new Vector3(148,-141,19),new Vector3(34,-55,14)}};
                    break;
                case 15:
                    GroundSpots=new[]{new Vector2(85,-57),new Vector2(197,-175),new Vector2(33,-145),new Vector2(237,-85),new Vector2(139,-173),new Vector2(29,-65),new Vector2(155,-17),new Vector2(153,-77),new Vector2(221,-19),new Vector2(87,-163),new Vector2(205,-125)};
                    Dens=new[]{new Vector2(171,-131),new Vector2(241,-47),new Vector2(85,-199),new Vector2(217,-101),new Vector2(121,-17),new Vector2(161,-155),new Vector2(113,-95)};
                    DenWalks=new[]{new[]{new Vector2(171,-131),new Vector2(169,-131),new Vector2(167,-131),new Vector2(165,-131),new Vector2(163,-131)},new[]{new Vector2(241,-47),new Vector2(241,-49),new Vector2(241,-51),new Vector2(241,-53),new Vector2(241,-55)},new[]{new Vector2(85,-199),new Vector2(85,-201),new Vector2(85,-203),new Vector2(85,-205)},new[]{new Vector2(217,-101),new Vector2(219,-101),new Vector2(221,-101),new Vector2(223,-101),new Vector2(225,-101)},new[]{new Vector2(121,-17),new Vector2(123,-17),new Vector2(125,-17),new Vector2(127,-17),new Vector2(129,-17)},new[]{new Vector2(161,-155),new Vector2(163,-155),new Vector2(165,-155),new Vector2(167,-155),new Vector2(169,-155)},new[]{new Vector2(113,-95),new Vector2(115,-95),new Vector2(117,-95),new Vector2(119,-95),new Vector2(121,-95)}};
                    DenSwims=new[]{new Vector2(171,-143),new Vector2(float.NaN,0),new Vector2(float.NaN,0),new Vector2(float.NaN,0),new Vector2(float.NaN,0),new Vector2(161,-171),new Vector2(113,-105)};
                    TroopWays=new[]{new[]{new[]{new Vector2(131,-39),new Vector2(133,-41),new Vector2(135,-43),new Vector2(137,-45),new Vector2(139,-47)},new[]{new Vector2(127,-35),new Vector2(125,-33),new Vector2(123,-31),new Vector2(121,-29)},new[]{new Vector2(129,-39),new Vector2(129,-41),new Vector2(129,-43),new Vector2(129,-45),new Vector2(129,-47)}},new[]{new[]{new Vector2(191,-175),new Vector2(193,-173),new Vector2(195,-171),new Vector2(197,-169),new Vector2(199,-167)},new[]{new Vector2(191,-177),new Vector2(193,-177),new Vector2(195,-177),new Vector2(197,-177),new Vector2(199,-177),new Vector2(201,-177),new Vector2(203,-177)},new[]{new Vector2(191,-179),new Vector2(193,-181),new Vector2(195,-183)}},new[]{new[]{new Vector2(135,-175),new Vector2(137,-173),new Vector2(139,-171),new Vector2(141,-169),new Vector2(143,-167)},new[]{new Vector2(135,-177),new Vector2(137,-177),new Vector2(139,-177),new Vector2(141,-177),new Vector2(143,-177)},new[]{new Vector2(133,-175),new Vector2(133,-173),new Vector2(133,-171),new Vector2(133,-169)}},new[]{new[]{new Vector2(209,-157),new Vector2(207,-155),new Vector2(205,-153)},new[]{new Vector2(213,-157),new Vector2(215,-155),new Vector2(217,-153)},new[]{new Vector2(213,-159),new Vector2(215,-159),new Vector2(217,-159)}},new[]{new[]{new Vector2(157,-175),new Vector2(157,-173),new Vector2(157,-171),new Vector2(157,-169),new Vector2(157,-167),new Vector2(157,-165)},new[]{new Vector2(159,-177),new Vector2(161,-177),new Vector2(163,-177),new Vector2(165,-177),new Vector2(167,-177)},new[]{new Vector2(155,-177),new Vector2(153,-177),new Vector2(151,-177),new Vector2(149,-177)}}};
                    ParrotRoutes=new[]{new[]{new Vector3(187,-29,10),new Vector3(115,-92,18),new Vector3(79,-58,14),new Vector3(49,-129,16),new Vector3(146,-175,11)},new[]{new Vector3(44,-164,15),new Vector3(120,-123,12),new Vector3(192,-150,18),new Vector3(225,-108,14),new Vector3(108,-58,16)},new[]{new Vector3(151,-106,16),new Vector3(69,-131,18),new Vector3(138,-189,12),new Vector3(189,-119,19),new Vector3(44,-46,14)}};
                    break;
                default:throw new System.ArgumentException(nameof(id));
            }
            int m=TroopWays.Length,n=size-m;
            GroupSize=new[]{4,3,5,4,3,3,3,4,3,3};
            TreeSpots=new Vector2[n]; TreeSpotTiles=new Vector2Int[n]; TreeSeats=new Vector3[n][];
            TroopTrees=new Vector2[m]; TroopTiles=new Vector2Int[m]; TroopSeats=new Vector3[m][];
        }
    }

    public sealed partial class OzFrontier
    {
        internal OzHabitat Wildlife {get; private set;}
        bool PerchSite(int x,int y)
        {
            var set=ZTreeTilesData.For(map.file);
            if(set!=null)for(int i=0;i<set.Tiles.Length;i+=2)
                if(set.Tiles[i]==x && set.Tiles[i+1]==y)return true;
            return false;
        }
        void Rookery(Batch growth)
        {
            var set=ZTreeTilesData.For(map.file);
            Wildlife=new OzHabitat(id,set.Uids.Length);
            uint before=seed;
            Seed(139);
            AutumnRoot=new GameObject("Gallery forest"){hideFlags=HideFlags.DontSave}.transform;
            AutumnRoot.SetParent(scenery.transform,false);
            var cell=new GameObject("T_Alluvial"){hideFlags=HideFlags.DontSave}.transform;
            cell.SetParent(AutumnRoot,false);
            int troops=Wildlife.TroopWays.Length;
            for(int i=0;i<set.Uids.Length;i++)
            {
                bool ape=i<troops;
                int x=set.Tiles[2*i],y=set.Tiles[2*i+1];
                var foot=At(2*x+1,-2*y-1,.084f);
                var tile=new Vector2Int(x,y);
                var pos=new Vector2(foot.x,foot.z);
                var crown=new Batch();
                var seats=Fork(crown,foot,ape,ape?3:4);
                if(ape)
                {
                    Wildlife.TroopTrees[i]=pos;
                    Wildlife.TroopTiles[i]=tile;
                    Wildlife.TroopSeats[i]=seats;
                    foreach(var path in Wildlife.TroopWays[i])
                    {
                        // Hide the end of the escape at an actual stand of ferns.
                        var last=path[path.Length-1];
                        var q=At(last.x,last.y,.085f);
                        if(!Drive(q.x,q.z,.54f))
                        {
                            Model("fern",q,1.81f,R(-180,180),false);
                            Model("bush",q+Axis(R()*tau)*.62f,1.66f,R(-180,180),false);
                        }
                    }
                }
                else
                {
                    int z=i-troops;
                    Wildlife.TreeSpots[z]=pos;
                    Wildlife.TreeSpotTiles[z]=tile;
                    Wildlife.TreeSeats[z]=seats;
                }
                var draw=Flush(crown,set.Uids[i],leaf,true,true,cell);
                draw.transform.position=foot;
                GroundShade(foot,1.58f,.37f);
                for(int j=0;j<7;j++)
                {
                    var q=foot+Axis(R()*tau)*R(.62f,1.31f);
                    if(!Dry(q.x,q.z,.32f))continue;
                    q=At(q.x,q.z,.05f);
                    Spray(growth,q,R(.32f,.74f),8,C(0x77943f),C(0x21391c));
                }
            }
            foreach(var den in Wildlife.Dens)
            {
                var p=At(den.x,den.y,.083f);
                Model("tuft",p,1.34f,R(-180,180),false);
                Spray(growth,p,.52f,10,C(0x88aa59),C(0x1e3324));
            }
            seed=before;
        }
        Vector3[] Fork(Batch b,Vector3 foot,bool troop,int n)
        {
            var bark=C(0x5f4225);
            var light=C(0x967447);
            var olive=C(id==14?0x7d9e3b:id==15?0x479859:0x84b344);
            var dark=C(0x153730);
            void Limb(Vector3 a,Vector3 tip,float r0,float r1,int sides)
            {
                var dir=(tip-a).normalized;
                a-=dir*(r0*.58f); tip+=dir*(r1*.51f);
                var side=Vector3.Cross(dir,Abs(dir.y)>.91f?Vector3.right:Vector3.up).normalized;
                var up=Vector3.Cross(side,dir);
                int start=b.v.Count;
                for(int j=0;j<sides;j++)
                {
                    float t=j*tau/sides;
                    var nn=Cos(t)*side+Sin(t)*up;
                    var tint=Color.Lerp(bark,light,Clamp01(.34f+.37f*nn.y+R(-.19f,.15f)));
                    b.Push(a+nn*r0,nn,Tint(tint,.71f),Vector2.zero);
                    b.Push(tip+nn*r1,nn,tint,Vector2.up);
                }
                for(int j=0;j<sides;j++)
                {
                    int u=start+j*2,v=start+((j+1)%sides)*2;
                    b.QuadIds(u,u+1,v+1,v);
                    if(j>=1 && j+1<sides)
                    {
                        b.indices.Add(start); b.indices.Add(u); b.indices.Add(v);
                        b.indices.Add(start+1); b.indices.Add(v+1); b.indices.Add(u+1);
                    }
                }
            }
            float h=R(troop?3.15f:2.55f,troop?4.47f:3.72f);
            float theta=R()*tau;
            var lower=Axis(theta)*.247f+Up(h*.47f);
            var fork=Axis(theta-.61f)*.24f+Up(h*.79f);
            var head=fork+Up(h*.42f)+Axis(theta+2.68f)*.66f;
            // One continuous sleeve. Changing the side count and basis at
            // the two exposed elbows left open arcs when the tree fell.
            var toe=-Up(.18f);
            var toward=Axis(theta);
            int startOfBole=b.v.Count;
            float offset=R(-.19f,.15f);
            void Ring(Vector3 center,Vector3 along,float radius,int row)
            {
                var dir=along.normalized;
                var side=Vector3.Cross(dir,toward).normalized;
                var front=Vector3.Cross(side,dir);
                int start=b.v.Count;
                for(int j=0;j<8;j++)
                {
                    float t=j*tau/8;
                    var nn=Cos(t)*side+Sin(t)*front;
                    float grain=row==0 ? offset*.44f+.09f*Sin(t*3) : R(-.19f,.15f);
                    var tint=Color.Lerp(bark,light,Clamp01(.34f+.37f*nn.y+grain));
                    b.Push(center+nn*radius*(1+.035f*Sin(3*t)),nn,Tint(tint,.71f+.097f*row),new Vector2(0,row/3f));
                    if(row>0)
                    {
                        int k=start+j,m=start+((j+1)%8);
                        b.QuadIds(k-8,k,m,m-8);
                    }
                }
            }
            Ring(toe,lower-toe,.312f,0);
            Ring(lower,fork-toe,.215f,1);
            Ring(fork,head-lower,.188f,2);
            Ring(head,head-fork,.072f,3);
            int endOfBole=startOfBole+24;
            for(int j=1;j<7;j++)
            {
                b.indices.Add(endOfBole); b.indices.Add(endOfBole+j+1); b.indices.Add(endOfBole+j);
                b.indices.Add(startOfBole); b.indices.Add(startOfBole+j); b.indices.Add(startOfBole+j+1);
            }
            for(int j=0;j<8;j++)
            {
                var d=Axis(j*tau/8+R(0,.27f));
                var q=d*R(.31f,.68f)+Up(.142f);
                Limb(lower*.53f,q,.122f,.092f,5);
                Limb(q,q+d*R(.32f,.69f)-Up(.25f),.096f,.017f,5);
            }
            var seats=new Vector3[n];
            for(int j=0;j<n;j++)
            {
                var d=Axis(theta+j*tau/n+.12f);
                var tip=d*R(1.11f,1.45f)+Up(h*R(.916f,1.07f));
                var first=tip-.26f*d;
                var end=tip+.365f*d;
                float r=troop?.102f:.079f;
                Limb(fork,first,.135f,r,7);
                Limb(first,end,r,r,8);
                seats[j]=foot+tip+Up(r*.966f);
                Limb(end,end+d*.364f+Up(.34f),r,.019f,6);
                if(j%2==0)
                {
                    var vine=first;
                    for(int k=0;k<6;k++)
                    {
                        var v=vine+Axis(theta+k*.92f)*.075f-Up(.26f);
                        Limb(vine,v,.022f,.018f,4);vine=v;
                        if(k%2==1)b.Tri(v,v+d*.05f+Up(.04f),v+d*.122f-Up(.14f),olive);
                    }
                }
            }
            // The fan grows away from the animal seats, leaving the foreground open.
            for(int k=0;k<19;k++)
            {
                float angle=theta+k*2.39996f;
                var d=Axis(angle);
                var s=Vector3.Cross(d,Vector3.up);
                float span=R(.91f,1.92f);
                float pitch=R(.37f,1.04f);
                var from=head+Up(R(-.32f,.12f));
                var tint=Tint(olive,R(.59f,1.29f));
                var old=from;
                for(int part=1;part<=11;part++)
                {
                    float t=part/11f;
                    var q=from+span*t*d+Up(pitch*t-1.14f*t*t+.343f*Sin(t*PI));
                    float breadth=.353f*Sin(PI*t)*R(.779f,1.22f);
                    var edge=q+s*breadth+d*.089f-Up(.083f);
                    var edge2=q-s*breadth+d*.089f-Up(.083f);
                    var mid=Color.Lerp(dark,tint,t*.86f+.12f);
                    b.Tri(old,edge,q,mid,tint,mid);
                    b.Tri(q,edge2,old,mid,tint,mid);
                    b.Tri(q,edge,old,dark,mid,dark);
                    b.Tri(old,edge2,q,dark,mid,dark);
                    old=q;
                }
            }
            return seats;
        }
    }
}

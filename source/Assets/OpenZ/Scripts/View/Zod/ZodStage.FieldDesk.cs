// OpenZ (GPL-3.0). Command table and camera cuts for Red's two short desert orders.
using UnityEngine;
namespace OpenZ
{
    public sealed partial class ZodStage
    {
        void BuildFieldDesk()
        {
            orderSet = new GameObject("Desert field command") { layer = Layer }.transform;
            orderSet.SetParent(transform, false);
            var steel = Lit(new Color32(55, 62, 60, 255), .51f, .72f);
            var olive = Lit(new Color32(77, 80, 55, 255), .34f, .36f);
            var seam = Lit(new Color32(19, 24, 21, 255), .48f, .26f);
            var brass = Lit(new Color32(137, 108, 65, 255), .55f, .63f);
            var amber = Glow(new Color32(133, 57, 8, 255), new Color(1f, .37f, .064f), 1.85f);
            var pilot = Glow(new Color32(14, 73, 73, 255), new Color(.26f, .86f, .74f), 1.3f);
            Transform group = orderSet;
            Transform Keep(Transform part) { part.SetParent(group, false); return part; }
            Transform Plate(string name, Vector3 pos, Vector3 size, Material mat)
                => Keep(Box(name, pos, size, mat).transform);
            Plate("Deck",new Vector3(0,-.05f,0),new Vector3(10,.1f,7),steel);
            Plate("Roof",new Vector3(0,4.2f,0),new Vector3(10,.16f,7),seam);
            // A dark recessed louvre keeps the bright wall display and team
            // banner out of the actors' silhouettes on the crossed singles.
            Plate("Radio wall", new Vector3(0,2.1f,-2.36f),new Vector3(7.7f,4.35f,.078f),steel);
            Plate("Instrument panel", new Vector3(0,.47f,-2.198f),new Vector3(7.7f,.99f,.29f),olive);
            Plate("Rolled edge", new Vector3(0,.99f,-2.138f),new Vector3(7.7f,.096f,.335f),brass);
            for (int j=-3;j<=3;j++)
            {
                float x=j*1.11f;
                Plate("Recess",new Vector3(x,2.41f,-2.305f),new Vector3(.982f,2.52f,.085f),seam);
                Plate("Slab",new Vector3(x,2.34f,-2.271f),new Vector3(.951f,2.33f,.068f),steel);
                for (int n=0;n<4;n++)
                    Plate("Cooling vent",new Vector3(x,2.82f+n*.125f,-2.206f),new Vector3(.81f,.066f,.094f),seam);
                Plate("Rail",new Vector3(x,3.55f,-2.197f),new Vector3(.825f,.027f,.08f),amber);
                for(int n=-1;n<=1;n++)
                    Plate("Pilot light",new Vector3(x+.14f*n,1.05f,-2.163f),new Vector3(.097f,.026f,.061f),n==1?pilot:amber);
            }
            // The reverse angles look past the edges of the original front wall.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 3.86f;
                Plate("Return",new Vector3(x,2,0),new Vector3(.14f,4.5f,5.6f),steel);
                for (int j = 0; j < 5; j++)
                {
                    float z = j * 1.06f - 2.2f;
                    Plate("Rib",new Vector3(x * .975f,2,z),new Vector3(.09f,4,.09f),olive);
                    Plate("White lamp",new Vector3(x * .976f,2.95f,z+.47f),new Vector3(.04f,.05f,.83f),amber);
                }
                Plate("Keys",new Vector3(x * .956f,1.3f,0),new Vector3(.25f,.19f,5.2f),seam);
                Plate("Console glow",new Vector3(x * .921f,1.35f,0),new Vector3(.03f,.021f,5.2f),amber);
            }
            // Leave room for Alan's open-handed question across the whole
            // gesture. His elbow swings past the edge long after his palm lifts.
            group = new GameObject("Map table") { layer = Layer }.transform;
            group.SetParent(orderSet, false);
            group.localPosition = Vector3.forward * .24f;
            Plate("Field desk",new Vector3(0,.52f,1.19f),new Vector3(2.21f,1.04f,1.14f),olive);
            Plate("Brim",new Vector3(0,1.007f,1.19f),new Vector3(2.53f,.104f,1.36f),steel);
            Plate("Welt",new Vector3(0,1.024f,1.19f),new Vector3(2.541f,.022f,1.37f),brass);
            Plate("Map glass",new Vector3(0,1.068f,1.19f),new Vector3(2.33f,.027f,1.245f),seam);
            var mapTex = boardMat ? boardMat.GetTexture("_BaseMap") : null;
            var map = Glow(new Color32(43, 61, 58, 255), new Color(.72f, .97f, .90f), .89f);
            if (map && mapTex)
            {
                map.SetTexture("_BaseMap", mapTex); map.SetTexture("_EmissionMap", mapTex);
                Keep(Quad("Live operation map",new Vector3(0f,1.086f,1.19f),new Vector2(1.91f,1.15f),map).transform)
                    .localRotation = Quaternion.Euler(90f, 0, 0);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Plate("Desk edge", new Vector3(1.195f*side,1.106f,1.19f), new Vector3(.07f,.109f,1.36f), olive);
                Plate("Inlay", new Vector3(.975f*side,1.091f,1.19f), new Vector3(.011f,.01f,1.15f), pilot);
                Plate("Recess",new Vector3(1.07f*side,1.093f,1.31f),new Vector3(.136f,.031f,.6f),steel);
                for (int i = 0; i < 6; i++)
                {
                    var color = i == 2 ? amber : i == 4 ? pilot : i == 1 ? brass : seam;
                    Plate("Switch",new Vector3(1.07f*side,1.118f,1.09f+i*.084f),new Vector3(.079f,.036f,.059f),color);
                }
                Plate("Grip", new Vector3(.997f*side,1.038f,1.784f), new Vector3(.285f,.23f,.16f),steel);
                Plate("Alloy", new Vector3(.997f*side,1.038f,1.786f), new Vector3(.201f,.236f,.171f),olive);
                Plate("Display lip", new Vector3(.65f*side,1.084f,1.797f),new Vector3(.336f,.045f,.055f),seam);
                Plate("Display strip", new Vector3(.65f*side,1.093f,1.824f),new Vector3(.291f,.017f,.008f),amber);
            }
            group = orderSet;
            var tint = redOrders.valley ? new Color(.42f,.80f,.94f) : new Color(.35f,.83f,.92f);
            var desk = AddLight("Plot bounce", LightType.Point,new Vector3(.12f,1.28f,1.174f),new Vector3(.12f,1.28f,1.174f),tint,.94f,2.1f);
            Keep(desk.transform);
            var edge = AddLight("Alan edge", LightType.Spot, new Vector3(1.088f,2.664f,-1.018f),
                new Vector3(.697f,1.54f,.07f),new Color(1f,.64f,.29f),3.62f,3.42f,46f);
            Keep(edge.transform);
            var splash = AddLight("Brad shoulder", LightType.Spot, new Vector3(2.72f,2.52f,-1.35f),
                new Vector3(1.716f,1.755f,-.4f), new Color(.57f,.78f,1f),2.82f,2.31f,47f);
            Keep(splash.transform);
            var face = AddLight("Brad key", LightType.Spot, new Vector3(1.541f,2.37f,1.03f),
                new Vector3(1.661f,1.661f,-.328f), new Color(1f,.879f,.742f),4.42f,2.86f,54f);
            face.innerSpotAngle = 36f;
            Keep(face.transform);
        }

        void FrameOrders(float t, float q, float order, float move, bool valley)
        {
            // Frame on the same side of the eye line throughout. Cut on the
            // turn to listen, not on the first syllable of the next answer.
            Vector3 eye = Vector3.zero, target = Vector3.zero;
            float fov34 = 34f, focal = 2f;
            float calm = OzMotion.Reduced ? .13f : 1f;
            void Shot(float time, float length, Vector3 from, Vector3 to, Vector3 a, Vector3 b,
                float wide, float close, float bias = 0f)
            {
                float u = Mathf.Clamp01(time / length);
                float rise = Mathf.Lerp(.5f, .63f*u + .37f*Smoother(u), calm);
                eye = Vector3.Lerp(from,to,rise);
                target = Vector3.Lerp(a,b,rise);
                fov34 = Mathf.Lerp(wide,close,rise);
                focal = Vector3.Distance(eye,target) + bias;
            }
            // The line from Brad past Alan to the General stays unbroken.
            // When Alan asks his question, give both boys a close two-shot.
            // The other angles retain all three faces, including the punch-in.
            if (redOrders.city && q < -.18f)
            {
                Shot(t+.65f,3.98f,new Vector3(.796f,2.38f,3.76f),new Vector3(.024f,1.767f,2.87f),
                    new Vector3(.454f,1.488f,.194f),new Vector3(.375f,1.684f,.116f),34.6f,37.7f,.092f);
            }
            else if (!redOrders.city && valley && t < 1.78f)
            {
                Shot(t+.65f, 2.43f, new Vector3(.6f,2.4f,3.8f),new Vector3(.55f,1.785f,3.16f),
                    new Vector3(.45f,1.49f,.18f),new Vector3(.475f,1.69f,.079f),34.2f,35.5f,.14f);
            }
            else if (!redOrders.city && valley && t < 4.42f)
            {
                Shot(t-1.78f,2.64f,new Vector3(-.12f,1.885f,2.77f),new Vector3(-.311f,1.51f,2.598f),
                    new Vector3(.353f,1.683f,-.06f),new Vector3(.282f,1.697f,.009f),36.8f,37.4f);
            }
            else if (valley && q < -.18f)
            {
                Shot(t-4.42f,2.31f,new Vector3(1.46f,3.45f,3.33f),new Vector3(1.25f,2.54f,3.23f),
                    new Vector3(.55f,1.50f,.245f),new Vector3(.555f,1.62f,.164f),35.4f,35.8f,.14f);
            }
            else if (order < -.22f && (valley || q < 1.46f))
            {
                float start = valley ? -.18f : -.65f;
                float age = (q - start)*(redOrders.city ? 1.398f : 1f);
                Shot(age,valley ? 2.22f : 2.11f, valley ? new Vector3(.635f,1.82f,2.12f) : new Vector3(.517f,2.158f,2.084f),
                    new Vector3(.369f,1.769f,1.804f), valley ? new Vector3(1.113f,1.641f,.102f) : new Vector3(1.055f,1.73f,.032f),
                    new Vector3(1.008f,1.667f,.018f),valley ? 32.6f : 30.8f,31.36f,.047f);
                if (redOrders.city)
                {
                    target.y -= .107f;
                    fov34 += 5.3f;
                }
            }
            else if (!valley && order < -.22f)
            {
                Shot(q-1.46f,1.63f,new Vector3(.915f,1.91f,3.21f),new Vector3(.635f,1.69f,3.104f),
                    new Vector3(.522f,1.611f,.062f),new Vector3(.504f,1.645f,.125f),35.3f,35.48f,.12f);
            }
            else if (move < -.059f)
            {
                float push = valley ? Rise34(order,.05f,.35f) : Rise34(order,1.05f,1.36f);
                Shot(order+.22f, valley ? 2.11f : 2.30f,
                    valley ? new Vector3(-.247f,1.927f,2.837f) : new Vector3(-.02f,1.633f,2.837f),
                    valley ? new Vector3(-.369f,1.694f,2.39f) : new Vector3(-.27f,1.855f,2.478f),
                    valley ? new Vector3(.306f,1.724f,.095f) : new Vector3(.348f,1.702f,.095f),
                    valley ? new Vector3(.246f,1.742f,.033f) : new Vector3(.257f,1.698f,.033f),
                    39.64f, valley ? 43.07f : 42.82f,-.103f);
                fov34 -= 3.32f * calm * push;
                target.y += .035f * calm * push;
            }
            else
            {
                Shot(move+.059f,valley ? 3.28f : 2.67f,new Vector3(.37f,1.41f,3.19f),new Vector3(.85f,1.972f,3.51f),
                    new Vector3(.408f,1.621f,.09f),new Vector3(.42f,1.608f,.14f),37.44f,36.1f,.09f);
            }
            float knock = Beat34(order, valley ? .27f : 1.34f,.048f,.245f) * calm;
            float roll = (Mathf.Sin(t*1.94f)*.265f + Mathf.Sin(t*.88f)*.21f)*calm + knock*.54f;
            eye += new Vector3(.006f*Mathf.Sin(2.24f*t),.007f*Mathf.Cos(2.58f*t),0) * calm;
            cam.transform.localPosition = eye;
            cam.transform.localRotation = Quaternion.LookRotation(target-eye,Vector3.up)
                * Quaternion.Euler(knock*.52f*Mathf.Sin(t*40f),knock*.38f*Mathf.Cos(t*33f),roll);
            cam.fieldOfView = fov34;
            if (dof != null) dof.focusDistance.value = focal;
        }
    }
}

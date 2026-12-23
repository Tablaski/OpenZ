// OpenZ (GPL-3.0). Surveyed against the actual collision mesh. Use the same desert kit as L01 and L02.
using System.IO;
using UnityEditor;
using UnityEngine;
namespace OpenZ.EditorTools
{
    public static class OzDesert34Dress
    {
        readonly struct Site
        {
            public readonly string prefab;
            public readonly float x, z, yaw, scale, radius, elevation, sink;
            public Site(string prefab, float x, float z, float yaw, float scale, float radius, float elevation, float sink)
            {
                this.prefab = prefab; this.x = x; this.z = z; this.scale = scale;
                this.yaw = yaw; this.radius = radius; this.elevation = elevation; this.sink = sink;
            }
        }
        static readonly Site[] L03 =
        {
            new Site("D03", 22.5f, -80.5f, 11.297512f, 1f, 0.88f, -0.078873f, -0.012f),
            new Site("D04", 130.5f, -103.5f, -1.741554f, 1f, 0.55f, -0.124184f, -0.012f),
            new Site("D05", 117.5f, -179.5f, 90f, 1f, 0.5f, -0.0774f, -0.012f),
            new Site("D06", 130.5f, -53.5f, 7.937028f, 1f, 0.48f, -0.004059f, -0.012f),
            new Site("D08", 49.5f, -148.5f, -1.263344f, 1f, 0.48f, -0.067574f, -0.012f),
            new Site("SD1_PalmA", 68.5f, -113.5f, 165.290087f, 0.822203f, 0.79f, 0.120697f, -0.018f),
            new Site("SD1_PalmB", 42.5f, -136.5f, 182.146533f, 0.858467f, 0.79f, -0.009399f, -0.018f),
            new Site("SD1_PalmA", 101.5f, -38.5f, 341.912243f, 0.758874f, 0.79f, -0.090103f, -0.018f),
            new Site("SD1_PalmB", 128.5f, -120.5f, 279.852187f, 0.721042f, 0.79f, 0.170441f, -0.018f),
            new Site("SD1_PalmA", 46.5f, -50.5f, 150.719052f, 0.730315f, 0.79f, 0.052063f, -0.018f),
            new Site("SD1_PalmB", 85.5f, -133.5f, 282.052888f, 0.828456f, 0.79f, -0.048874f, -0.018f),
            new Site("SD1_PalmA", 31.5f, -120.5f, 230.668651f, 0.780429f, 0.79f, 0.024811f, -0.018f),
            new Site("SD1_PalmB", 119.5f, -132.5f, 306.104611f, 0.827301f, 0.79f, -0.038483f, -0.018f),
            new Site("SD1_PalmA", 101.5f, -121.5f, 115.087149f, 0.843559f, 0.79f, -0.004242f, -0.018f),
            new Site("SD1_PalmB", 56.5f, -135.5f, 314.223368f, 0.831328f, 0.79f, -0.117378f, -0.018f),
            new Site("SD1_PalmA", 53.5f, -119.5f, 133.622098f, 0.744065f, 0.79f, -0.030792f, -0.018f),
            new Site("SD1_PalmB", 82.5f, -117.5f, 65.495667f, 0.742313f, 0.79f, -0.025085f, -0.018f),
            new Site("SD1_PalmA", 106.5f, -133.5f, 11.238577f, 0.848198f, 0.79f, -0.162178f, -0.018f),
            new Site("SD1_StoneA", 77.5f, -138.5f, 320.448269f, 0.769969f, 0.47f, 0.026443f, -0.012f),
            new Site("SD1_Shrub", 76.886388f, -137.450093f, 77.183076f, 0.88613f, 0.31f, 0.045708f, -0.012f),
            new Site("SD1_StoneC", 78.329523f, -139.740314f, 127.751422f, 1.029136f, 0.37f, -0.004959f, -0.012f),
            new Site("SD1_StoneA", 106.5f, -40.5f, 46.136634f, 0.847339f, 0.47f, -0.065475f, -0.012f),
            new Site("SD1_Shrub", 107.117339f, -42.529207f, 109.797502f, 1.001108f, 0.31f, -0.092163f, -0.012f),
            new Site("SD1_StoneC", 106.470194f, -38.290941f, 49.746326f, 0.854507f, 0.37f, -0.057312f, -0.012f),
            new Site("SD1_StoneB", 107.762466f, -40.415488f, 93.752316f, 0.843789f, 0.37f, -0.073334f, -0.012f),
            new Site("SD1_StoneA", 9.5f, -148.5f, 49.21816f, 1.027684f, 0.47f, 0.042458f, -0.012f),
            new Site("SD1_Shrub", 10.900145f, -148.475369f, 269.308715f, 1.049521f, 0.31f, 0.039108f, -0.012f),
            new Site("SD1_StoneC", 9.547967f, -147.267179f, 256.217032f, 0.794997f, 0.37f, 0.04071f, -0.012f),
            new Site("SD1_StoneB", 11.187712f, -146.881698f, 317.675984f, 0.763373f, 0.37f, 0.022179f, -0.012f),
            new Site("SD1_StoneA", 11.5f, -9.5f, 19.111097f, 0.723485f, 0.47f, 0.040329f, -0.012f),
            new Site("SD1_Shrub", 13.497642f, -10.688643f, 145.19466f, 0.721776f, 0.31f, 0.017105f, -0.012f),
            new Site("SD1_StoneC", 11.31836f, -7.906981f, 29.381558f, 0.687717f, 0.37f, 0.038536f, -0.012f),
            new Site("SD1_StoneA", 61.5f, -116.5f, 340.128594f, 0.845834f, 0.47f, 0.071297f, -0.012f),
            new Site("SD1_Shrub", 63.022196f, -118.184257f, 200.693166f, 0.829357f, 0.31f, 0.070099f, -0.012f),
            new Site("SD1_StoneC", 62.72642f, -116.670908f, 257.083618f, 0.749122f, 0.37f, 0.064018f, -0.012f),
            new Site("SD1_StoneB", 59.887024f, -118.071956f, 348.687857f, 0.982762f, 0.37f, 0.089417f, -0.012f),
            new Site("SD1_StoneA", 12.5f, -51.5f, 275.962117f, 1.039274f, 0.47f, 0.045486f, -0.012f),
            new Site("SD1_Shrub", 13.758606f, -51.633312f, 222.913332f, 1.112888f, 0.31f, 0.054672f, -0.012f),
            new Site("SD1_StoneC", 13.622195f, -49.786802f, 95.459649f, 0.742909f, 0.37f, 0.047638f, -0.012f),
            new Site("SD1_StoneB", 11.934372f, -50.370142f, 313.826424f, 0.830355f, 0.37f, 0.027054f, -0.012f),
            new Site("SD1_Shrub", 12.618086f, -52.6753f, 24.852849f, 0.750776f, 0.31f, 0.051788f, -0.012f),
            new Site("SD1_StoneA", 81.5f, -80.5f, 83.608133f, 0.739799f, 0.47f, 0.154083f, -0.012f),
            new Site("SD1_Shrub", 82.702639f, -79.722763f, 230.017313f, 0.951771f, 0.31f, 0.145462f, -0.012f),
            new Site("SD1_StoneC", 82.635299f, -81.21211f, 111.386235f, 0.828663f, 0.37f, 0.147247f, -0.012f),
            new Site("SD1_StoneA", 54.5f, -176.5f, 145.711359f, 0.893901f, 0.47f, -0.054352f, -0.012f),
            new Site("SD1_Shrub", 52.256802f, -176.451014f, 1.763795f, 0.929475f, 0.31f, 0.003433f, -0.012f),
            new Site("SD1_StoneC", 55.921334f, -176.906529f, 307.395755f, 0.68267f, 0.37f, -0.08358f, -0.012f),
            new Site("SD1_StoneB", 54.445568f, -174.992904f, 330.893837f, 1.116965f, 0.37f, -0.068329f, -0.012f),
            new Site("SD1_StoneA", 125.5f, -136.5f, 236.123058f, 0.910199f, 0.47f, 0.068527f, -0.012f),
            new Site("SD1_Shrub", 123.829268f, -136.178576f, 94.521061f, 0.880282f, 0.31f, 0.030945f, -0.012f),
            new Site("SD1_StoneC", 124.792165f, -138.475541f, 198.439229f, 0.670788f, 0.37f, 0.025841f, -0.012f),
            new Site("SD1_StoneB", 127.691475f, -135.722321f, 78.104543f, 1.036185f, 0.37f, 0.078033f, -0.012f),
            new Site("SD1_Shrub", 125.03918f, -134.590786f, 277.937115f, 0.983883f, 0.31f, 0.100639f, -0.012f),
            new Site("SD1_StoneA", 96.5f, -119.5f, 122.120543f, 0.801848f, 0.47f, -0.014412f, -0.012f),
            new Site("SD1_Shrub", 96.802802f, -121.168091f, 115.498343f, 1.050546f, 0.31f, -0.015816f, -0.012f),
            new Site("SD1_StoneC", 98.67294f, -118.997275f, 292.767534f, 1.103785f, 0.37f, 0.003067f, -0.012f),
            new Site("SD1_StoneA", 66.5f, -51.5f, 55.910366f, 1.047724f, 0.47f, 0.040817f, -0.012f),
            new Site("SD1_Shrub", 64.976209f, -52.302868f, 172.569908f, 1.036334f, 0.31f, 0.042427f, -0.012f),
            new Site("SD1_StoneC", 67.64734f, -49.440832f, 234.916858f, 0.789086f, 0.37f, 0.000175f, -0.012f),
            new Site("SD1_StoneB", 67.879035f, -50.700552f, 285.03994f, 1.044124f, 0.37f, 0.015961f, -0.012f),
            new Site("SD1_StoneA", 96.5f, -134.5f, 45.135017f, 0.791634f, 0.47f, 0.050232f, -0.012f),
            new Site("SD1_Shrub", 95.882316f, -133.441275f, 137.825124f, 1.142619f, 0.31f, 0.031296f, -0.012f),
            new Site("SD1_StoneC", 95.960191f, -136.333494f, 2.599184f, 0.925082f, 0.37f, 0.090378f, -0.012f),
            new Site("SD1_StoneB", 94.678547f, -135.542651f, 232.367278f, 0.718042f, 0.37f, 0.08976f, -0.012f),
            new Site("SD1_Shrub", 97.401584f, -133.677692f, 358.887562f, 0.96491f, 0.31f, 0.028397f, -0.012f),
            new Site("SD1_StoneA", 35.5f, -118.5f, 255.808891f, 1.047584f, 0.47f, 0.034973f, -0.012f),
            new Site("SD1_Shrub", 36.654821f, -118.389484f, 290.414061f, 1.010611f, 0.31f, 0.035233f, -0.012f),
            new Site("SD1_StoneC", 36.021345f, -120.116616f, 265.77065f, 1.056469f, 0.37f, 0.009209f, -0.012f),
            new Site("SD1_StoneA", 123.5f, -182.5f, 357.598039f, 0.916942f, 0.47f, -0.133789f, -0.012f),
            new Site("SD1_Shrub", 124.549894f, -181.674493f, 79.700493f, 0.796914f, 0.31f, -0.166069f, -0.012f),
            new Site("SD1_StoneC", 123.409568f, -180.630106f, 45.771846f, 0.954175f, 0.37f, -0.124924f, -0.012f),
            new Site("SD1_StoneB", 121.303115f, -181.847752f, 225.329385f, 0.714481f, 0.37f, -0.08419f, -0.012f),
            new Site("SD1_StoneA", 57.5f, -138.5f, 104.398879f, 0.746197f, 0.47f, -0.116058f, -0.012f),
            new Site("SD1_Shrub", 58.038241f, -137.142646f, 86.695234f, 0.927065f, 0.31f, -0.116722f, -0.012f),
            new Site("SD1_StoneC", 55.485164f, -138.594805f, 231.731641f, 0.79208f, 0.37f, -0.130287f, -0.012f),
            new Site("SD1_StoneB", 58.619711f, -140.265706f, 218.256694f, 0.790202f, 0.37f, -0.087769f, -0.012f),
            new Site("SD1_Shrub", 55.792739f, -140.104386f, 87.509588f, 0.788584f, 0.31f, -0.12751f, -0.012f),
            new Site("SD1_StoneA", 58.5f, -11.5f, 306.91246f, 0.760432f, 0.47f, -0.078613f, -0.012f),
            new Site("SD1_Shrub", 59.77214f, -11.911582f, 216.351975f, 0.969769f, 0.31f, -0.068115f, -0.012f),
            new Site("SD1_StoneC", 57.844614f, -12.900236f, 118.957156f, 1.012774f, 0.37f, -0.093277f, -0.012f),
        };
        static readonly Vector4[] L03Wind = new[] { new Vector4(37.5f, -161.5f, 70.5f, -145f), new Vector4(102.5f, -156.5f, 135.5f, -140f), new Vector4(37.5f, -89.5f, 70.5f, -73f), new Vector4(23.5f, -53.5f, 56.5f, -37f) };
        static readonly Site[] L04 =
        {
            new Site("D03", 106.5f, -143.5f, -11.179106f, 1f, 0.88f, -0.038284f, -0.012f),
            new Site("D04", 56.5f, -174.5f, 2.876797f, 1f, 0.55f, -0.058884f, -0.012f),
            new Site("D05", 30.5f, -128.5f, 90f, 1f, 0.5f, -0.104874f, -0.012f),
            new Site("D06", 138.5f, -62.5f, -11.513449f, 1f, 0.48f, 0.007507f, -0.012f),
            new Site("D08", 89.5f, -79.5f, -8.708255f, 1f, 0.48f, 0.094727f, -0.012f),
            new Site("SD1_PalmA", 65.5f, -79.5f, 141.23181f, 0.836622f, 0.79f, 0.160828f, -0.018f),
            new Site("SD1_PalmB", 119.5f, -83.5f, 308.792861f, 0.813705f, 0.79f, 0.033676f, -0.018f),
            new Site("SD1_PalmA", 27.5f, -85.5f, 206.220513f, 0.745344f, 0.79f, -0.041626f, -0.018f),
            new Site("SD1_PalmB", 135.5f, -113.5f, 44.581836f, 0.831569f, 0.79f, 0.060135f, -0.018f),
            new Site("SD1_PalmA", 50.5f, -79.5f, 355.25367f, 0.780559f, 0.79f, 0.050003f, -0.018f),
            new Site("SD1_PalmB", 156.5f, -136.5f, 137.22439f, 0.847464f, 0.79f, 0.083527f, -0.018f),
            new Site("SD1_PalmA", 62.5f, -94.5f, 240.4814f, 0.858091f, 0.79f, 0.059479f, -0.018f),
            new Site("SD1_PalmB", 35.5f, -23.5f, 236.263801f, 0.778061f, 0.79f, 0.046585f, -0.018f),
            new Site("SD1_PalmA", 18.5f, -133.5f, 271.301744f, 0.796218f, 0.79f, -0.114838f, -0.018f),
            new Site("SD1_PalmB", 106.5f, -84.5f, 308.841687f, 0.726836f, 0.79f, 0.042725f, -0.018f),
            new Site("SD1_PalmA", 44.5f, -112.5f, 131.776031f, 0.72488f, 0.79f, -0.030304f, -0.018f),
            new Site("SD1_PalmB", 116.5f, -121.5f, 118.13108f, 0.788784f, 0.79f, -0.165771f, -0.018f),
            new Site("SD1_PalmA", 54.5f, -132.5f, 302.292838f, 0.766645f, 0.79f, -0.140915f, -0.018f),
            new Site("SD1_PalmB", 79.5f, -96.5f, 215.310719f, 0.814678f, 0.79f, 0.050461f, -0.018f),
            new Site("SD1_PalmA", 25.5f, -106.5f, 40.867183f, 0.766747f, 0.79f, -0.019356f, -0.018f),
            new Site("SD1_PalmB", 133.5f, -134.5f, 139.571806f, 0.802127f, 0.79f, 0.029938f, -0.018f),
            new Site("SD1_PalmA", 147.5f, -119.5f, 255.028989f, 0.774852f, 0.79f, -0.050659f, -0.018f),
            new Site("SD1_PalmB", 22.5f, -20.5f, 97.060097f, 0.808208f, 0.79f, 0.026863f, -0.018f),
            new Site("SD1_StoneA", 169.5f, -35.5f, 149.309875f, 0.855989f, 0.47f, -0.068359f, -0.012f),
            new Site("SD1_Shrub", 171.386468f, -36.556616f, 218.8998f, 0.896166f, 0.31f, 0.002632f, -0.012f),
            new Site("SD1_StoneC", 168.359782f, -37.387507f, 70.666508f, 0.696258f, 0.37f, -0.054863f, -0.012f),
            new Site("SD1_StoneA", 11.5f, -135.5f, 40.468073f, 0.823289f, 0.47f, -0.074059f, -0.012f),
            new Site("SD1_Shrub", 11.400099f, -136.763499f, 98.045736f, 0.954591f, 0.31f, -0.041809f, -0.012f),
            new Site("SD1_StoneC", 12.900757f, -135.224629f, 236.424255f, 0.931018f, 0.37f, -0.080109f, -0.012f),
            new Site("SD1_StoneB", 12.548529f, -136.897291f, 294.363176f, 1.052743f, 0.37f, -0.055237f, -0.012f),
            new Site("SD1_StoneA", 164.5f, -181.5f, 125.809675f, 0.89945f, 0.47f, 0.056702f, -0.012f),
            new Site("SD1_Shrub", 163.192258f, -179.618922f, 332.353228f, 0.753895f, 0.31f, 0.048187f, -0.012f),
            new Site("SD1_StoneC", 164.42116f, -182.920819f, 104.726782f, 0.958034f, 0.37f, 0.060013f, -0.012f),
            new Site("SD1_StoneB", 164.376448f, -179.532497f, 289.482338f, 0.894343f, 0.37f, 0.022514f, -0.012f),
            new Site("SD1_Shrub", 162.293731f, -181.901305f, 255.72492f, 1.023714f, 0.31f, 0.071297f, -0.012f),
            new Site("SD1_StoneA", 128.5f, -206.5f, 198.022975f, 0.746297f, 0.47f, 0.119011f, -0.012f),
            new Site("SD1_Shrub", 129.234564f, -207.882964f, 17.55785f, 0.87599f, 0.31f, 0.151558f, -0.012f),
            new Site("SD1_StoneC", 128.566855f, -204.954947f, 60.814684f, 0.701041f, 0.37f, 0.083397f, -0.012f),
            new Site("SD1_StoneA", 57.5f, -210.5f, 93.105429f, 1.017213f, 0.47f, 0.105629f, -0.012f),
            new Site("SD1_Shrub", 56.921409f, -209.07966f, 285.350109f, 0.949331f, 0.31f, 0.118141f, -0.012f),
            new Site("SD1_StoneC", 55.144167f, -210.8089f, 130.588692f, 0.900068f, 0.37f, 0.177216f, -0.012f),
            new Site("SD1_StoneB", 58.693812f, -209.801298f, 258.571554f, 0.866357f, 0.37f, 0.068886f, -0.012f),
            new Site("SD1_StoneA", 4.5f, -206.5f, 117.863982f, 0.811806f, 0.47f, 0.170685f, -0.012f),
            new Site("SD1_Shrub", 3.892879f, -205.330647f, 162.944263f, 1.021957f, 0.31f, 0.153427f, -0.012f),
            new Site("SD1_StoneC", 5.74371f, -207.793312f, 289.29677f, 1.055903f, 0.37f, 0.1548f, -0.012f),
            new Site("SD1_StoneB", 6.297176f, -205.382447f, 165.235563f, 0.706508f, 0.37f, 0.17971f, -0.012f),
            new Site("SD1_Shrub", 5.28327f, -205.003859f, 96.127132f, 0.779468f, 0.31f, 0.168617f, -0.012f),
            new Site("SD1_StoneA", 58.5f, -93.5f, 32.271126f, 0.747993f, 0.47f, 0.028442f, -0.012f),
            new Site("SD1_Shrub", 60.324023f, -93.449546f, 148.66005f, 0.87436f, 0.31f, 0.03978f, -0.012f),
            new Site("SD1_StoneC", 57.251664f, -95.473307f, 339.467924f, 0.800506f, 0.37f, -0.008484f, -0.012f),
            new Site("SD1_StoneA", 167.5f, -20.5f, 294.497019f, 0.78943f, 0.47f, 0.074661f, -0.012f),
            new Site("SD1_Shrub", 166.089771f, -20.533409f, 47.0077f, 1.100412f, 0.31f, 0.113686f, -0.012f),
            new Site("SD1_StoneC", 167.084937f, -19.04234f, 350.729909f, 0.715839f, 0.37f, 0.092201f, -0.012f),
            new Site("SD1_StoneA", 113.5f, -81.5f, 290.733164f, 1.048306f, 0.47f, 0.075745f, -0.012f),
            new Site("SD1_Shrub", 115.220198f, -79.909451f, 189.293751f, 1.122161f, 0.31f, 0.07402f, -0.012f),
            new Site("SD1_StoneC", 113.108277f, -83.224973f, 325.988156f, 1.05941f, 0.37f, 0.05468f, -0.012f),
            new Site("SD1_StoneB", 111.897783f, -79.770632f, 112.238232f, 0.81544f, 0.37f, 0.128891f, -0.012f),
            new Site("SD1_Shrub", 114.843288f, -82.434706f, 297.33884f, 0.729769f, 0.31f, 0.057129f, -0.012f),
            new Site("SD1_StoneA", 149.5f, -209.5f, 20.883825f, 0.82997f, 0.47f, 0.000069f, -0.012f),
            new Site("SD1_Shrub", 149.937197f, -210.6099f, 27.433105f, 0.772004f, 0.31f, 0.010811f, -0.012f),
            new Site("SD1_StoneC", 147.585854f, -208.702546f, 264.304401f, 0.776984f, 0.37f, -0.00415f, -0.012f),
            new Site("SD1_StoneA", 39.5f, -113.5f, 88.373368f, 0.766891f, 0.47f, 0.016525f, -0.012f),
            new Site("SD1_Shrub", 37.872538f, -113.84281f, 103.81046f, 1.018976f, 0.31f, 0.058754f, -0.012f),
            new Site("SD1_StoneC", 38.355509f, -112.067831f, 229.679033f, 0.919694f, 0.37f, 0.001053f, -0.012f),
            new Site("SD1_StoneB", 38.758206f, -115.678587f, 276.345937f, 0.836392f, 0.37f, 0.071083f, -0.012f),
            new Site("SD1_StoneA", 77.5f, -76.5f, 276.239477f, 0.804142f, 0.47f, 0.130905f, -0.012f),
            new Site("SD1_Shrub", 79.566523f, -77.3197f, 211.034031f, 0.711715f, 0.31f, 0.142868f, -0.012f),
            new Site("SD1_StoneC", 76.03833f, -76.282675f, 344.870424f, 0.809002f, 0.37f, 0.117523f, -0.012f),
            new Site("SD1_StoneB", 78.78846f, -75.921531f, 305.919033f, 1.041689f, 0.37f, 0.140182f, -0.012f),
            new Site("SD1_Shrub", 76.947829f, -74.569916f, 144.568646f, 1.045469f, 0.31f, 0.131912f, -0.012f),
            new Site("SD1_StoneA", 120.5f, -119.5f, 58.731028f, 0.985684f, 0.47f, -0.158508f, -0.012f),
            new Site("SD1_Shrub", 120.59035f, -120.955458f, 82.762654f, 0.716335f, 0.31f, -0.118462f, -0.012f),
            new Site("SD1_StoneC", 119.405648f, -120.179345f, 105.278182f, 0.698253f, 0.37f, -0.163742f, -0.012f),
            new Site("SD1_StoneA", 150.5f, -139.5f, 298.095404f, 0.965278f, 0.47f, 0.075203f, -0.012f),
            new Site("SD1_Shrub", 151.856751f, -141.425075f, 128.423576f, 0.812103f, 0.31f, 0.118851f, -0.012f),
            new Site("SD1_StoneC", 148.705735f, -140.56029f, 162.036184f, 0.961665f, 0.37f, 0.145287f, -0.012f),
            new Site("SD1_StoneB", 151.361203f, -138.319858f, 342.10571f, 0.893177f, 0.37f, 0.022003f, -0.012f),
            new Site("SD1_StoneA", 17.5f, -191.5f, 26.468305f, 0.889439f, 0.47f, -0.022987f, -0.012f),
            new Site("SD1_Shrub", 17.960787f, -190.213408f, 257.831268f, 1.050856f, 0.31f, 0f, -0.012f),
            new Site("SD1_StoneC", 16.162226f, -190.105605f, 150.224018f, 0.922158f, 0.37f, 0.012695f, -0.012f),
            new Site("SD1_StoneB", 18.88274f, -191.815754f, 98.664425f, 1.096131f, 0.37f, -0.028336f, -0.012f),
            new Site("SD1_StoneA", 35.5f, -26.5f, 105.040894f, 0.726786f, 0.47f, 0.053825f, -0.012f),
            new Site("SD1_Shrub", 36.614853f, -26.100157f, 289.417879f, 0.836372f, 0.31f, 0.050369f, -0.012f),
            new Site("SD1_StoneC", 33.80191f, -26.162813f, 66.564107f, 1.127526f, 0.37f, 0.061913f, -0.012f),
            new Site("SD1_StoneA", 97.5f, -134.5f, 352.677393f, 0.874369f, 0.47f, 0.129379f, -0.012f),
            new Site("SD1_Shrub", 97.25245f, -132.842521f, 205.716077f, 0.733201f, 0.31f, 0.142685f, -0.012f),
            new Site("SD1_StoneC", 96.614798f, -136.581081f, 189.697443f, 1.131191f, 0.37f, 0.087738f, -0.012f),
            new Site("SD1_StoneB", 96.478471f, -135.302528f, 338.889858f, 1.055278f, 0.37f, 0.112495f, -0.012f),
            new Site("SD1_StoneA", 11.5f, -59.5f, 357.180155f, 0.919618f, 0.47f, -0.119278f, -0.012f),
            new Site("SD1_Shrub", 13.215689f, -59.277384f, 15.484406f, 0.809716f, 0.31f, -0.107101f, -0.012f),
            new Site("SD1_StoneC", 12.77282f, -60.248483f, 40.749567f, 0.736196f, 0.37f, -0.118599f, -0.012f),
            new Site("SD1_StoneB", 12.572924f, -57.582531f, 49.678766f, 0.85423f, 0.37f, -0.159843f, -0.012f),
            new Site("SD1_Shrub", 10.557718f, -57.817118f, 252.261542f, 1.133738f, 0.31f, -0.125397f, -0.012f),
            new Site("SD1_StoneA", 158.5f, -70.5f, 184.807436f, 0.822879f, 0.47f, 0.06562f, -0.012f),
            new Site("SD1_Shrub", 157.373756f, -69.07901f, 48.567061f, 0.805743f, 0.31f, 0.060905f, -0.012f),
            new Site("SD1_StoneC", 157.121324f, -71.34692f, 79.993171f, 0.740069f, 0.37f, 0.046265f, -0.012f),
        };
        static readonly Vector4[] L04Wind = new[] { new Vector4(68.5f, -182.5f, 101.5f, -166f), new Vector4(85.5f, -68.5f, 118.5f, -52f), new Vector4(95.5f, -170.5f, 128.5f, -154f), new Vector4(28.5f, -67.5f, 61.5f, -51f) };

        static GameObject Kit(string id, Transform parent)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{OpenZDetailsV2.PrefabDir}/DV2_{id}.prefab");
            if (!pf) throw new InvalidDataException("Missing desert prefab " + id);
            return (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        }
        static void Save(GameObject prop)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
            PrefabUtility.RecordPrefabInstancePropertyModifications(prop.transform);
        }
        static float Elevation(Collider ground, float x, float z)
        {
            if (!ground.Raycast(new Ray(new Vector3(x, 100, z), Vector3.down), out var hit, 200))
                throw new InvalidDataException($"No floor under desert detail at {x},{z}");
            return hit.point.y;
        }
        public static string Build(string lv, Collider ground)
        {
            if (!OzDesert.IsNew(lv) || !ground) throw new InvalidDataException("No desert " + lv);
            Physics.SyncTransforms();
            var root = new GameObject("DetailsV2_" + lv);
            var locations = lv == "L03" ? L03 : L04;
            for (int i = 0; i < locations.Length; i++)
            {
                var s = locations[i];
                float y = Elevation(ground, s.x, s.z);
                if (Mathf.Abs(y - s.elevation) > .04f) throw new InvalidDataException($"{lv} detail {i}: expected {s.elevation} found {y}");
                for (int a = 0; a < 8; a++)
                {
                    float t = a * Mathf.PI / 4;
                    float edge = Elevation(ground, s.x + s.radius * Mathf.Cos(t), s.z + s.radius * Mathf.Sin(t));
                    if (Mathf.Abs(edge - y) > .115f) throw new InvalidDataException($"{lv} uneven contact {i}");
                }
                var prop = Kit(s.prefab, root.transform);
                prop.name = $"{lv}_{s.prefab}_{i + 1:D2}";
                prop.transform.SetPositionAndRotation(new Vector3(s.x, y + s.sink, s.z), Quaternion.Euler(0, s.yaw, 0));
                prop.transform.localScale = Vector3.one * s.scale;
                Save(prop);
            }
            var roll = Kit("D12",root.transform);
            roll.name = lv + "_D12";
            var wind = roll.GetComponent<TumbleweedRoll>();
            if (!wind) throw new InvalidDataException("D12 tumbleweed kit");
            wind.lanes = lv == "L03" ? L03Wind : L04Wind;
            wind.wind = new Vector2(3, 1.5f);
            var lane = wind.lanes[0];
            roll.transform.position = new Vector3(lane.x, Elevation(ground, lane.x, lane.y), lane.y);
            PrefabUtility.RecordPrefabInstancePropertyModifications(wind);
            Save(roll);
            return $"{lv} desert details. {locations.Length} seats verified plus {wind.lanes.Length} wind lanes.";
        }
    }
}

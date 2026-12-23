// OpenZ (GPL-3.0). Per-shot framing for the optional mission pictures only.
using UnityEngine;

namespace OpenZ
{
    public sealed partial class OzLevelPreview
    {
        // Both picture sets share the same 16:9 aperture. Source coordinates in
        // the shot notes start at the top left. Unity UV starts bottom left.
        static Rect Align(Rect crop, float left, float top)
        {
            crop.x = Mathf.Max(0f,1f-crop.width)  * Mathf.Clamp01(left);
            crop.y = Mathf.Max(0f,1f-crop.height) * (1f-Mathf.Clamp01(top));
            return crop;
        }

        // Use three director's frames for the quarry. Interpolate source-space
        // centres, then constrain the rectangle to the real 2560 x 1440 surface.
        static Rect Region(Rect crop, Vector3 narrow, Vector3 regular, Vector3 wide, float start=4f/3f)
        {
            const float wideRatio=21f/9f, baseRatio=16f/9f;
            float aspect=baseRatio*crop.width/Mathf.Max(crop.height,.001f);
            Vector3 Centre(Vector3 v,float ratio) =>
                new Vector3(v.x+v.z*.5f,v.y+v.z*.5f/ratio,v.z);
            Vector3 b=Centre(regular,baseRatio);
            Vector3 q=aspect<baseRatio ?
                Vector3.Lerp(Centre(narrow,start),b,Mathf.InverseLerp(start,baseRatio,aspect)) :
                Vector3.Lerp(b,Centre(wide,wideRatio),Mathf.InverseLerp(baseRatio,wideRatio,aspect));
            float w=Mathf.Min(q.z,1440f*aspect),h=w/Mathf.Max(.001f,aspect);
            float x=Mathf.Clamp(q.x-w*.5f,0f,2560f-w);
            float y=Mathf.Clamp(q.y-h*.5f,0f,1440f-h);
            return new Rect(x/2560f,1f-(y+h)/1440f,w/2560f,h/1440f);
        }

        Rect JungleLanding(Rect crop,bool moving=false)
        {
            // Keep the Blue line under the goal. On wide panels the line
            // clears the text to its right, so give the Red bank room again.
            float width=915f*(16f/9f)*crop.width/Mathf.Max(.001f,crop.height);
            // The Blue flank starts under the scanner on 4:3 screens.
            // Bring it into shot, then match the card by the first volley.
            float left=moving && crop.width<1f ? Crossing(155f,64.5f,20f,133f) : .25f;
            return Align(crop,left,Mathf.Lerp(.25f,.50f,Mathf.InverseLerp(1980f,2435f,width)));
        }

        static bool FullCampaignPlate(Texture plate) =>
            plate && plate.width==3840 && plate.height==2160;

        // A 4:3 load screen loses 640 horizontal pixels. A 21:9 one
        // loses 343 vertical pixels. The bias scales with the actual loss.
        internal Rect LandingCrop(Rect crop)
        {
            if (VolcanoCard && FullCampaignPlate(redStill))
            {
                // Bias the fort between the objective and the route on wide screens.
                float h=crop.height*2160f;
                float top=Mathf.Max(0f,1070f-h*(523.5f/915f));
                crop=Align(crop,.60f,0f);
                crop.y=Mathf.Max(0f,1f-crop.height-top/2160f);
                return crop;
            }
            if (Level=="L09" && HasMissionStill && FullCampaignPlate(redStill))
            {
                // Keep the walker below the objective on narrow displays and
                // the front rank above the third route disc on wide displays.
                // A 2160-high display uses 1830 rows for this 915-unit pane.
                float aspect=(16f/9f)*crop.width/Mathf.Max(.001f,crop.height);
                float h=Mathf.Min(1848f,3840f/aspect);
                float w=Mathf.Min(3840f,h*aspect);
                float route=Mathf.Lerp(1368f,1390f,Mathf.InverseLerp(2350f,2520f,aspect*915f));
                float top=Mathf.Max(0f,route-731f*h/915f);
                return new Rect(.61f*(1f-w/3840f),Mathf.Max(0f,1f-(top+h)/2160f),w/3840f,h/2160f);
            }
            // The sector scan at far right of the landing feed is absent
            // on loading. Give the L12 standard room to fly at 4:3.
            if (Level=="L03") return Align(crop,.5f,.17f);
            // The landing pane is shallow and has a route overlay below the fort.
            if (Level=="L04")
            {
                // Both crews stay between the objective and sector scan.
                crop.x=Mathf.Min(553f/3840f,.87f*Mathf.Max(0f,1f-crop.width));
                return crop;
            }
            if (Level=="L05") return Align(crop,.60f,.413f);
            if (Level=="L06") return Align(crop,.15f,.04f);
            // Keep the right Foundry tower and the east squad out of the scan panel.
            if (Level=="L08" && HasMissionStill && crop.width<1f) return Align(crop,.93f,96f/343f);
            // The Red flag and last pair of boots fit above the route strip.
            if (Level=="L10" && HasMissionStill)
            {
                // A shortened panorama needs extra coverage below the rear gun.
                float width=915f*(16f/9f)*crop.width/Mathf.Max(.001f,crop.height);
                float y=Mathf.Lerp(.377f,.46f,Mathf.InverseLerp(2110f,2480f,width));
                return Align(crop,604f/640f,y);
            }
            // These Red forts sit between the heading and route strip.
            if (Level=="L13" && HasMissionStill) return Align(crop,340f/640f,.375f);
            if (Level=="L14" && HasMissionStill) return Align(crop,418f/640f,.407f);
            if (Level=="L15" && HasMissionStill) return Align(crop,312f/640f,.535f);
            if (Level=="L16") return JungleLanding(crop);
            if (Level=="L20" && HasMissionStill) return QuayLanding(crop);
            // GemB19. Clear the right sector scan at the narrowest landing width.
            if (Level=="L19" && HasMissionStill)
                return crop.width<1f ? Align(crop,.44f,.5f) : Align(crop,.44f,.505f);
            if (Level=="L01") return Align(crop,.26f,Mathf.Lerp(.5f,.75f,Mathf.InverseLerp(1f,.77f,crop.height)));
            return Level=="L12" ? Align(crop,.835f,.244f) : LoadingCrop(crop,false);
        }

        // The route begins 731 pixels down the 915-high landing panel.
        // Keep the duel above it, including on a 2520-wide landing.
        static Rect QuayLanding(Rect crop)
        {
            float top=Mathf.Max(0f,1160f/2160f-(731f/915f)*crop.height);
            return Align(crop,.5f,top/Mathf.Max(.001f,1f-crop.height));
        }
        static Rect KeepRoof(Rect crop, float left, float top, float roof)
        {
            float trim = Mathf.Max(.0001f, 1f-crop.height);
            return Align(crop,left,Mathf.Min(top,roof/(1440f*trim)));
        }
        static Rect SeventhBlue(Rect crop)
        {
            Rect r=Region(crop, new Vector3(497,262,1536), new Vector3(34,240,2000), new Vector3(5,250,2120));
            float aspect=(16f/9f)*crop.width/Mathf.Max(.001f,crop.height);
            if(aspect<=21f/9f) return r;
            // Keep the flag tip, tank and crew together as the screen widens.
            float t=Mathf.InverseLerp(21f/9f,32f/9f,aspect);
            float w=Mathf.Lerp(r.width,1f,t);
            float h=w*(16f/9f)/aspect;
            float y=Mathf.Lerp((1f-r.y-r.height),325f/1440f,t);
            return new Rect(Mathf.Lerp(r.x,0f,t),Mathf.Max(0,1f-y-h),w,h);
        }
        public Rect LoadingCrop(Rect crop, bool blue)
        {
            if (Level=="L01" && blue) return Align(crop,.25f,.51f);
            if (Level=="L04")
            {
                if (blue) return Align(crop,.5f,.16f);
                float left=Mathf.Lerp(.43f,.32f,Mathf.InverseLerp(1280f,1360f,1920f*crop.width));
                return Align(crop,left,.5f);
            }
            // Keep the tumbling turret clear of the top edge and the tank
            // above the title at 32:9. Card and moving reel have their own framing.
            if (Level=="L03" && blue)
            {
                // Keep the complete rear squad or leave them above the frame.
                // The seated gunner starts at y127. Limit the trim to 123px at UHD.
                if (crop.height>.835f) return KeepRoof(crop,.5f,.5f,82f);
                if (crop.height>=.64f)
                    return Align(crop,.5f,Mathf.Max(.5f,.1644f/(1f-crop.height)));
                return Align(crop,.5f,Mathf.Lerp(.5f,.47f,Mathf.InverseLerp(.64f,.50f,crop.height)));
            }
            // L16 keeps its general menu flybys and has separate Red card art.
            if (!HasMissionStill && (blue || Level!="L16")) return crop;
            switch (Composition(blue))
            {
                case -9:
                {
                    if (FullCampaignPlate(redStill)) return Align(crop,.65f,.50f);
                    var r = Region(crop, new Vector3(416,0,1920), new Vector3(90,80,2320), new Vector3(55,82,2450));
                    // Keep the flag, both gate towers and the front rank inside
                    // the visible band when the mission pane gets very wide.
                    float k = Mathf.InverseLerp(.73f, .445f, r.height);
                    r.y = Mathf.Clamp(r.y - .089f*k, 0f,1f-r.height);
                    return r;
                }
                case -7:
                    if (VolcanoCard && FullCampaignPlate(redStill)) return Align(crop,.60f,.50f);
                    return Region(crop, new Vector3(442,4,1544), new Vector3(50,12,1984), new Vector3(0,30,2080));
                case 7:
                    if (VolcanoCard && FullCampaignPlate(blueStill)) return Align(crop,.50f,325f/720f);
                    return SeventhBlue(crop);
                case -5: return KeepRoof(crop, .60f, 242f/343f,303f);
                case 5: return Align(crop, 80f/640f, 176f/343f);
                case -6: return KeepRoof(crop, .15f, 172f/343f,296f);
                case 6: return KeepRoof(crop, 194f/640f, 172f/343f,296f);
                case -8: return Align(crop, 180f/640f, 96f/343f);
                case 8:
                    // Keep the foundry lamps and the squad's boots in the same frame.
                    return Align(crop,332f/640f,Mathf.Min(105f/343f,222f/2160f/Mathf.Max(.001f,1f-crop.height)));
                case 9:
                {
                    float cut = 1f-crop.height;
                    float bias = Mathf.Lerp(292f/343f,.455f,Mathf.InverseLerp(.24f,.37f,cut));
                    return Align(crop, 388f/640f, Mathf.Min(bias,.2176f/Mathf.Max(.001f,cut)));
                }
                case -11:
                    // Keep the front squad in the frame beyond cinema width.
                    return Align(crop,580f/640f,Mathf.Lerp(84f/343f,.43f,Mathf.InverseLerp(.745f,.5f,crop.height)));
                case 11:
                    // Keep the tank and penguin pair at 21:9, then protect
                    // the flag and turret when there is less room for sky.
                    return Align(crop,112f/640f,Mathf.Min(.79f,.24f/Mathf.Max(.001f,1f-crop.height)));
                case -12:
                    // Keep the island landing above the wordmark and the Red flag
                    // below the upper edge when the player has an ultrawide panel.
                    return Align(crop,210f/640f,Mathf.Min(.5f,280f/2160f/Mathf.Max(.001f,1f-crop.height)));
                case 12: return Align(crop, 390f/640f, 202f/343f);
                case -10: return Align(crop, 604f/640f, 186f/343f);
                case 10: return Align(crop, 418f/640f, 168f/343f);
                // Keep the light tank clear of the wordmark in 4:3.
                // At 32:9 frame the duel above the parked tank.
                case -16: return Align(crop, .17f, Mathf.Lerp(.416f,.52f,Mathf.InverseLerp(.50f,.64f,crop.height)));
                case 17:
                    // Keep the far walker above the convoy on wide screens.
                    return Align(crop,.5f,Mathf.Min(.5f,460f/2160f/Mathf.Max(.001f,1f-crop.height)));
                case -19: return Align(crop, .16f, .46f);
                case -20: return Align(crop,.61f,.53f);
                case 20: return Align(crop,.54f,.5f);
                case 19: return Align(crop, 56f/640f, .46f);
                case -13: return Align(crop, 340f/640f, 138f/343f);
                case 13: return Align(crop, 270f/640f, .40f);
                case -14: return Align(crop, 418f/640f, .28f);
                case 14: return Align(crop, 458f/640f, .40f);
                case -15: return Align(crop, 312f/640f, .43f);
                case 15: return Align(crop, 172f/640f, .60f);
                default: return crop;
            }
        }

        // Tiny Blue station pictures have a separate map overlay at the right.
        // Narrower cards fall back to the full picture with the normal crop.
        internal Rect ChartStill(Rect crop)
        {
            // The Blue card and Conquest Intel use this frame, not the film crop.
            if (Level=="L03")
            {
                Rect frame=KeepRoof(crop,.5f,.5f,72f);
                // The code chip stays left of the rifleman on a 4:3 card.
                frame.x=Mathf.Min(frame.x,.15f);
                return frame;
            }
            if (Level=="L04") return Align(crop,.5f,.10f);
            if (!HasMissionStill) return crop;
            switch (Composition(true))
            {
                case 20: return Align(crop,.61f,.5f);
                case 19:
                    return crop.width<1f ? Align(crop,.26f,.5f) : Align(crop,.5f,.205f);
                case 13:
                    return Align(crop,.717f,.47f);
                case 14:
                    return Align(crop,.684f,.19f);
                case 15:
                    return Align(crop,.587f,.61f);
                case 10:
                    return Align(crop,.634f,.33f);
                case 12:
                    return crop.width<1f ? Align(crop,.694f,.5f) : LoadingCrop(crop,true);
                case 5:
                    return crop.width<1f ? Align(crop,.668f,.5f) : LoadingCrop(crop,true);
                case 9:
                    return crop.width<1f ? Align(crop,.781f,.5f) : LoadingCrop(crop,true);
                case 11:
                    return crop.width<1f ? Align(crop,.796f,.5f) : LoadingCrop(crop,true);
                case 7: return Region(crop,new Vector3(855,171,1490),new Vector3(438,257,2096),new Vector3(5,250,2120),216f/181f);
                case 6: return crop.height>=1f ? LoadingCrop(crop,true) : InsetCard(crop, 374f, 284f, 2072f);
                default: return LoadingCrop(crop,true);
            }
        }
        static Rect InsetCard(Rect crop, float x, float y, float width)
        {
            float k = Mathf.SmoothStep(1f, width/2560f, Mathf.InverseLerp(.99f,.79f,crop.height));
            float w = k*crop.width, h = k*crop.height;
            return Align(new Rect(0f,0f,w,h), x/Mathf.Max(1f,2560f-width), y/Mathf.Max(1f,1440f-width*3f/7f));
        }

        // Keep the crossing in sight as the camera rises past the flag bar.
        // Derive the easing from decoded time, so pauses and looping do not drift.
        float Crossing(float from=129, float to=236, float start=125, float end=210)
        {
            float sample = Player && Player.isPrepared && Player.clip==selectedCut
                ? (float)Player.time*30f : 0f;
            return Mathf.SmoothStep(from,to,Mathf.InverseLerp(start,end,sample))/258f;
        }

        internal Rect FilmCrop(Rect crop)
        {
            if (!selectedCut) return crop;
            // Follow the Red jeep past the planet list for the first two seconds.
            if (Level=="L01" && selectedCut==redCut && crop.width<1f)
                return Align(crop,Crossing(41.28f,129f,0f,60f),.5f);
            if (Level=="L03" && selectedCut==redCut) return Align(crop,.5f,.17f);
            if (Level=="L04" && selectedCut==blueCut) return Align(crop,.5f,.10f);
            if (Level=="L04" && selectedCut==redCut)
            {
                // Start on the double volley, drift back to the red cockpit.
                float left=Crossing(224.46f,129f,83f,136.5f);
                crop.x=Mathf.Min(553f/3840f,left*Mathf.Max(0f,1f-crop.width));
                return crop;
            }
            // These two Red cuts coexist with the original home rotation.
            if (!HasMissionStill && !(selectedCut==redCut && (Level=="L16" || Level=="L18"))) return crop;
            switch (Composition(selectedCut==blueCut))
            {
                case -5:
                {
                    float top = Mathf.Lerp(.23f,.48f,Mathf.InverseLerp(.845f,.645f,crop.height));
                    return Align(crop,.5f,Mathf.Lerp(top,.59f,Mathf.InverseLerp(.645f,.424f,crop.height)));
                }
                case 5: return Align(crop, .5f, 103f / 258f);
                case -6: return Align(crop, .5f, Crossing(105,236));
                case 6: return Align(crop, 441f/480f, 129f / 258f);
                case -7: return Align(crop, .5f, Crossing(100f,164f,158.5f,253f));
                case 7: return Align(crop, 339f/480f, .5f);
                case -8: return Align(crop, .955f, Crossing(92f,164f,78.5f,165f));
                case 8: return Align(crop, 386f/480f, 129f / 258f);
                // Keep the rightmost advancing heavy above the third objective on
                // wide screens. Blue keeps its fort flag above the action.
                case -9: return Align(crop,.5f,Crossing(137f,194.8f,146.5f,225f));
                case 9: return Align(crop,.5f,.10f);
                case 11: return Align(crop, 395f/480f, .5f);
                case -12: return Align(crop, .5f, 176f / 258f);
                case 12: return Align(crop, 280f/480f, 64f / 258f);
                case -10:
                {
                    float top = Mathf.Lerp(.04f,99f/258f,Mathf.InverseLerp(.84f,.74f,crop.height));
                    return Align(crop,.5f,Mathf.Lerp(top,.54f,Mathf.InverseLerp(.645f,.424f,crop.height)));
                }
                case 10: return Align(crop,408f/480f,Crossing(138f,88f,0f,90f));
                case 19:
                    // Travel from the Blue fort towards the contested right bridge.
                    return crop.width<1f
                        ? Align(crop,Crossing(.26f*258f,.79f*258f,11f,110f),.5f)
                        : Align(crop,.5f,Crossing(.99f*258f,166f,0f,85f));
                case -13:
                {
                    // Let the battle descend from the pond to the road in the
                    // exposed part of the window. Only pan inside the source.
                    float t = Player && Player.isPrepared && Player.clip==selectedCut
                        ? Mathf.Clamp01((float)Player.time*(60f/580f)) : 0f;
                    float h=2160f*crop.height;
                    float headroom=Mathf.Max(1f,2160f-h);
                    float follow=Mathf.Lerp(t,Mathf.SmoothStep(0f,1f,t),.16f);
                    // In the shorter ultrawide window, reach the crossing
                    // just before the Jeep is hit. Ease back to the same end.
                    float wide=Mathf.Clamp01((1955f-h)/561f);
                    float pickUp=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(216f,354f,t*580f))*wide;
                    float centre=Mathf.Lerp(838f+545f*follow,1324f+59f*Mathf.InverseLerp(354f,580f,t*580f),pickUp);
                    float top=(centre-.57213f*h)/headroom;
                    return Align(crop, Mathf.SmoothStep(.62f,.20f,t),top);
                }
                case 13: return Align(crop, 308f/480f, .5f);
                case -14: return Align(crop, .5f, 152f / 258f);
                case 14: return Align(crop, 280f/480f, 109f / 258f);
                case -15: return Align(crop, .5f, Crossing(166,217,155,235));
                case -16: return JungleLanding(crop,true);
                case -20: return QuayLanding(crop);
                case 15: return Align(crop, 301f/480f, 77f / 258f);
                // Keep the Red heavy in the 4:3 window as the walkers exchange fire.
                case -18: return crop.width<1f ? Align(crop,Crossing(129f,68.37f,190.5f,267.5f),.5f) : crop;
                default: return crop;
            }
        }

        int Composition(bool blue)
        {
            if (Level==null || Level.Length!=3 || Level[0]!='L') return 0;
            int number = (Level[1]-'0')*10 + Level[2]-'0';
            return blue ? number : -number;
        }
    }
}

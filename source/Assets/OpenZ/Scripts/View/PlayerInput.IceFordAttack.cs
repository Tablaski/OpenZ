using OpenZ.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OpenZ
{
                 
                                                                                                                                                
                                                                                                                              
                                                                                                                                     
                                                                                                                                         
                                                                                                                                            
                                             
                  
    public partial class PlayerInput
    {
        /// <summary>The world the line was printed for, held weakly: a finished match's world is not kept alive by this note.</summary>
        static readonly System.WeakReference<ZWorld> iceFordNoted = new System.WeakReference<ZWorld>(null);
        static readonly System.WeakReference<ZWorld> iceFordBurnNoted = new System.WeakReference<ZWorld>(null);   // kit l10_ford_burn

                                                                                                                                               
                                                                                                                                              
        void IceFordClick(ZObject u, int x, int y, bool ctrl, ref ZWaypoint wp)
        {
            if (!ctrl || W == null || u == null) return;
            int k = W.IceFordAttackSlabAt(x, y);
            if (k < 0) return;
            wp.mode = WpMode.Attack; wp.refId = ZWorld.IceFordAttackRef(k);
            if (ZWorld.IceFordBurn && u.PyroBurnShooter && !(iceFordBurnNoted.TryGetTarget(out var wasB) && ReferenceEquals(wasB, W)))
            {   // kit l10_ford_burn: once per match, at the first Pyro on a ford
                iceFordBurnNoted.SetTarget(W);
                var sl = W.IceSlabs[k];
                Debug.Log($"[OpenZ ford burn] Pyros burn a ford (Ctrl attack): switch IceFordBurn={ZWorld.IceFordBurn}, slab {k} (id {sl.Id}, tiles {sl.Tiles.Count}, strength {sl.Strength}, stage {sl.Stage}), burnable {W.IceFordBurnable(k)}, wear {ZWorld.IceFordBurnWearPerShot} a shot, floor {ZWorld.IceFordBurnFloor}");
            }
            if (iceFordNoted.TryGetTarget(out var was) && ReferenceEquals(was, W)) return;
            iceFordNoted.SetTarget(W);
            Debug.Log($"[OpenZ ford attack] N39 Ctrl force attack on a ford: switch IceFordAttack={ZWorld.IceFordAttack}, slab {k}, slabs {W.IceSlabs.Count}");
        }

        /// <summary>OpenZCursors.Decide, nothing hovered: Ctrl over a whole ford shows the bridge's cursor: ATTACK, or NO when no selected unit can
        /// attack it (it needs explosives; kit l10_ford_burn: or a Pyro of the player's while the slab can still burn). Null: not a ford (the
        /// cursor as before).</summary>
        public string IceFordCursor(Vector2 mp, bool canAttack, bool explosives)
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.ctrlKey.isPressed || W == null || !ZWorld.IceFordAttack || !W.IceLive) return null;
            if (!game.GroundPoint(Cam.ScreenPointToRay(mp), out var gp)) return null;
            var p = ZGame.WorldToPx(gp);
            int k = W.IceFordAttackSlabAt(p.x, p.y);
            if (k < 0) return null;
            if (canAttack && explosives) return "attack";
            return IceFordPyroSelected(k) ? "attack" : "nono";
        }

        /// <summary>Kit l10_ford_burn: a selected unit of the player's flames with a Pyro's weapon and slab k can still burn.</summary>
        bool IceFordPyroSelected(int k)
        {
            if (!ZWorld.IceFordBurn || !W.IceFordBurnable(k)) return false;
            for (int i = 0; i < Selection.Count; i++)
            {
                var u = Selection[i];
                if (u != null && !u.Destroyed && Mine(u.Owner) && u.PyroBurnShooter && u.CanAttack()) return true;
            }
            return false;
        }
    }
}

using System.Collections.Generic;
using OpenZ.Sim;

namespace OpenZ
{
                 
                                                                                                                                     
                                                                                                                                      
                                           
                                                                                                                                 
                                                                                                                          
                                                                                                                                      
                                                                                                        
                                                                                                                                       
                                       
                                                                                                                                        
                  
    public static class OzHeroPair
    {
        static bool Live(ZObject o) => o != null && !o.Destroyed && o.KillAt < 0;

        /// <summary>The live robots of u's squad that are members of u's hero kind, u first (empty when u is not a live hero).</summary>
        public static List<ZObject> Mates(ZObject u)
        {
            var l = new List<ZObject>();
            if (u == null || !u.IsHero || !Live(u)) return l;
            l.Add(u);
            var lead = u.Leader ?? u;
            if (lead != u && lead.IsHero && lead.Hero == u.Hero && Live(lead)) l.Add(lead);
            foreach (var m in lead.Minions)
                if (m != null && m != u && m.IsHero && m.Hero == u.Hero && Live(m) && !l.Contains(m)) l.Add(m);
            return l;
        }

        /// <summary>How many different members of u's kind are in u's squad (u included; 0 = not a live hero).</summary>
        public static int MembersHere(ZObject u)
        {
            var seen = new HashSet<int>();
            foreach (var m in Mates(u)) seen.Add(m.HeroMember);
            return seen.Count;
        }

        /// <summary>Every member of u's kind is in u's squad on the map.</summary>
        public static bool Together(ZObject u) => u != null && u.IsHero && MembersHere(u) >= u.Hero.Members.Length;

                                                                                   
        public static string MemberName(ZHeroKind k, int member) =>
            k != null && k.Members != null && member >= 0 && member < k.Members.Length ? k.Members[member].ToUpperInvariant() : null;

        /// <summary>u's name: the kind's while together, else his own; null for a robot that is not a hero.</summary>
        public static string NameOf(ZObject u)
        {
            if (u == null || !u.IsHero) return null;
            return Together(u) ? u.Hero.Name : Joined(u.Hero, Members(Mates(u)), u.HeroMember);
        }

                                                                                                                                              
        public static string PictureKey(ZObject u)
        {
            if (u == null || !u.IsHero) return null;
            return Together(u) || u.HeroMemberName == null ? KindKey(u.Hero) : u.HeroMemberName;
        }

                                                                                                     
        public static string KindKey(ZHeroKind k) => k == null ? null : k.Id.Replace("_", "");

                                                                                                                                        
                                                                                                           
        public static string CrewName(ZObject v, bool passengers)
        {
            if (v == null) return null;
            var seats = passengers ? v.HeroPassengerSeats : v.HeroDriverSeats; int n = passengers ? v.Passengers.Count : v.Drivers.Count;
            if (seats == null) return null;
            ZHeroKind k = null; var here = new List<int>();
            for (int i = 0; i < n && i < seats.Count; i++)
            {
                var s = seats[i]; if (s == null || s.Kind == null) continue;
                if (k == null) k = s.Kind;
                if (s.Kind == k && !here.Contains(s.Member)) here.Add(s.Member);
            }
            if (k == null) return null;
            return here.Count >= k.Members.Length ? k.Name : Joined(k, here, -1);
        }

        static List<int> Members(List<ZObject> l) { var r = new List<int>(); foreach (var o in l) if (!r.Contains(o.HeroMember)) r.Add(o.HeroMember); return r; }

                                                                                                                        
        static string Joined(ZHeroKind k, List<int> members, int fallback)
        {
            var names = new List<string>();
            for (int i = 0; i < k.Members.Length; i++) if (members.Contains(i)) names.Add(MemberName(k, i));
            if (names.Count == 0) { var f = MemberName(k, fallback); return f ?? k.Name; }
            return string.Join(" & ", names);
        }
    }
}

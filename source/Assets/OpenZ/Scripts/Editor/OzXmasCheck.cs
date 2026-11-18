// OpenZ (GPL-3.0) - version 1.6, kit xmas16_trees: the small test of the Christmas date rule and the state of the trees, on a menu.
using UnityEditor;
using UnityEngine;

namespace OpenZ.EditorTools
{
    public static class OzXmasCheck
    {
        [MenuItem("OpenZ/Checks/1.6 Christmas trees: date test and state")]
        public static string Run()
        {
            string s = "[OzXmas] " + OzXmas.DateSelfTest() + "\n" + OzXmas.Report();
            Debug.Log(s); return s;
        }
    }
}

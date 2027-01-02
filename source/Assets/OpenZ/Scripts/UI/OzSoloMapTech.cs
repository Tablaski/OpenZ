using System;
using System.Linq;
using OpenZ.Multiplayer;
using OpenZ.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OpenZ
{
    public sealed class OzSoloMapTech : MonoBehaviour
    {
        public const string Label = "TECH LEVEL";
        internal const string Preference = "oz_solo_map_tech_v1";
        static readonly string[] Levels = { "—", "I", "II", "III", "IV", "V", "VI" };
        static OzSoloMapTech instance;
        static int closedFrame = -1;
        internal static bool CapturesInput => instance || closedFrame == Time.frameCount;

        [Serializable] sealed class SavedSettings { public Selection[] maps; }
        [Serializable] internal sealed class Selection
        {
            public string Map;
            public int Vehicle, Robot, Fort;
            // Older saves only stored the vehicle override.
            public int FortSetting => Fort > 0 ? Fort : Vehicle;

            public void SetVehicle(int value, int original, int originalFort)
            {
                int previous = Vehicle == 0 ? original : Vehicle;
                int next = value == 0 ? original : value;
                int currentFort = FortSetting == 0 ? originalFort : FortSetting;
                Vehicle = value;
                if (originalFort > 0) Fort = next > previous ? Math.Max(currentFort, next) : currentFort;
            }
            public bool Native;
        }

        Selection selection;
        string mapName;
        (int Vehicles, int Robots, int Fort) mapTech;
        RectTransform sheet;

        static Selection[] Load()
        {
            try
            {
                return JsonUtility.FromJson<SavedSettings>(PlayerPrefs.GetString(Preference, ""))?.maps ?? Array.Empty<Selection>();
            }
            catch (ArgumentException) { return Array.Empty<Selection>(); }
        }

        internal static Selection Read(string map) =>
            Load().FirstOrDefault(entry => entry?.Map == map && entry.Vehicle >= 0 && entry.Vehicle <= 6 &&
                entry.Robot >= 0 && entry.Robot <= 6) ?? new Selection { Map = map };

        internal static void Show(string id)
        {
            if (instance || DuelRuntime.Active) return;
            var converted = OzAiMapCatalog.Find(id);
            string name = converted?.Solo == true ? converted.Name : Array.Find(OzLevelDef.All, level => level.Id == id)?.Name;
            if (name == null) return;
            var go = new GameObject("Solo factory technology", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = 5 };
            instance = go.AddComponent<OzSoloMapTech>();
            instance.selection = Read(id);
            instance.mapName = name;
            instance.mapTech = DuelMenus.ReadMapTech(id);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1150;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;
            if (!EventSystem.current)
            {
                var input = new GameObject("Factory technology input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                input.transform.SetParent(go.transform, false);
                input.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            instance.Build();
        }

        void Save()
        {
            var maps = Load().Where(entry => entry != null && entry.Map != selection.Map);
            if (selection.Native || selection.Vehicle != 0 || selection.Robot != 0 || selection.Fort != 0) maps = maps.Append(selection);
            PlayerPrefs.SetString(Preference, JsonUtility.ToJson(new SavedSettings { maps = maps.ToArray() }));
            PlayerPrefs.Save();
            Build();
        }

        void Build()
        {
            if (sheet) { sheet.gameObject.SetActive(false); Destroy(sheet.gameObject); }
            sheet = Hud.Node("Factory technology sheet", transform);
            sheet.Fill();
            var shade = Hud.Img(sheet, "Shade", new Color(0, 0, 0, .86f));
            shade.rectTransform.Fill();
            shade.raycastTarget = true;
            var panel = Hud.Node("Factory technology", sheet);
            panel.TL(510, 292, 900, 496);
            var background = Hud.Img(panel, "Background", OzUi.GM950);
            background.rectTransform.Fill();
            Hud.Plate(panel, "lg", 0, OzForkOptions.Accent);
            Hud.Label(panel, "Title", Label + " · " + mapName, 24, OzForkOptions.Accent).At(30, 24);
            AddButton(panel, "CLOSE", 714, 15, 155, Close);
            Hud.Label(panel, "Original", "ORIGINAL", 16, OzUi.Muted).At(352, 89);
            Hud.Label(panel, "Map setting", "MAP SETTING", 16, OzUi.Muted).At(574, 89);
            AddRow("VEHICLE FACTORIES", "vehicle_factory", 120, mapTech.Vehicles, selection.Vehicle,
                value => selection.SetVehicle(value, mapTech.Vehicles, mapTech.Fort));
            AddRow("ROBOT FACTORIES", "robot_factory", 180, mapTech.Robots, selection.Robot, value => selection.Robot = value);
            AddRow("FORT TECH", "fort_front", 240, mapTech.Fort, selection.FortSetting,
                value => selection.Fort = value == 0 && selection.Vehicle != 0 ? mapTech.Fort : value);
            AddButton(panel, selection.Native ? "DIFFICULTY TECH BONUS · OFF" : "DIFFICULTY TECH BONUS · ON",
                30, 307, 410, () => { selection.Native = !selection.Native; Save(); });
            Hud.Label(panel, "Bonus on help", "With the bonus ON, your factories and fort gain 5 levels on Easy or 2 on Medium.", 17, OzUi.Muted).At(30, 360);
            Hud.Label(panel, "Bonus off help", "Hard, Mayhem and OFF use the map tech levels shown above.", 17, OzUi.Muted).At(30, 384);
            AddButton(panel, "RESTORE ORIGINAL TECH", 30, 418, 410, () =>
            { selection.Vehicle = selection.Robot = selection.Fort = 0; Save(); });
            AddButton(panel, "MAX LEVELS", 460, 418, 410, () =>
            {
                selection.Vehicle = mapTech.Vehicles > 0 ? 6 : 0;
                selection.Robot = mapTech.Robots > 0 ? 6 : 0;
                selection.Fort = mapTech.Fort > 0 ? 6 : 0;
                Save();
            });
            Hud.Label(panel, "Restore help", "Restores this map's original factory and fort levels and keeps your bonus setting.", 17, OzUi.Muted).At(30, 467);

            void Level(string name, string producer, int level, int x, int y, Color color)
            {
                Hud.Label(panel, name, Levels[level], 20, color).At(x, y + 21, OzH.C, true, 80);
                if (level == 0) return;

                var hit = Hud.Img(panel, name + " hover", Color.clear);
                hit.rectTransform.TL(x - 40, y, 80, 43);
                hit.raycastTarget = true;
                var events = hit.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                RectTransform tip = null;
                enter.callback.AddListener(_ =>
                {
                    if (!tip)
                    {
                        tip = Hud.Node(name + " production", panel);
                        tip.TL(0, 508, 900, 164);
                        var back = Hud.Img(tip, "Background", OzUi.GM950);
                        back.rectTransform.Fill();
                        back.raycastTarget = false;
                        Hud.Label(tip, "Level", name.ToUpperInvariant() + " · " + Levels[level], 18, OzUi.Amber).At(22, 14);
                        var units = ZBuildLists.For(producer, level - 1).Select(unit => UnitInfo.Name(unit));
                        Hud.Label(tip, "Base production", string.Join(", ", units), 17, OzUi.Ink).Body(22, 49, 856);
                    }
                    tip.gameObject.SetActive(true);
                });
                exit.callback.AddListener(_ => { if (tip) tip.gameObject.SetActive(false); });
                events.triggers.Add(enter);
                events.triggers.Add(exit);
            }

            void AddRow(string name, string producer, int y, int original, int setting, Action<int> change)
            {
                int active = setting == 0 ? original : setting;
                Hud.Label(panel, name, name, 18, OzUi.Ink).At(30, y + 9);
                Level("Original " + name, producer, original, 378, y, OzUi.Muted);
                Level("Active " + name, producer, active, 632, y, OzForkOptions.Accent);
                AddButton(panel, "−", 540, y, 46, () => Set(active - 1), active > 1);
                AddButton(panel, "+", 678, y, 46, () => Set(active + 1), active > 0 && active < 6);
                void Set(int value) { change(value == original ? 0 : value); Save(); }
            }
        }

        static void AddButton(RectTransform panel, string text, int x, int y, int width, Action action, bool enabled = true)
        {
            var button = HudButton.Make(panel, text, text, new Vector2(width, 43), HudButtonKind.Large, 17);
            button.Rt.TL(x, y, width, 43);
            button.Bg.raycastTarget = true;
            var control = button.Rt.gameObject.AddComponent<Button>();
            control.targetGraphic = button.Bg;
            control.interactable = enabled;
            control.onClick.AddListener(() => action());
        }

        void Update() { if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close(); }
        void Close() { instance = null; closedFrame = Time.frameCount; gameObject.SetActive(false); Destroy(gameObject); }
        void OnDestroy() { if (instance == this) instance = null; }
    }
}

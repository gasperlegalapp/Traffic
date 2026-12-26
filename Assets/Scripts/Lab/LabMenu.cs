using System.Collections.Generic;
using Traffic.Sim;
using Traffic.Ui;
using UnityEngine;

namespace Traffic.Lab
{
    /// <summary>
    /// The screens before and around the game: the title, with a town going about its day
    /// behind it; the lists of puzzles and of test tracks; the settings; and the pause menu.
    /// The player asked for "a menu screen when you start the game, like a nice little
    /// background, like an animation, something that oversells the game", with the name at the
    /// top and the items centered: Build your own world first, then Puzzles, then Settings.
    /// None of this has been seen in Unity by its author.
    /// </summary>
    public sealed partial class LabApp
    {
        private enum Page { Title, Puzzles, Tracks, Settings, Paused, Game }

        private Page page = Page.Title;
        /// <summary>Where Back goes from the settings: the title, or the pause menu.</summary>
        private Page settingsFrom = Page.Title;
        private int settingsTab;
        private Vector2 settingsScroll;
        /// <summary>The thing whose key is being set: the next key pressed is taken for it. -1 for none.</summary>
        private int binding = -1;
        /// <summary>The sizes the screen offers, and which is shown on the settings page (it is put in force with Apply).</summary>
        private List<Vector2Int> sizes;
        private int sizeIndex = -1;
        private float pendingUi = -1;
        private bool effectsMoved;
        /// <summary>The kind of window picked on the settings page, which Apply puts in force with the size.</summary>
        private int pendingWindow;
        private GUIStyle titleStyle, taglineStyle, menuButton, menuButtonMain, menuTitle, menuNote, rowLabel, rowCenter, keyButton, keyButtonOn, statName, statValue, statSub;

        /// <summary>True while the game itself is not on screen: no toolbar, no clicks on the map.</summary>
        private bool InMenu => page != Page.Game;
        /// <summary>True while the world is the town behind the title, and not anything the player has opened.</summary>
        private bool Backdrop => mapIndex < 0;

        private void BuildMenuStyles()
        {
            titleStyle = new GUIStyle(label) { fontSize = 84, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            titleStyle.normal.textColor = Color.white;
            taglineStyle = new GUIStyle(label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            taglineStyle.normal.textColor = MeshKit.Hex(0xd5dee3);
            menuButton = new GUIStyle(button) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            menuButtonMain = new GUIStyle(buttonOn) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            menuTitle = new GUIStyle(label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            menuNote = new GUIStyle(hint) { fontSize = 13, alignment = TextAnchor.UpperLeft };
            rowLabel = new GUIStyle(label) { fontSize = 15, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            rowCenter = new GUIStyle(rowLabel) { alignment = TextAnchor.MiddleCenter };
            keyButton = new GUIStyle(button) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            keyButtonOn = new GUIStyle(buttonOn) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            // The readouts along the top: each on one line, however little room there is.
            statName = new GUIStyle(heading) { wordWrap = false, clipping = TextClipping.Overflow };
            statValue = new GUIStyle(big) { wordWrap = false, clipping = TextClipping.Overflow };
            statSub = new GUIStyle(sub) { wordWrap = false, clipping = TextClipping.Overflow };
        }

        // ------------------------------------------------------------ the town behind the title

        /// <summary>
        /// A small town for the title to stand in front of: streets and an avenue, homes, shops
        /// and works, with its people driving to and fro. It is built with the game's own tools,
        /// so it shows what the game makes.
        /// </summary>
        private static EditableMap TitleTown()
        {
            var map = new EditableMap();
            double sq = EditableMap.ZoneSquare;
            RoadType street = RoadType.ById("s2"), avenue = RoadType.ById("a4");
            const int half = 12;
            for (int k = -half; k <= half; k += 8)
            {
                RoadType kind = k == -4 ? avenue : street;
                map.TryAdd(new Vec(-half * sq - 60, k * sq), new Vec(half * sq + 60, k * sq), kind, true);
                map.TryAdd(new Vec(k * sq, -half * sq - 60), new Vec(k * sq, half * sq + 60), kind, true);
            }
            map.SetZone(-half + 1, -half + 1, -half + 8, half - 1, ZoneKind.Residential);
            map.SetZone(-half + 9, -half + 1, half - 9, half - 1, ZoneKind.Commercial);
            map.SetZone(half - 8, -half + 1, half - 1, half - 1, ZoneKind.Industrial);
            // A town that has been lived in for a while: built up most in the middle, and less toward its edges
            // (every lot starts low and builds up as the traffic runs, and nothing grows behind the title).
            map.Lots();
            foreach (Lot lot in map.Built)
            {
                int far = System.Math.Max(System.Math.Abs(lot.I), System.Math.Abs(lot.J));
                int built = far <= 4 ? 2 : far <= 8 ? 1 : 0;
                if (built > 0 && lot.Seed % 3 == 0) built--;
                // Homes stay as they start: each step up brings cars, and this town is kept quiet. (Measured with its homes a
                // step up: 96 cars for 75, and now and then a car easing through another in a locked junction.)
                if (lot.Kind == ZoneKind.Residential) built = 0;
                map.SetLevel(lot.I, lot.J, built);
            }
            return map;
        }

        /// <summary>Show the title, with the town behind it.</summary>
        private void ShowTitle()
        {
            page = Page.Title;
            binding = -1;
            held.Clear();
            mapIndex = -1;
            level = null;
            building = false;
            paused = false;
            speed = 1;
            StopDrawing();
            World town;
            try
            {
                EditableMap map = TitleTown();
                town = map.ToWorld();
                town.Lots = map.Lots(town.ZonedSquares);
                town.Doors = Driveways.Find(town);
            }
            catch (System.Exception)
            {
                // The town is only a backdrop: if it cannot be built, one of the test tracks stands in.
                town = Maps.All[2].Build();
            }
            StartWorld(town);
            Sim.UseRoutes = true;
            // Enough coming and going that there is always somebody on the move, and not so much that the town jams: with
            // these, and the little traffic from outside that Update lets in, about 50 vehicles are out at once, one in seven
            // is standing at a stop sign, and twenty minutes went by without a crash (measured outside Unity).
            Sim.HomeStay = 300;
            Sim.AwayStay = 200;
            Sim.Settle();
            SpawnCars(20);
            Fit();
            dist *= 0.5f;
            tilt = 0.95f;
            yaw = 0.5f;
        }

        /// <summary>From a menu into the game.</summary>
        private void Enter(System.Action load)
        {
            later = () =>
            {
                FaceNorth();
                load();
                page = Page.Game;
                held.Clear();
            };
        }

        private void OpenPause()
        {
            later = () =>
            {
                page = Page.Paused;
                held.Clear();
                // A road half drawn is still there on coming back to the game.
                pen.LetGoOfTheRest();
            };
        }

        /// <summary>Put the shadows as the quality chosen says. The rest of it is in GameSettings.Apply.</summary>
        private void ApplyQuality()
        {
            GameSettings.Apply();
            if (sun != null) sun.shadows = GameSettings.Quality == GameSettings.Low ? LightShadows.None : LightShadows.Soft;
            shadowReach = -1;
        }

        // ------------------------------------------------------------ drawing the menus

        private void DrawMenu(float w, float h, Event e)
        {
            if (titleStyle == null) BuildMenuStyles();
            // The picture behind is darkened so the words stand out: a little for the title, more for a page of settings.
            if (e.type == EventType.Repaint)
            {
                GUI.color = new Color(0.02f, 0.05f, 0.07f, page == Page.Title ? 0.38f : 0.62f);
                GUI.DrawTexture(new Rect(0, 0, w, h), white);
                GUI.color = Color.white;
            }
            // A key being set takes the next key pressed, whatever it is; Esc gives up.
            if (binding >= 0 && e.type == EventType.KeyDown && e.keyCode != KeyCode.None)
            {
                if (e.keyCode != KeyCode.Escape && !GameSettings.Fixed(e.keyCode))
                {
                    GameSettings.Bind((Act)binding, e.keyCode);
                    ShowKeyCaps();
                }
                binding = -1;
                e.Use();
                return;
            }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                if (page == Page.Puzzles || page == Page.Tracks) later = () => page = Page.Title;
                else if (page == Page.Settings) later = LeaveSettings;
                else if (page == Page.Paused) later = () => page = Page.Game;
                e.Use();
                return;
            }
            switch (page)
            {
                case Page.Title: DrawTitle(w, h); break;
                case Page.Puzzles: DrawPuzzles(w, h); break;
                case Page.Tracks: DrawTracks(w, h); break;
                case Page.Settings: DrawSettings(w, h); break;
                case Page.Paused: DrawPaused(w, h); break;
            }
        }

        /// <summary>The name of the game across the top, with a shadow under it so it reads over anything.</summary>
        private void DrawName(float w, float y, float size)
        {
            titleStyle.fontSize = Mathf.RoundToInt(size);
            var at = new Rect(0, y, w, size * 1.2f);
            titleStyle.normal.textColor = new Color(0, 0, 0, 0.45f);
            GUI.Label(new Rect(at.x + 3, at.y + 4, at.width, at.height), "T R A F F I C", titleStyle);
            titleStyle.normal.textColor = Color.white;
            GUI.Label(at, "T R A F F I C", titleStyle);
        }

        /// <summary>A column of buttons in the middle of the screen, left to right and top to bottom. Returns the one pressed, or -1.</summary>
        private int Column(float w, float h, float top, string[] names, int main, float width = 380, float tall = 58)
        {
            const float gap = 12;
            float total = names.Length * tall + (names.Length - 1) * gap;
            float y = Mathf.Max((h - total) / 2, top);
            int pressed = -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (GUI.Button(new Rect((w - width) / 2, y + i * (tall + gap), width, tall), names[i], i == main ? menuButtonMain : menuButton)) pressed = i;
            }
            if (pressed >= 0) sound.Ui("menu");
            return pressed;
        }

        private void DrawTitle(float w, float h)
        {
            float size = Mathf.Min(84, w / 12);
            float nameTop = Mathf.Max(24, h * 0.09f);
            DrawName(w, nameTop, size);
            GUI.Label(new Rect(0, nameTop + size * 1.25f, w, 24), "Build the roads.  Zone the town.  Keep it moving.", taglineStyle);
            int pick = Column(w, h, nameTop + size * 1.25f + 44, new[] { "Build your own world", "Puzzles", "Test tracks", "Settings", "Quit" }, 0);
            if (pick == 0) Enter(LoadOwnMap);
            else if (pick == 1) later = () => page = Page.Puzzles;
            else if (pick == 2) later = () => page = Page.Tracks;
            else if (pick == 3) OpenSettings(Page.Title);
            else if (pick == 4) Quit();
        }

        private void DrawPuzzles(float w, float h)
        {
            GUI.Label(new Rect(0, Mathf.Max(20, h * 0.08f), w, 44), "Puzzles", menuTitle);
            var names = new string[Levels.All.Length + 1];
            for (int i = 0; i < Levels.All.Length; i++) names[i] = (i + 1) + ".  " + Levels.All[i].Name;
            names[Levels.All.Length] = "Back";
            int pick = Column(w, h, Mathf.Max(20, h * 0.08f) + 64, names, -1, 420, 52);
            if (pick == Levels.All.Length) later = () => page = Page.Title;
            else if (pick >= 0) Enter(() => LoadLevel(pick));
        }

        private void DrawTracks(float w, float h)
        {
            GUI.Label(new Rect(0, Mathf.Max(20, h * 0.08f), w, 44), "Test tracks", menuTitle);
            var names = new string[Maps.All.Length + 1];
            for (int i = 0; i < Maps.All.Length; i++) names[i] = Maps.All[i].Name;
            names[Maps.All.Length] = "Back";
            int pick = Column(w, h, Mathf.Max(20, h * 0.08f) + 64, names, -1, 420, 52);
            if (pick == Maps.All.Length) later = () => page = Page.Title;
            else if (pick >= 0)
            {
                Enter(() =>
                {
                    LoadMap(pick);
                    Toast(Maps.All[pick].Name + ": " + Maps.All[pick].Blurb + ".");
                });
            }
        }

        private void DrawPaused(float w, float h)
        {
            GUI.Label(new Rect(0, Mathf.Max(20, h * 0.12f), w, 44), "Paused", menuTitle);
            int pick = Column(w, h, Mathf.Max(20, h * 0.12f) + 64, new[] { "Back to the game", "Settings", "Main menu", "Quit" }, 0);
            if (pick == 0) later = () => page = Page.Game;
            else if (pick == 1) OpenSettings(Page.Paused);
            else if (pick == 2) later = ShowTitle;
            else if (pick == 3) Quit();
        }

        private static void Quit()
        {
            Application.Quit();
        }

        // ------------------------------------------------------------ settings

        private void OpenSettings(Page from)
        {
            later = () =>
            {
                settingsFrom = from;
                page = Page.Settings;
                binding = -1;
                sizes = GameSettings.Sizes();
                sizeIndex = sizes.IndexOf(new Vector2Int(Screen.width, Screen.height));
                if (sizeIndex < 0) sizeIndex = sizes.Count - 1;
                pendingUi = GameSettings.UiScale;
                pendingWindow = GameSettings.Window;
            };
        }

        private void LeaveSettings()
        {
            binding = -1;
            GameSettings.Save();
            page = settingsFrom;
        }

        /// <summary>A row of buttons of which one is chosen. Returns the choice.</summary>
        private int Choice(string name, string[] options, int chosen)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(34));
            GUILayout.Label(name, rowLabel, GUILayout.Width(190), GUILayout.Height(34));
            for (int i = 0; i < options.Length; i++)
            {
                if (GUILayout.Button(options[i], i == chosen ? keyButtonOn : keyButton, GUILayout.Height(32), GUILayout.MinWidth(74)) && i != chosen)
                {
                    chosen = i;
                    sound.Ui("click");
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            return chosen;
        }

        private float Volume(string name, float v)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(34));
            GUILayout.Label(name, rowLabel, GUILayout.Width(190), GUILayout.Height(34));
            GUILayout.BeginVertical();
            GUILayout.Space(12);
            v = GUILayout.HorizontalSlider(v, 0, 1, GUILayout.Width(300));
            GUILayout.EndVertical();
            GUILayout.Label(Mathf.RoundToInt(v * 100) + "%", rowLabel, GUILayout.Width(60), GUILayout.Height(34));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            return v;
        }

        private void DrawSettings(float w, float h)
        {
            float wide = Mathf.Min(760, w - 40), tall = Mathf.Min(640, h - 40);
            var card = new Rect((w - wide) / 2, (h - tall) / 2, wide, tall);
            Card(card, 20);
            GUI.Label(new Rect(card.x, card.y + 14, card.width, 40), "Settings", menuTitle);
            string[] tabs = { "Display", "Sound", "Controls" };
            float tabWide = 150, tabsLeft = card.x + (card.width - tabs.Length * tabWide - (tabs.Length - 1) * 8) / 2;
            for (int i = 0; i < tabs.Length; i++)
            {
                if (GUI.Button(new Rect(tabsLeft + i * (tabWide + 8), card.y + 66, tabWide, 36), tabs[i], i == settingsTab ? keyButtonOn : keyButton) && i != settingsTab)
                {
                    int pick = i;
                    sound.Ui("click");
                    later = () =>
                    {
                        settingsTab = pick;
                        binding = -1;
                        settingsScroll = Vector2.zero;
                    };
                }
            }
            var inside = new Rect(card.x + 28, card.y + 120, card.width - 56, card.height - 120 - 70);
            GUILayout.BeginArea(inside);
            if (settingsTab == 0) DisplaySettings();
            else if (settingsTab == 1) SoundSettings();
            else ControlSettings(inside);
            GUILayout.EndArea();
            if (GUI.Button(new Rect(card.x + (card.width - 220) / 2, card.yMax - 58, 220, 44), "Back", menuButton))
            {
                sound.Ui("menu");
                later = LeaveSettings;
            }
        }

        private void DisplaySettings()
        {
            pendingWindow = Choice("Window", GameSettings.WindowNames, pendingWindow);
            // The size: one step down, what it is, one step up, and a button to put it in force.
            GUILayout.BeginHorizontal(GUILayout.Height(34));
            GUILayout.Label("Resolution", rowLabel, GUILayout.Width(190), GUILayout.Height(34));
            if (GUILayout.Button("<", keyButton, GUILayout.Width(40), GUILayout.Height(32))) sizeIndex = Mathf.Max(0, sizeIndex - 1);
            Vector2Int size = sizes[Mathf.Clamp(sizeIndex, 0, sizes.Count - 1)];
            GUILayout.Label(size.x + " x " + size.y, rowCenter, GUILayout.Width(130), GUILayout.Height(34));
            if (GUILayout.Button(">", keyButton, GUILayout.Width(40), GUILayout.Height(32))) sizeIndex = Mathf.Min(sizes.Count - 1, sizeIndex + 1);
            bool changed = pendingWindow != GameSettings.Window || size.x != Screen.width || size.y != Screen.height;
            if (GUILayout.Button("Apply", changed ? keyButtonOn : keyButton, GUILayout.Width(90), GUILayout.Height(32)))
            {
                GameSettings.Window = pendingWindow;
                GameSettings.Width = size.x;
                GameSettings.Height = size.y;
                GameSettings.Save();
                later = GameSettings.ApplyWindow;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (Application.isEditor) GUILayout.Label("The window and its size are the editor's while the game runs inside Unity; these take effect in the game by itself.", menuNote);
            GUILayout.Space(8);

            int quality = Choice("Graphics", GameSettings.QualityNames, GameSettings.Quality);
            GUILayout.BeginHorizontal();
            GUILayout.Space(194);
            GUILayout.Label(GameSettings.QualityNotes[quality], menuNote);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            if (quality != GameSettings.Quality)
            {
                GameSettings.Quality = quality;
                later = ApplyQuality;
            }

            int vsync = Choice("Match the screen (V-sync)", new[] { "Off", "On" }, GameSettings.Vsync ? 1 : 0);
            var caps = new string[GameSettings.FrameCaps.Length];
            for (int i = 0; i < caps.Length; i++) caps[i] = GameSettings.FrameCaps[i] == 0 ? "None" : GameSettings.FrameCaps[i].ToString();
            int cap = Choice("Frames a second, at most", caps, Mathf.Max(0, System.Array.IndexOf(GameSettings.FrameCaps, GameSettings.FrameCap)));
            if ((vsync == 1) != GameSettings.Vsync || GameSettings.FrameCaps[cap] != GameSettings.FrameCap)
            {
                GameSettings.Vsync = vsync == 1;
                GameSettings.FrameCap = GameSettings.FrameCaps[cap];
                GameSettings.Apply();
            }

            // The size of the words and buttons. It changes when the slider is let go, or the slider would slide out from under the pointer.
            GUILayout.BeginHorizontal(GUILayout.Height(34));
            GUILayout.Label("Size of words and buttons", rowLabel, GUILayout.Width(190), GUILayout.Height(34));
            GUILayout.BeginVertical();
            GUILayout.Space(12);
            pendingUi = GUILayout.HorizontalSlider(pendingUi, 0.8f, 1.6f, GUILayout.Width(300));
            GUILayout.EndVertical();
            GUILayout.Label(Mathf.RoundToInt(pendingUi * 100) + "%", rowLabel, GUILayout.Width(60), GUILayout.Height(34));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (GUIUtility.hotControl == 0 && Mathf.Abs(pendingUi - GameSettings.UiScale) > 0.005f)
            {
                float to = Mathf.Round(pendingUi * 20) / 20;
                later = () => GameSettings.UiScale = pendingUi = to;
            }
            GUILayout.Space(8);
            int show = Choice("Show what the traffic costs", new[] { "Off", "On" }, GameSettings.ShowPerformance ? 1 : 0);
            GameSettings.ShowPerformance = show == 1;
        }

        private void SoundSettings()
        {
            GameSettings.Master = Volume("Volume", GameSettings.Master);
            GameSettings.Music = Volume("Music", GameSettings.Music);
            float effects = Volume("Sound effects", GameSettings.Effects);
            // A sound to judge it by, as the slider is let go.
            if (Mathf.Abs(effects - GameSettings.Effects) > 0.001f) effectsMoved = true;
            GameSettings.Effects = effects;
            if (effectsMoved && GUIUtility.hotControl == 0)
            {
                effectsMoved = false;
                sound.Ui("lay");
            }
            AudioListener.volume = Mathf.Clamp01(GameSettings.Master);
            GUILayout.Space(6);
            GUILayout.Label("Horns, tires, a school bus stopping and the like are heard only with the view close to where they happen, and louder the closer it is. From high above the map there is only the music, and birds or crickets.", menuNote);
            GUILayout.Space(6);
            GUILayout.Label("Sound comes out of whatever Windows has set as its output; the game has no choice of its own to offer there.", menuNote);
        }

        private void ControlSettings(Rect inside)
        {
            settingsScroll = GUILayout.BeginScrollView(settingsScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.BeginVertical(GUILayout.Width(inside.width - 30));
            GUILayout.Label("Click a key to change it, then press the new one. Esc leaves it as it was.", menuNote);
            for (int where = 0; where < GameSettings.WhereNames.Length; where++)
            {
                GUILayout.Space(10);
                GUILayout.Label(GameSettings.WhereNames[where], heading);
                for (int i = 0; i < GameSettings.Keys.Length; i++)
                {
                    if (GameSettings.ActWhere[i] != where) continue;
                    GUILayout.BeginHorizontal(GUILayout.Height(30));
                    GUILayout.Label(GameSettings.ActNames[i], rowLabel, GUILayout.Width(300), GUILayout.Height(30));
                    bool waiting = binding == i;
                    if (GUILayout.Button(waiting ? "press a key" : GameSettings.KeyName(GameSettings.Keys[i]), waiting ? keyButtonOn : keyButton, GUILayout.Width(130), GUILayout.Height(28)))
                    {
                        int pick = waiting ? -1 : i;
                        later = () => binding = pick;
                    }
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.Space(12);
            GUILayout.Label("ALWAYS", heading);
            GUILayout.Label("The arrow keys move the view too.  Ctrl+Z and Ctrl+Y undo and redo.  While driving, 1 to 4 set how fast time runs.  Esc lets go of what is in hand, and then opens the menu.", menuNote);
            GUILayout.Space(8);
            GUILayout.Label("THE MOUSE", heading);
            GUILayout.Label("The left button builds and picks.  Drag with the right button to move the view; a right-click with nothing in hand opens the tools at the pointer.  The wheel zooms.  Drag with the middle button to turn the view.", menuNote);
            GUILayout.Space(12);
            if (GUILayout.Button("Put every key back as it was", keyButton, GUILayout.Width(260), GUILayout.Height(32)))
            {
                later = () =>
                {
                    GameSettings.ResetKeys();
                    binding = -1;
                    ShowKeyCaps();
                };
            }
            GUILayout.Space(8);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        /// <summary>Print on the toolbar's buttons the keys that are set for them now.</summary>
        private void ShowKeyCaps()
        {
            Dock.ToolKeys[RoadPen.Road] = GameSettings.KeyName(GameSettings.Key(Act.RoadStraight));
            Dock.ToolKeys[RoadPen.Bulldoze] = GameSettings.KeyName(GameSettings.Key(Act.Bulldoze));
            Dock.ToolKeys[RoadPen.Replace] = GameSettings.KeyName(GameSettings.Key(Act.Replace));
            Dock.ToolKeys[RoadPen.Move] = GameSettings.KeyName(GameSettings.Key(Act.Move));
            Dock.ToolKeys[RoadPen.Lane] = GameSettings.KeyName(GameSettings.Key(Act.Lanes));
            Dock.ToolKeys[RoadPen.Signs] = GameSettings.KeyName(GameSettings.Key(Act.Signs));
            Dock.ToolKeys[RoadPen.Count] = GameSettings.KeyName(GameSettings.Key(Act.Count));
            Dock.ToolKeys[RoadPen.Zone] = GameSettings.KeyName(GameSettings.Key(Act.Zones));
            Dock.NightKey = GameSettings.KeyName(GameSettings.Key(Act.Night));
            Dock.HeatKey = GameSettings.KeyName(GameSettings.Key(Act.Heat));
            Dock.DriveKey = GameSettings.KeyName(GameSettings.Key(Act.DriveBuild));
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Traffic.Lab
{
    /// <summary>The things a key can be set to do. Their order is the order they are listed in on the settings page.</summary>
    public enum Act
    {
        MoveUp, MoveDown, MoveLeft, MoveRight, TurnLeft, TurnRight, North, Night, Heat, DriveBuild,
        Wheel, RoadStraight, RoadCurve, RoadRing, NextRoad, Higher, Lower, Zones, Lanes, Signs, Count, Move, Replace, Bulldoze, Grid,
        Pause, StepOnce,
    }

    /// <summary>
    /// What the player has chosen on the settings page: the window, how much is drawn, the
    /// volumes, the size of the interface and which key does what. Kept in PlayerPrefs. The
    /// player asked for a settings page with "volume and music and sound effects and
    /// resolution... configure your controls and the keyboard... low, high, epic".
    /// There is no sound in the game yet: the volumes are kept, and the main one is passed to
    /// Unity's listener, so they take effect when there is. Nothing here has been run in Unity
    /// by its author.
    /// </summary>
    public static class GameSettings
    {
        public const int Low = 0, High = 1, Epic = 2;
        public static readonly string[] QualityNames = { "Low", "High", "Epic" };
        public static readonly string[] QualityNotes =
        {
            "No shadows, and Unity's lightest quality level. For a slow machine.",
            "Soft shadows. The game as it was made to look.",
            "Soft shadows drawn further out, and smoother edges.",
        };
        public static readonly string[] WindowNames = { "Window", "Borderless", "Full screen" };
        public static readonly int[] FrameCaps = { 0, 30, 60, 120, 144 };

        public static float Master = 1, Music = 0.7f, Effects = 0.8f, UiScale = 1;
        public static int Quality = High, Window = 1, FrameCap;
        /// <summary>The size asked for, or 0 by 0 for whatever the window already is.</summary>
        public static int Width, Height;
        public static bool Vsync = true, ShowPerformance;

        // ------------------------------------------------------------ keys

        public static readonly string[] ActNames =
        {
            "Move the view up", "Move the view down", "Move the view left", "Move the view right", "Turn the view left", "Turn the view right", "North up", "Day and night", "Traffic map", "Drive, and back to Build",
            "Tools at the pointer", "Road: straight", "Road: curve", "Road: roundabout", "Next kind of road", "Higher (bridge)", "Lower (tunnel)", "Zones", "Lanes", "Signs", "Count points", "Move", "Replace", "Bulldoze", "Next grid size",
            "Pause", "One step forward",
        };
        /// <summary>Where each is used: 0 everywhere, 1 while building, 2 while driving. Two that are never used at once may share a key.</summary>
        public static readonly int[] ActWhere = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2, 2 };
        public static readonly string[] WhereNames = { "THE VIEW, AND EVERYWHERE", "WHILE BUILDING", "WHILE DRIVING" };
        private static readonly KeyCode[] Defaults =
        {
            KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.Q, KeyCode.E, KeyCode.N, KeyCode.K, KeyCode.H, KeyCode.Return,
            KeyCode.Space, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Tab, KeyCode.PageUp, KeyCode.PageDown, KeyCode.Z, KeyCode.L, KeyCode.T, KeyCode.C, KeyCode.M, KeyCode.R, KeyCode.B, KeyCode.G,
            KeyCode.Space, KeyCode.Period,
        };
        public static readonly KeyCode[] Keys = (KeyCode[])Defaults.Clone();

        public static KeyCode Key(Act act)
        {
            return Keys[(int)act];
        }

        /// <summary>Whether a key that was pressed is the one set for something. (The Enter key on the number pad counts as Enter.)</summary>
        public static bool Is(KeyCode pressed, Act act)
        {
            if (pressed == KeyCode.None) return false;
            if (pressed == KeyCode.KeypadEnter) pressed = KeyCode.Return;
            return pressed == Keys[(int)act];
        }

        /// <summary>A key's name as it is printed on a button: short.</summary>
        public static string KeyName(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return ((int)(key - KeyCode.Alpha0)).ToString();
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return "Num " + (int)(key - KeyCode.Keypad0);
            switch (key)
            {
                case KeyCode.None: return "none";
                case KeyCode.Return: return "Enter";
                case KeyCode.PageUp: return "PgUp";
                case KeyCode.PageDown: return "PgDn";
                case KeyCode.Period: return ".";
                case KeyCode.Comma: return ",";
                case KeyCode.Slash: return "/";
                case KeyCode.Backslash: return "\\";
                case KeyCode.Semicolon: return ";";
                case KeyCode.Quote: return "'";
                case KeyCode.LeftBracket: return "[";
                case KeyCode.RightBracket: return "]";
                case KeyCode.Minus: return "-";
                case KeyCode.Equals: return "=";
                case KeyCode.BackQuote: return "`";
                case KeyCode.UpArrow: return "Up";
                case KeyCode.DownArrow: return "Down";
                case KeyCode.LeftArrow: return "Left";
                case KeyCode.RightArrow: return "Right";
                case KeyCode.Backspace: return "Bksp";
                case KeyCode.Delete: return "Del";
                case KeyCode.Insert: return "Ins";
                default: return key.ToString();
            }
        }

        /// <summary>
        /// Set a key to do something. Whatever else that key did in the same place takes the key
        /// this had before, so no two things that are used together end up on one key.
        /// </summary>
        public static void Bind(Act act, KeyCode key)
        {
            if (key == KeyCode.KeypadEnter) key = KeyCode.Return;
            int index = (int)act;
            KeyCode was = Keys[index];
            for (int i = 0; i < Keys.Length; i++)
            {
                bool together = ActWhere[i] == 0 || ActWhere[index] == 0 || ActWhere[i] == ActWhere[index];
                if (i != index && Keys[i] == key && together) Keys[i] = was;
            }
            Keys[index] = key;
            Save();
        }

        public static void ResetKeys()
        {
            for (int i = 0; i < Keys.Length; i++) Keys[i] = Defaults[i];
            Save();
        }

        /// <summary>Keys that are not offered for setting: they have a job already that cannot be moved.</summary>
        public static bool Fixed(KeyCode key)
        {
            return key == KeyCode.Escape || key == KeyCode.None || key == KeyCode.LeftControl || key == KeyCode.RightControl || key == KeyCode.LeftShift || key == KeyCode.RightShift
                || key == KeyCode.LeftAlt || key == KeyCode.RightAlt || key == KeyCode.LeftCommand || key == KeyCode.RightCommand || key == KeyCode.LeftWindows || key == KeyCode.RightWindows;
        }

        // ------------------------------------------------------------ keeping and applying

        private const string Prefix = "traffic.set.";
        private static bool loaded;
        /// <summary>How the game was set up to draw before anything here touched it, to go back to.</summary>
        private static int startLevel, startSmoothing;
        private static object startPipelineSmoothing;

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            startLevel = QualitySettings.GetQualityLevel();
            startSmoothing = QualitySettings.antiAliasing;
            startPipelineSmoothing = PipelineValue("msaaSampleCount", null, false);
            Master = PlayerPrefs.GetFloat(Prefix + "master", Master);
            Music = PlayerPrefs.GetFloat(Prefix + "music", Music);
            Effects = PlayerPrefs.GetFloat(Prefix + "effects", Effects);
            UiScale = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "ui", UiScale), 0.8f, 1.6f);
            Quality = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "quality", Quality), Low, Epic);
            // Never chosen: whatever the game was started as (the Windows build starts in a window).
            Window = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "window", Screen.fullScreen ? 1 : 0), 0, 2);
            FrameCap = PlayerPrefs.GetInt(Prefix + "cap", FrameCap);
            Width = PlayerPrefs.GetInt(Prefix + "width", 0);
            Height = PlayerPrefs.GetInt(Prefix + "height", 0);
            Vsync = PlayerPrefs.GetInt(Prefix + "vsync", 1) != 0;
            ShowPerformance = PlayerPrefs.GetInt(Prefix + "performance", 0) != 0;
            for (int i = 0; i < Keys.Length; i++) Keys[i] = (KeyCode)PlayerPrefs.GetInt(Prefix + "key." + (Act)i, (int)Defaults[i]);
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(Prefix + "master", Master);
            PlayerPrefs.SetFloat(Prefix + "music", Music);
            PlayerPrefs.SetFloat(Prefix + "effects", Effects);
            PlayerPrefs.SetFloat(Prefix + "ui", UiScale);
            PlayerPrefs.SetInt(Prefix + "quality", Quality);
            PlayerPrefs.SetInt(Prefix + "window", Window);
            PlayerPrefs.SetInt(Prefix + "cap", FrameCap);
            PlayerPrefs.SetInt(Prefix + "width", Width);
            PlayerPrefs.SetInt(Prefix + "height", Height);
            PlayerPrefs.SetInt(Prefix + "vsync", Vsync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "performance", ShowPerformance ? 1 : 0);
            for (int i = 0; i < Keys.Length; i++) PlayerPrefs.SetInt(Prefix + "key." + (Act)i, (int)Keys[i]);
            PlayerPrefs.Save();
        }

        /// <summary>The sizes the screen can show, smallest first, each once.</summary>
        public static List<Vector2Int> Sizes()
        {
            var sizes = new List<Vector2Int>();
            foreach (Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (r.width >= 1024 && r.height >= 720 && !sizes.Contains(size)) sizes.Add(size);
            }
            if (sizes.Count == 0) sizes.Add(new Vector2Int(Screen.width, Screen.height));
            return sizes;
        }

        /// <summary>Put the window as it was asked for. Only in the game by itself: the editor's window is the editor's.</summary>
        public static void ApplyWindow()
        {
            if (Application.isEditor) return;
            FullScreenMode mode = Window == 0 ? FullScreenMode.Windowed : Window == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen;
            int width = Width, height = Height;
            if (width <= 0 || height <= 0)
            {
                // Nothing asked for: the screen's own size when it fills the screen, and the size it is otherwise.
                width = Window == 0 ? Screen.width : Screen.currentResolution.width;
                height = Window == 0 ? Screen.height : Screen.currentResolution.height;
            }
            Screen.SetResolution(width, height, mode);
        }

        /// <summary>Everything but the window and the shadows (which the game sets on its own sun: see LabApp.ApplyQuality).</summary>
        public static void Apply()
        {
            AudioListener.volume = Mathf.Clamp01(Master);
            // Unity's own quality level first, since changing it resets what follows.
            int level = Quality == Low ? 0 : startLevel;
            if (QualitySettings.names.Length > 1 && QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level, true);
            QualitySettings.vSyncCount = Vsync ? 1 : 0;
            Application.targetFrameRate = FrameCap > 0 ? FrameCap : -1;
            // Smoother edges on Epic; otherwise as the project had them.
            QualitySettings.antiAliasing = Quality == Epic ? Mathf.Max(startSmoothing, 4) : startSmoothing;
            if (startPipelineSmoothing is int was) PipelineValue("msaaSampleCount", Quality == Epic ? Mathf.Max(was, 4) : was, true);
        }

        /// <summary>
        /// Read or set a value on the render pipeline's own settings by name, so that this compiles
        /// in a project without that package (as LabApp.FitShadows does for the shadow distance).
        /// </summary>
        private static object PipelineValue(string name, object value, bool set)
        {
            try
            {
                UnityEngine.Rendering.RenderPipelineAsset pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                if (pipeline == null) return null;
                System.Reflection.PropertyInfo property = pipeline.GetType().GetProperty(name);
                if (property == null) return null;
                if (!set) return property.GetValue(pipeline, null);
                if (property.CanWrite) property.SetValue(pipeline, value, null);
                return value;
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}

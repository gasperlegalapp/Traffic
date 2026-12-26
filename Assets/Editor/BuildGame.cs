using System.IO;
using Traffic.Lab;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Traffic.EditorTools
{
    /// <summary>
    /// Builds the game as a Windows app that runs without the Unity editor: the menu's
    /// Traffic, Build Windows App, or Build-Windows.bat beside the project, which runs this
    /// from the command line. The app is Build/Windows/Traffic.exe, with its data folder beside it.
    ///
    /// The game has no scene and no material files: everything is made in code when Play is
    /// pressed. A built app needs two things the editor does not. It needs a scene to start
    /// in, so an empty one is made (Assets/Scenes/Game.unity). And it only carries the shaders
    /// that some file in the project uses; the game asks for its shaders by name, which the
    /// build cannot see, and would draw everything flat and unlit. So one material for each
    /// kind the game makes (MeshKit) is saved under Resources, where the build takes it in,
    /// shader and all. Nothing ever loads those materials; they are there to be seen.
    /// </summary>
    public static class BuildGame
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private const string ShaderFolder = "Assets/Resources/Shaders";

        [MenuItem("Traffic/Build Windows App")]
        public static void WindowsFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Build Windows App", "Stop Play first, then build.", "OK");
                return;
            }
            // Making the empty scene replaces whatever scene is open: offer to save that one first.
            if (!File.Exists(ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string exe = Windows();
            if (exe == null) EditorUtility.DisplayDialog("Build Windows App", "The build failed. The Console window says why.", "OK");
            else EditorUtility.RevealInFinder(exe);
        }

        /// <summary>For Unity's -executeMethod: build, then leave with 0 if it worked and 1 if not.</summary>
        public static void WindowsFromCommandLine()
        {
            EditorApplication.Exit(Windows() != null ? 0 : 1);
        }

        /// <summary>Build the app. Returns the path of the .exe, or null if the build failed.</summary>
        private static string Windows()
        {
            Prepare();
            string root = Directory.GetParent(Application.dataPath).FullName;
            string exe = Path.Combine(root, "Build", "Windows", "Traffic.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Traffic: the Windows build did not succeed (" + report.summary.result + ", " + report.summary.totalErrors + " errors).");
                return null;
            }
            Debug.Log("Traffic: built " + exe + " (" + (report.summary.totalSize / (1024 * 1024)) + " MB).");
            return exe;
        }

        /// <summary>The scene to start in, the shaders, and a window that can be sized and closed like any other.</summary>
        private static void Prepare()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            Directory.CreateDirectory(ShaderFolder);
            Keep(MeshKit.Lit(Color.white), "Lit");
            Keep(MeshKit.Unlit(Color.white), "Unlit");
            Keep(MeshKit.Overlay(Color.white, 3000), "Colored");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
        }

        /// <summary>Save a material the game makes in code as a file, so the build carries its shader.</summary>
        private static void Keep(Material material, string name)
        {
            string path = ShaderFolder + "/" + name + ".mat";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(material, path);
        }
    }
}

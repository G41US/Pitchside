using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Pitchside.EditorTools
{
    // Called by GameCI (buildMethod). The game builds itself at runtime, so the scene is just an empty shell.
    public static class Build
    {
        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        public static void Android()
        {
            Directory.CreateDirectory("Assets/Resources");
            Directory.CreateDirectory("Assets/Scenes");
            // Referenced material keeps the Standard shader in the build.
            if (!File.Exists("Assets/Resources/Std.mat"))
                AssetDatabase.CreateAsset(new Material(Shader.Find("Standard")), "Assets/Resources/Std.mat");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
            AssetDatabase.SaveAssets();

            PlayerSettings.companyName = "G41US";
            PlayerSettings.productName = "Pitchside";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.g41us.pitchside");
            var ver = Arg("-buildVersion");
            if (!string.IsNullOrEmpty(ver) && ver != "none") PlayerSettings.bundleVersion = ver;
            if (int.TryParse(Arg("-androidVersionCode"), out var code) && code > 0) PlayerSettings.Android.bundleVersionCode = code;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.renderOutsideSafeArea = true; // HUD insets itself with Screen.safeArea
            PlayerSettings.Android.startInFullscreen = true;
            EditorUserBuildSettings.buildAppBundle = false;

            var ks = Arg("-androidKeystoreName");
            var kp = Arg("-androidKeystorePass");
            if (!string.IsNullOrEmpty(ks) && File.Exists(ks) && !string.IsNullOrEmpty(kp))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.GetFullPath(ks);
                PlayerSettings.Android.keystorePass = kp;
                PlayerSettings.Android.keyaliasName = string.IsNullOrEmpty(Arg("-androidKeyaliasName")) ? "pitchside" : Arg("-androidKeyaliasName");
                var ap = Arg("-androidKeyaliasPass");
                PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(ap) ? kp : ap;
            }
            else
            {
                Debug.LogWarning("No keystore password: debug signing, updates will need a reinstall.");
                PlayerSettings.Android.useCustomKeystore = false;
            }

            var path = Arg("-customBuildPath");
            if (string.IsNullOrEmpty(path)) path = "build/Android/Pitchside.apk";
            if (!path.EndsWith(".apk")) path += ".apk";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Build failed: " + report.summary.result);
                EditorApplication.Exit(1);
            }
        }
    }
}

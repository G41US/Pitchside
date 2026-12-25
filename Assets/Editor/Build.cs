using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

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

        public static void Linux()
        {
            Prepare();
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            var path = Arg("-customBuildPath");
            if (string.IsNullOrEmpty(path)) path = "build/StandaloneLinux64/Pitchside";
            Run(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Main.unity" }, locationPathName = path, target = BuildTarget.StandaloneLinux64 });
        }

        static void Run(BuildPlayerOptions o)
        {
            var report = BuildPipeline.BuildPlayer(o);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Build failed: " + report.summary.result);
                EditorApplication.Exit(1);
            }
        }

        static void Prepare()
        {
            Directory.CreateDirectory("Assets/Resources");
            Directory.CreateDirectory("Assets/Scenes");
            // Referenced material keeps the Standard shader in the build.
            if (!File.Exists("Assets/Resources/Std.mat"))
                AssetDatabase.CreateAsset(new Material(Shader.Find("Standard")), "Assets/Resources/Std.mat");
            if (!File.Exists("Assets/Resources/StdNormal.mat"))
            {
                var nm = new Material(Shader.Find("Standard"));
                nm.EnableKeyword("_NORMALMAP"); // keeps the normal-mapped variant for the grass
                AssetDatabase.CreateAsset(nm, "Assets/Resources/StdNormal.mat");
            }
            if (!File.Exists("Assets/Resources/StdEmissive.mat"))
            {
                var em = new Material(Shader.Find("Standard"));
                em.EnableKeyword("_EMISSION"); // keeps the emissive variant for floodlights
                em.SetColor("_EmissionColor", Color.white);
                AssetDatabase.CreateAsset(em, "Assets/Resources/StdEmissive.mat");
            }
            var ppr = AssetDatabase.LoadAssetAtPath<PostProcessResources>("Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset");
            AssetDatabase.DeleteAsset("Assets/Resources/PostFX.asset");
            if (ppr)
            {
                var holder = ScriptableObject.CreateInstance<Pitchside.PostFxHolder>();
                holder.resources = ppr;
                AssetDatabase.CreateAsset(holder, "Assets/Resources/PostFX.asset");
            }
            else Debug.LogWarning("PostProcessResources not found, building without post effects.");
            Footballer();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
            // Fog is set from code, so keep its shader variants (the empty scene would strip them).
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs.Length > 0)
            {
                var so = new SerializedObject(gs[0]);
                var strip = so.FindProperty("m_FogStripping");
                var keep = so.FindProperty("m_FogKeepLinear");
                if (strip != null && keep != null) { strip.intValue = 1; keep.boolValue = true; so.ApplyModifiedProperties(); }
            }
            var level = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.antiAliasing = 4;
            }
            QualitySettings.SetQualityLevel(level, false);
            AssetDatabase.SaveAssets();
        }

        const string Mixamo = "Assets/Mixamo";

        static AnimationClip Clip(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{Mixamo}/{name}.fbx"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            return null;
        }

        static AnimatorController Controller(string path, string idle)
        {
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1 });
            var sm = ctrl.layers[0].stateMachine;
            var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, ctrl);
            foreach (var (n, t) in new[] { (Clip(idle) ? idle : "idle", 0f), ("jog", 1.6f), ("run", 4f), ("sprint", Player.SprintClip) })
            {
                var c = Clip(n);
                if (c) tree.AddChild(c, t);
            }
            var loco = sm.AddState("Locomotion");
            loco.motion = tree;
            loco.speedParameterActive = true;
            loco.speedParameter = "Rate";
            sm.defaultState = loco;
            // Each action plays from code and hands back to running once its useful part is over.
            foreach (var (n, clip, end, mirror) in new[] { ("pass", "pass", 0.52f, false), ("shoot", "shoot", 0.78f, false), ("tackle", "tackle", 0.85f, false), ("gk_catch", "gk_catch", 0.85f, false),
                                                           ("gk_dive", "gk_dive", 0.8f, false), ("gk_dive_m", "gk_dive", 0.8f, true), ("celebrate", "celebrate", 0.95f, false) })
            {
                var c = Clip(clip);
                if (!c) continue;
                var st = sm.AddState(n);
                st.motion = c;
                st.mirror = mirror;
                var back = st.AddTransition(loco);
                back.hasExitTime = true;
                back.exitTime = end;
                back.duration = 0.2f;
            }
            return ctrl;
        }

        // Builds Resources/Footballer.prefab from the Mixamo files, if they've been added.
        static void Footballer()
        {
            AssetDatabase.DeleteAsset("Assets/Resources/Footballer.prefab");
            if (!File.Exists($"{Mixamo}/player.fbx")) { Debug.Log("No Mixamo files: using block players."); return; }
            AssetDatabase.ImportAsset(Mixamo, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            var ctrl = Controller("Assets/Resources/PlayerAnim.controller", "idle");
            Controller("Assets/Resources/KeeperAnim.controller", "gk_idle");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Mixamo}/player.fbx");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var anim = inst.GetComponent<Animator>();
            if (!anim) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.SaveAsPrefabAsset(inst, "Assets/Resources/Footballer.prefab");
            UnityEngine.Object.DestroyImmediate(inst);
            Debug.Log("Footballer prefab built.");
        }

        public static void Android()
        {
            Prepare();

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
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Everything is created from code, so the build can't see which engine parts are used (e.g. MeshCollider).
            PlayerSettings.stripEngineCode = false;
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

            Run(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Main.unity" }, locationPathName = path, target = BuildTarget.Android });
        }
    }
}

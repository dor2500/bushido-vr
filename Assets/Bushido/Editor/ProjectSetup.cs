using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace Bushido.EditorTools
{
    /// Command line: -executeMethod Bushido.EditorTools.ProjectSetup.Configure | BuildWindows | BuildQuest
    public static class ProjectSetup
    {
        const string Settings = "Assets/Bushido/Settings";
        const string Scene = "Assets/Bushido/Main.unity";
        const string Product = "Derech HaLahav";

        [MenuItem("Bushido/Configure project")]
        public static void Configure()
        {
            Directory.CreateDirectory(Settings);
            Player();
            Pipeline();
            Xr(BuildTargetGroup.Standalone, false);
            Xr(BuildTargetGroup.Android, true);
            MakeScene();
            AssetDatabase.SaveAssets();
            Debug.Log("BUSHIDO: configured");
        }

        static void Player()
        {
            PlayerSettings.companyName = "dor2500";
            PlayerSettings.productName = Product;
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.SplashScreen.show = false;

            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.dor2500.derechhalahav");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            // No public API: 1 = the Input System package only
            var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            so.FindProperty("activeInputHandler").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Pipeline()
        {
            string path = Settings + "/URP.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (urp == null)
            {
                var data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, Settings + "/Renderer.asset");
                ResourceReloader.ReloadAllNullIn(data, UniversalRenderPipelineAsset.packagePath);
                urp = UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(urp, path);
            }
            urp.msaaSampleCount = 4;
            urp.supportsHDR = false;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            urp.shadowDistance = 12;
            urp.shadowCascadeCount = 1;
            urp.mainLightShadowmapResolution = 2048;
            urp.useSRPBatcher = true;
            var so = new SerializedObject(urp);
            so.FindProperty("m_MainLightRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            so.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.Disabled;
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            // Depth priming would reject the outline pass
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Settings + "/Renderer.asset");
            renderer.depthPrimingMode = DepthPrimingMode.Disabled;
            renderer.renderingMode = RenderingMode.Forward;
            EditorUtility.SetDirty(renderer);
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            int level = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
                QualitySettings.vSyncCount = 1;
            }
            QualitySettings.SetQualityLevel(level, false);
        }

        static void Xr(BuildTargetGroup group, bool autoStart)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget per) || per == null)
            {
                per = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(per, Settings + "/XR.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, per, true);
            }
            if (!per.HasSettingsForBuildTarget(group)) per.CreateDefaultSettingsForBuildTarget(group);
            if (!per.HasManagerSettingsForBuildTarget(group)) per.CreateDefaultManagerSettingsForBuildTarget(group);
            var general = per.SettingsForBuildTarget(group);
            // On Windows the rig starts XR itself, so the EXE also runs without a headset
            general.InitManagerOnStart = autoStart;
            if (!XRPackageMetadataStore.AssignLoader(general.Manager, typeof(OpenXRLoader).FullName, group))
                Debug.LogError("BUSHIDO: OpenXR loader was not assigned for " + group);
            EditorUtility.SetDirty(per);

            FeatureHelpers.RefreshFeatures(group);
            string[] wanted =
            {
                "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile", "MetaQuestTouchProControllerProfile",
                "ValveIndexControllerProfile", "HTCViveControllerProfile", "MicrosoftMotionControllerProfile", "KHRSimpleControllerProfile",
                "MetaQuestFeature", "FoveatedRenderingFeature", "QuestDisplayFeature",
            };
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            foreach (var f in settings.GetFeatures())
            {
                string type = f.GetType().Name;
                bool questOnly = type == "MetaQuestFeature" || type == "FoveatedRenderingFeature" || type == "QuestDisplayFeature";
                f.enabled = wanted.Contains(type) && (group == BuildTargetGroup.Android || !questOnly);
                if (type == "MetaQuestFeature")
                {
                    // Internal in the package: 1 = SRPFoveation, the one meant for URP
                    var so = new SerializedObject(f);
                    so.FindProperty("m_foveatedRenderingApi").intValue = 1;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(f);
            }
            EditorUtility.SetDirty(settings);
            Debug.Log("BUSHIDO: " + group + " features: " + string.Join(", ", settings.GetFeatures().Where(f => f.enabled).Select(f => f.GetType().Name)));
        }

        static void MakeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            new GameObject("Bushido").AddComponent<BootstrapMarker>();
            EditorSceneManager.SaveScene(scene, Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        }

        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/" + Product + ".exe");
        public static void BuildQuest() => Build(BuildTarget.Android, "Builds/Quest/DerechHaLahav.apk");

        public static void BuildTest() => Build(BuildTarget.StandaloneWindows64, "Builds/Test/Test.exe", BuildOptions.Development);

        static void Build(BuildTarget target, string path, BuildOptions extra = BuildOptions.None)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                target = target,
                locationPathName = path,
                options = BuildOptions.CompressWithLz4HC | extra,
            });
            Debug.Log($"BUSHIDO: build {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
            else if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed");
        }
    }
}

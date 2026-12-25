using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TradeWinds.Editor
{
    [InitializeOnLoad]
    public static class PrototypeSetup
    {
        private const string ScenePath = "Assets/TradeWinds/Scenes/FirstVoyage.unity";
        private const string SettingsPath = "Assets/TradeWinds/Settings";
        static PrototypeSetup() { EditorApplication.delayCall += AutoPrepare; }

        private static void AutoPrepare()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoPrepare;
                return;
            }
            if (!File.Exists(ScenePath)) Prepare();
            else BakeScene();
            CargoPrefabSetup.Prepare();
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        }

        [MenuItem("Trade Winds/Prepare prototype")]
        public static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before preparing assets.");
            Directory.CreateDirectory(SettingsPath);
            CargoPrefabSetup.Prepare();
            Directory.CreateDirectory("Assets/TradeWinds/Scenes");
            AssetDatabase.Refresh();
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SettingsPath + "/CoastalPipeline.asset");
            if (pipeline == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, SettingsPath + "/CoastalRenderer.asset");
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, SettingsPath + "/CoastalPipeline.asset");
            }
            ConfigureGraphics(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            QualitySettings.vSyncCount = 0;
            PlayerSettings.companyName = "Harbor Workshop";
            PlayerSettings.productName = "Trade Winds - First Voyage";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            if (!File.Exists(ScenePath))
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                Shader sea = Shader.Find("TradeWinds/CoastalSea");
                if (lit == null || sea == null) throw new InvalidOperationException("Wait for shader/package import, then prepare again.");
                Scene previous = SceneManager.GetActiveScene();
                bool replaceEmpty = previous.IsValid() && previous.path == "" && !previous.isDirty;
                if (previous.IsValid() && previous.path == "" && previous.isDirty)
                {
                    Debug.LogWarning("First Voyage setup paused because the active untitled scene has unsaved changes. Save or discard it, then use Trade Winds > Prepare prototype.");
                    return;
                }
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                    replaceEmpty ? NewSceneMode.Single : NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                new GameObject("First Voyage | procedural scene").AddComponent<PrototypeWorld>().Configure(lit, sea);
                EditorSceneManager.SaveScene(scene, ScenePath);
                if (!replaceEmpty)
                {
                    if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
            // This is a new project. Preserve additional scenes if the project is extended later.
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath)) scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            BakeScene();
            AssetDatabase.SaveAssets();
            Debug.Log("First Voyage prepared. Open Assets/TradeWinds/Scenes/FirstVoyage.unity and press Play.");
        }

        // The look of the game lives here, so an existing project is brought up to date as well.
        private static void ConfigureGraphics(UniversalRenderPipelineAsset pipeline)
        {
            pipeline.renderScale = 1; pipeline.msaaSampleCount = 4; pipeline.supportsHDR = true; pipeline.supportsCameraDepthTexture = true;
            pipeline.shadowDistance = 90; pipeline.shadowCascadeCount = 4;
            var settings = new SerializedObject(pipeline);
            settings.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
            settings.FindProperty("m_SoftShadowsSupported").boolValue = true;
            settings.FindProperty("m_SoftShadowQuality").intValue = (int)SoftShadowQuality.High;
            settings.FindProperty("m_Cascade4Split").vector3Value = new Vector3(0.09f, 0.24f, 0.5f);
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(SettingsPath + "/CoastalRenderer.asset");
            // Without this asset the renderer silently skips every screen effect, the underwater tint included.
            if (renderer.postProcessData == null)
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (renderer.rendererFeatures.Count == 0)
            {
                var feature = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); feature.name = "Contact shading";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                var occlusion = new SerializedObject(feature); var values = occlusion.FindProperty("m_Settings");
                values.FindPropertyRelative("Intensity").floatValue = 1.6f; values.FindPropertyRelative("Radius").floatValue = 0.35f;
                values.FindPropertyRelative("DirectLightingStrength").floatValue = 0.15f; values.FindPropertyRelative("Falloff").floatValue = 80;
                values.FindPropertyRelative("Downsample").boolValue = true;
                occlusion.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id);
                var list = new SerializedObject(renderer);
                var features = list.FindProperty("m_RendererFeatures"); features.arraySize = 1; features.GetArrayElementAtIndex(0).objectReferenceValue = feature;
                var map = list.FindProperty("m_RendererFeatureMap"); map.arraySize = 1; map.GetArrayElementAtIndex(0).longValue = id;
                list.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssets();
        }

        private static void BakeScene()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool alreadyOpen = scene.IsValid() && scene.isLoaded;
            if (alreadyOpen && scene.isDirty) return;
            Scene previous = SceneManager.GetActiveScene();
            if (!alreadyOpen)
            {
                if (previous.path == "" && previous.isDirty) return;
                scene = EditorSceneManager.OpenScene(ScenePath,
                    previous.path == "" ? OpenSceneMode.Single : OpenSceneMode.Additive);
            }
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var world = root.GetComponent<PrototypeWorld>();
                if (world == null || world.transform.childCount > 0) continue;
                SceneManager.SetActiveScene(scene);
                world.BuildSceneContent();
                Directory.CreateDirectory("Assets/TradeWinds/Generated");
                AssetDatabase.Refresh();
                int index = 0;
                foreach (UnityEngine.Object asset in world.GeneratedAssets)
                {
                    if (AssetDatabase.Contains(asset)) continue;
                    string path = AssetDatabase.GenerateUniqueAssetPath("Assets/TradeWinds/Generated/World-" + index++ + ".asset");
                    AssetDatabase.CreateAsset(asset, path);
                }
                EditorUtility.SetDirty(world);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("First Voyage scene baked: visible ship and sea before Play Mode.");
            }
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (!alreadyOpen && previous.IsValid() && previous.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("Trade Winds/Play First Voyage")]
        public static void PlayFirstVoyage()
        {
            Prepare();
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Trade Winds/Build Windows prototype")]
        public static void BuildWindows()
        {
            Prepare();
            // -buildFolder lets checks build beside a game that is being played.
            string[] arguments = Environment.GetCommandLineArgs(); int option = Array.IndexOf(arguments, "-buildFolder");
            string folder = option >= 0 && option + 1 < arguments.Length ? arguments[option + 1] : "Builds/Windows";
            Directory.CreateDirectory(folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = folder + "/FirstVoyage.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed: " + report.summary.result);
        }
    }
}

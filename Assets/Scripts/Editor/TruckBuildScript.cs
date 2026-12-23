#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TruckBrasil.Editor
{
    public static class TruckBuildScript
    {
        private const string ScenePath = "Assets/Scenes/MainScene.unity";
        private const string AppIconPath = "Assets/Art/Icons/AppIcon_512.png";
        private const string PlayStoreDir = "PlayStoreRelease";
        private const string KeystoreConfigPath = "PlayStoreRelease/keystore/keystore_local.json";
        private const string AppBundleOutputPath = "PlayStoreRelease/release/TruckBrasil-v1.0.0.aab";
        private const string PackageId = "com.truckbrasil.simulator";
        private const string ReleaseVersion = "1.0.0";
        private const int ReleaseVersionCode = 1;

        [Serializable]
        private class KeystoreLocalConfig
        {
            public string keystorePath;
            public string keystorePass;
            public string keyaliasName;
            public string keyaliasPass;
        }

        [MenuItem("Truck Brasil/Configure Play Store Release Settings")]
        public static void ConfigurePlayStoreReleaseSettings()
        {
            PlayerSettings.companyName = "Truck Brasil";
            PlayerSettings.productName = "Truck Brasil";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            PlayerSettings.bundleVersion = ReleaseVersion;
            PlayerSettings.Android.bundleVersionCode = ReleaseVersionCode;

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

            ApplyLandscapeOrientation();
            ApplyAppIcon();

            bool keystoreApplied = ApplyLocalKeystore(out string statusMsg);
            EditorUserBuildSettings.buildAppBundle = true;
            AssetDatabase.SaveAssets();

            Debug.Log($"[TruckBrasil] Play Store Release Settings configurados! Package={PackageId}, Version={ReleaseVersion} ({ReleaseVersionCode}), AAB=true. {statusMsg}");
            if (!keystoreApplied)
            {
                Debug.LogWarning("[TruckBrasil] Configure PlayStoreRelease/keystore/keystore_local.json antes de gerar o .aab assinado.");
            }
        }

        [MenuItem("Truck Brasil/Build Google Play Release (.aab)")]
        public static void BuildGooglePlayAppBundle()
        {
            // Ensure keystore config and .jks exist before starting the build
            if (!File.Exists(KeystoreConfigPath))
            {
                Debug.LogError($"[TruckBrasil] Arquivo de keystore nao encontrado: {Path.GetFullPath(KeystoreConfigPath)}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            KeystoreLocalConfig cfg = LoadKeystoreConfig();
            if (cfg == null || string.IsNullOrEmpty(cfg.keystorePath) || !File.Exists(Path.GetFullPath(cfg.keystorePath)))
            {
                Debug.LogError("[TruckBrasil] Keystore (.jks) ausente ou keystore_local.json invalido.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            // Rebuild scene and ensure MainScene is included
            TruckSceneBuilder.SetupScene();
            EnsureMainSceneInBuildSettings();

            // Apply Play Store settings, App Icon, and Upload Keystore
            ConfigurePlayStoreReleaseSettings();

            string releaseDir = Path.GetDirectoryName(AppBundleOutputPath);
            if (!string.IsNullOrEmpty(releaseDir) && !Directory.Exists(releaseDir))
            {
                Directory.CreateDirectory(releaseDir);
            }

            EditorUserBuildSettings.buildAppBundle = true;

            BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = AppBundleOutputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                long bytes = File.Exists(AppBundleOutputPath) ? new FileInfo(AppBundleOutputPath).Length : (long)summary.totalSize;
                Debug.Log($"[TruckBrasil] Google Play App Bundle (.aab) gerado com sucesso: {bytes} bytes em {Path.GetFullPath(AppBundleOutputPath)}");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"[TruckBrasil] Falha ao gerar .aab: {summary.result}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        [MenuItem("Truck Brasil/Build Android APK")]
        public static void BuildAndroid()
        {
            // Automatically set up the complete scene UX (truck, highway, HUD, camera) before building
            TruckSceneBuilder.SetupScene();
            EnsureMainSceneInBuildSettings();

            string buildDir = "Builds";
            if (!Directory.Exists(buildDir))
            {
                Directory.CreateDirectory(buildDir);
            }

            BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(buildDir, "TruckBrasil.apk"),
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.bundleVersion = ReleaseVersion;
            ApplyLandscapeOrientation();
            ApplyAppIcon();

            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[TruckBrasil] Build succeeded: {summary.totalSize} bytes at {buildPlayerOptions.locationPathName}");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(0);
                }
            }
            else
            {
                Debug.LogError($"[TruckBrasil] Build failed: {summary.result}");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void EnsureMainSceneInBuildSettings()
        {
            List<EditorBuildSettingsScene> buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            foreach (var bs in buildScenes)
            {
                if (bs.path == ScenePath)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                buildScenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = buildScenes.ToArray();
            }
        }

        private static void ApplyLandscapeOrientation()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }

        private static void ApplyAppIcon()
        {
            AssetDatabase.ImportAsset(AppIconPath, ImportAssetOptions.ForceSynchronousImport);
            Texture2D iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (iconTex == null)
            {
                Debug.LogWarning($"[TruckBrasil] App Icon nao encontrado em {AppIconPath}.");
                return;
            }

            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Android, IconKind.Any);
            int slotCount = (sizes != null && sizes.Length > 0) ? sizes.Length : 1;
            Texture2D[] icons = new Texture2D[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                icons[i] = iconTex;
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Android, icons, IconKind.Any);
            Debug.Log($"[TruckBrasil] App Icon aplicado em Android ({slotCount} slots): {AppIconPath}");
        }

        private static KeystoreLocalConfig LoadKeystoreConfig()
        {
            try
            {
                string json = File.ReadAllText(KeystoreConfigPath);
                return JsonUtility.FromJson<KeystoreLocalConfig>(json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[TruckBrasil] Erro ao ler {KeystoreConfigPath}: {ex.Message}");
                return null;
            }
        }

        private static bool ApplyLocalKeystore(out string statusMessage)
        {
            if (!File.Exists(KeystoreConfigPath))
            {
                PlayerSettings.Android.useCustomKeystore = false;
                statusMessage = $"Keystore nao aplicado ({KeystoreConfigPath} ausente).";
                return false;
            }

            KeystoreLocalConfig cfg = LoadKeystoreConfig();
            if (cfg == null || string.IsNullOrEmpty(cfg.keystorePath))
            {
                PlayerSettings.Android.useCustomKeystore = false;
                statusMessage = "Keystore invalido em keystore_local.json.";
                return false;
            }

            string fullKsPath = Path.GetFullPath(cfg.keystorePath);
            if (!File.Exists(fullKsPath))
            {
                PlayerSettings.Android.useCustomKeystore = false;
                statusMessage = $"Arquivo .jks nao encontrado: {fullKsPath}";
                return false;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = fullKsPath;
            PlayerSettings.Android.keystorePass = cfg.keystorePass;
            PlayerSettings.Android.keyaliasName = cfg.keyaliasName;
            PlayerSettings.Android.keyaliasPass = cfg.keyaliasPass;
            statusMessage = $"Upload Keystore carregado: {fullKsPath} (alias: {cfg.keyaliasName}).";
            return true;
        }
    }
}
#endif

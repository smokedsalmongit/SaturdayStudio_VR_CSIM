using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SaturdayStudio.EditorTools
{
    /// <summary>
    /// Builds the Quest APK without a headset connected (plain Build, no Run), using the "Meta Quest" build profile.
    /// Menu: Saturday Studio → Build APK (no headset needed). Also started by creating Temp/devbuild.request.
    /// </summary>
    [InitializeOnLoad]
    public static class DevBuild
    {
        private const string Request = "Temp/devbuild.request";
        private const string Profile = "Assets/Settings/Build Profiles/Meta Quest.asset";
        private const string Output = "Saturday Studio.apk";

        static DevBuild() => EditorApplication.update += Tick;

        private static void Tick()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
            File.Delete(Request);
            EditorApplication.delayCall += Build;
        }

        [MenuItem("Saturday Studio/Build APK (no headset needed)")]
        public static void Build()
        {
            // the name shown under the app icon on the headset
            if (PlayerSettings.productName != "Saturday Studio") PlayerSettings.productName = "Saturday Studio";
            // its own app id, so it installs next to other Unity apps that still use the template's default id
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            if (PlayerSettings.GetApplicationIdentifier(android) != "com.saturdaystudio.game")
                PlayerSettings.SetApplicationIdentifier(android, "com.saturdaystudio.game");
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(Profile);
            Debug.Log("[DevBuild] building " + Output + (profile != null ? " with profile " + profile.name : " (no profile found, using current settings)"));
            BuildReport report;
            if (profile != null)
                report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
                {
                    buildProfile = profile,
                    locationPathName = Output,
                    options = BuildOptions.None,
                });
            else
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/SaturdayStudio/Scenes/SaturdayStudio_Apartment.unity" },
                    target = BuildTarget.Android,
                    locationPathName = Output,
                    options = BuildOptions.None,
                });
            var s = report.summary;
            Debug.Log($"[DevBuild] result={s.result} errors={s.totalErrors} size={s.totalSize / (1024 * 1024)} MB time={s.totalTime}");
        }
    }
}

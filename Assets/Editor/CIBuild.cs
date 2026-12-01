using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Called by GitHub Actions (game-ci/unity-builder) via buildMethod: CIBuild.BuildIOS
public static class CIBuild
{
    static string Arg(string name, string fallback = null)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-" + name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
    }

    // Local export for a Sideloadly test build (Tools/ios_sideload.ps1): no team, no signing -
    // Sideloadly signs the finished .ipa with the tester's own Apple ID. Quits Unity when done.
    public static void BuildIOSSideload()
    {
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.alhasanstudio.rainlight");
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        PlayerSettings.iOS.buildNumber = DateTime.Now.ToString("yyMMddHH");
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Debug.Log("[CIBuild] iOS sideload scenes: " + string.Join(", ", scenes));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = "build/iOS",
            target = BuildTarget.iOS,
            options = BuildOptions.None
        });
        Debug.Log($"[CIBuild] iOS sideload export: {report.summary.result}, errors: {report.summary.totalErrors}, size: {report.summary.totalSize / 1e6:0} MB");
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    public static void BuildIOS()
    {
        string bundleId = Arg("bundleId");
        string teamId = Arg("teamId");
        string buildNumber = Arg("iosBuildNumber");
        string outputPath = Arg("iosOutputPath", "build/iOS");

        if (!string.IsNullOrEmpty(bundleId))
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, bundleId);
        if (!string.IsNullOrEmpty(teamId))
            PlayerSettings.iOS.appleDeveloperTeamID = teamId;
        if (!string.IsNullOrEmpty(buildNumber))
            PlayerSettings.iOS.buildNumber = buildNumber;

        PlayerSettings.iOS.appleEnableAutomaticSigning = true;

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.iOS,
            options = BuildOptions.None
        });

        Debug.Log($"[CIBuild] iOS build result: {report.summary.result}, errors: {report.summary.totalErrors}");
        if (report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}

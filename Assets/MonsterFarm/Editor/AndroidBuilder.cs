using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MonsterFarm.EditorTools
{
    /// <summary>
    /// Builds an Android APK. Can be driven from the menu, or headlessly by dropping a
    /// trigger file — the trigger path survives domain reloads, which a queued
    /// <see cref="EditorApplication.delayCall"/> does not.
    /// </summary>
    [InitializeOnLoad]
    public static class AndroidBuilder
    {
        const string OutDir = "Builds/Android";
        const string StatusFile = OutDir + "/build-status.txt";
        const string TriggerFile = OutDir + "/build-trigger.txt";

        static AndroidBuilder()
        {
            EditorApplication.update += PollTrigger;
        }

        static void PollTrigger()
        {
            var trigger = Path.GetFullPath(TriggerFile);
            if (!File.Exists(trigger))
                return;

            // Delete first: a build that dies mid-way must not re-arm itself on the next reload.
            File.Delete(trigger);

            if (EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                WriteStatus("FAILED\nreason=editor busy (playing/compiling/importing)");
                return;
            }

            BuildApk();
        }

        [MenuItem("MonsterFarm/Build Android APK")]
        public static void BuildApk()
        {
            var outDir = Path.GetFullPath(OutDir);
            Directory.CreateDirectory(outDir);
            var apkPath = Path.Combine(outDir, "MonsterFarm.apk");
            WriteStatus("RUNNING\nstarted=" + DateTime.Now.ToString("s"));

            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    WriteStatus("RUNNING\nstep=switching platform to Android");
                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                    {
                        WriteStatus("FAILED\nreason=could not switch active build target to Android");
                        return;
                    }
                }

                EditorUserBuildSettings.buildAppBundle = false;

                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0)
                {
                    WriteStatus("FAILED\nreason=no enabled scenes in build settings");
                    return;
                }

                WriteStatus("RUNNING\nstep=building player\nscenes=" + string.Join(";", scenes));

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = apkPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                });

                var summary = report.summary;
                if (summary.result == BuildResult.Succeeded)
                {
                    WriteStatus("SUCCESS\npath=" + apkPath +
                                "\nsize=" + summary.totalSize +
                                "\nduration=" + summary.totalTime);
                }
                else
                {
                    var errors = report.steps
                        .SelectMany(s => s.messages)
                        .Where(m => m.type == LogType.Error || m.type == LogType.Exception)
                        .Select(m => m.content)
                        .Take(20);
                    WriteStatus("FAILED\nresult=" + summary.result + "\nerrors=\n" + string.Join("\n", errors));
                }
            }
            catch (Exception e)
            {
                WriteStatus("FAILED\nexception=" + e);
            }
        }

        static void WriteStatus(string text)
        {
            var path = Path.GetFullPath(StatusFile);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }
    }
}

using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class EffectsCiBuild
{
    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Effects D3D11 checks").AddComponent<EffectsCiPlayer>();
        const string scenePath = "Assets/GeneratedEffectsCi.unity";
        if (!EditorSceneManager.SaveScene(scene, scenePath))
            throw new InvalidOperationException("Could not save the Effects CI scene.");

        const BuildTarget target = BuildTarget.StandaloneWindows64;
        PlayerSettings.runInBackground = true;
        PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
        PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });

        string artifacts = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Artifacts"));
        string executable = Path.Combine(artifacts, "Player", "EffectsCheck.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(executable));
        var build = BuildPipeline.BuildPlayer(new[] { scenePath }, executable, target, BuildOptions.None);
        if (build.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Effects Windows Player build failed: {build.summary.result}.");

        string report = Path.Combine(artifacts, "effects-d3d11.txt");
        string log = Path.Combine(artifacts, "effects-player.log");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            Arguments = $"-force-d3d11 -screen-fullscreen 0 -screen-width 800 -screen-height 600 --effects-report \"{report}\" -logFile \"{log}\""
        };
        using var player = Process.Start(start);
        if (player == null)
            throw new InvalidOperationException("Could not start the Effects D3D11 Player.");

        if (!player.WaitForExit(120000))
        {
            player.Kill();
            player.WaitForExit();
            throw new InvalidOperationException("Effects D3D11 Player timed out.");
        }

        if (player.ExitCode != 0)
        {
            string result = File.Exists(report) ? File.ReadAllText(report).Trim() : "No result report.";
            throw new InvalidOperationException($"Effects D3D11 Player exited {player.ExitCode}. {result}");
        }
    }
}

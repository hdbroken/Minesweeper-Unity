using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildWindowsVisualProbe
{
    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("WINDOWS_VISUAL_PROBE_OUTPUT");
        PlayerSettings.productName = "Minesweeper Visual Probe " + Guid.NewGuid().ToString("N");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });

        const string fixture = "Assets/WindowsOverdrawFixture.unity";
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var camera = new GameObject("Calibration Camera").AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 4.22f;
        camera.transform.position = new Vector3(0, 0, -10);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;

        var texture = new Texture2D(2, 2);
        texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        texture.Apply();
        AssetDatabase.CreateAsset(texture, "Assets/WindowsOverdrawTexture.asset");
        var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 1);
        AssetDatabase.AddObjectToAsset(sprite, texture);
        for (int index = 0; index < 2; index++)
        {
            var renderer = new GameObject("Calibration Sprite " + index).AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.transform.position = new Vector3(index - 0.5f, 0, 0);
        }

        EditorSceneManager.SaveScene(scene, fixture);
        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
            .Select(scene => scene.path).Append(fixture).ToArray();
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(output, "player", "MinesweeperProbe.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });
        File.WriteAllText(Path.Combine(output, "build.txt"),
            $"{report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings");
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new InvalidOperationException("Diagnostic build failed.");
        }
    }
}

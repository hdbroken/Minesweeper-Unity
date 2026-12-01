using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static class WindowsVisualProbe
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCounters
    {
        public uint Size;
        public uint PageFaultCount;
        public UIntPtr PeakWorkingSetSize;
        public UIntPtr WorkingSetSize;
        public UIntPtr QuotaPeakPagedPoolUsage;
        public UIntPtr QuotaPagedPoolUsage;
        public UIntPtr QuotaPeakNonPagedPoolUsage;
        public UIntPtr QuotaNonPagedPoolUsage;
        public UIntPtr PagefileUsage;
        public UIntPtr PeakPagefileUsage;
        public UIntPtr PrivateUsage;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool K32GetProcessMemoryInfo(IntPtr process, ref ProcessMemoryCounters counters, uint size);

    private static readonly Stopwatch Startup = new Stopwatch();
    private static readonly List<Snapshot> Snapshots = new List<Snapshot>();
    private static readonly List<Capture> Captures = new List<Capture>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void PrepareFixture()
    {
        string output = Environment.GetEnvironmentVariable("WINDOWS_VISUAL_PROBE_SAMPLE");
        string root = Application.persistentDataPath;
        if (string.IsNullOrEmpty(output) || !Application.productName.StartsWith("Minesweeper Visual Probe ",
            StringComparison.Ordinal) || Path.GetFileName(root) != Application.productName)
        {
            Application.Quit(1);
            throw new InvalidOperationException("Refusing to prepare a fixture outside its diagnostic namespace.");
        }

        // Retain the preceding trial's isolated guest files and start each process with default data.
        if (Directory.Exists(root))
        {
            foreach (string file in Directory.EnumerateFiles(root))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith("guest.", StringComparison.Ordinal) || name == "preferences.json")
                {
                    File.Move(file, Path.Combine(output, "previous-" + name));
                }
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Start()
    {
        Startup.Start();
        Application.runInBackground = true;
        Run();
    }

    private static async void Run()
    {
        string output = Environment.GetEnvironmentVariable("WINDOWS_VISUAL_PROBE_SAMPLE");
        try
        {
            await Awaitable.EndOfFrameAsync();
            double startupMs = Startup.Elapsed.TotalMilliseconds;
            if (Screen.width != 390 || Screen.height != 844 ||
                SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 ||
                IntPtr.Size != 8 || Type.GetType("Mono.Runtime") == null)
            {
                throw new InvalidOperationException("Unexpected diagnostic runtime or resolution.");
            }

            using var draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            if (!draw.Valid || !setPass.Valid)
            {
                throw new InvalidOperationException("Render counters unavailable.");
            }

            await Profile("MainScene", startupMs, output, draw, setPass);
            foreach (string scene in new[] { "Beach", "Forest", "Space" })
            {
                await Awaitable.NextFrameAsync();
                var watch = Stopwatch.StartNew();
                await SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
                await Awaitable.EndOfFrameAsync();
                await Profile(scene, watch.Elapsed.TotalMilliseconds, output, draw, setPass);
            }

            await Awaitable.NextFrameAsync();
            await SceneManager.LoadSceneAsync("WindowsOverdrawFixture");
            await CaptureOverdraw("calibration", output);
            File.WriteAllText(Path.Combine(output, "samples.json"), JsonUtility.ToJson(new Results
            {
                unity = Application.unityVersion,
                gpu = SystemInfo.graphicsDeviceName,
                graphicsDriver = SystemInfo.graphicsDeviceVersion,
                cpu = SystemInfo.processorType,
                quality = QualitySettings.names[QualitySettings.GetQualityLevel()],
                vsync = QualitySettings.vSyncCount,
                targetFrameRate = Application.targetFrameRate,
                development = UnityEngine.Debug.isDebugBuild,
                width = Screen.width,
                height = Screen.height,
                persistentPath = Application.persistentDataPath,
                product = Application.productName,
                scenes = Snapshots.ToArray(),
                overdraw = Captures.ToArray()
            }, true));
            Application.Quit(0);
        }
        catch (Exception exception)
        {
            File.WriteAllText(Path.Combine(output, "failure.txt"), exception.ToString());
            Application.Quit(1);
        }
    }

    private static async Awaitable Profile(string scene, double loadMs, string output,
        ProfilerRecorder draw, ProfilerRecorder setPass)
    {
        var samples = new Snapshot { scene = scene, loadMs = loadMs };
        var initializer = UnityEngine.Object.FindFirstObjectByType<GameInitializer>();
        if (initializer && initializer.GameController != null)
        {
            (samples.boardRows, samples.boardColumns) = initializer.GameController.GetBoardDimensions();
            samples.mines = initializer.GameController.MineCount;
        }
        for (int i = 0; i < 60; i++)
        {
            await Awaitable.NextFrameAsync();
        }
        samples.idle = await SampleFrames(draw, setPass);
        // Unity's Mono System.Diagnostics.Process returned zeros for both measures in this Player.
        var memory = new ProcessMemoryCounters { Size = (uint)Marshal.SizeOf<ProcessMemoryCounters>() };
        if (!K32GetProcessMemoryInfo(GetCurrentProcess(), ref memory, memory.Size))
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        samples.workingSetBytes = checked((long)memory.WorkingSetSize.ToUInt64());
        samples.privateBytes = checked((long)memory.PrivateUsage.ToUInt64());
        samples.unityAllocatedBytes = Profiler.GetTotalAllocatedMemoryLong();
        samples.unityReservedBytes = Profiler.GetTotalReservedMemoryLong();
        samples.unityGraphicsDriverBytes = Profiler.GetAllocatedMemoryForGraphicsDriver();
        var textures = Resources.FindObjectsOfTypeAll<Texture>();
        samples.textureCount = textures.Length;
        samples.textureRuntimeBytes = textures.Sum(texture => Profiler.GetRuntimeMemorySizeLong(texture));

        var roots = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(canvas => canvas.isRootCanvas).OrderBy(canvas => canvas.name).ToArray();
        samples.canvases = roots.Select(canvas => canvas.name + ":" + canvas.renderMode + ":" +
            (canvas.worldCamera ? canvas.worldCamera.name : "-")).ToArray();
        samples.cameras = Camera.allCameras.Select(camera => camera.name + ":" +
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.GetType().Name + ":" +
            camera.cullingMask + ":" + camera.rect).ToArray();
        if (samples.cameras.Length == 0 || samples.cameras.Any(camera => !camera.Contains(":Renderer2D:")))
        {
            throw new InvalidOperationException("Missing effective Renderer2D in " + scene);
        }

        samples.layoutMs = new double[12];
        for (int i = 0; i < samples.layoutMs.Length; i++)
        {
            await Awaitable.NextFrameAsync();
            var watch = Stopwatch.StartNew();
            foreach (Canvas canvas in roots)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            }
            samples.layoutMs[i] = watch.Elapsed.TotalMilliseconds;
        }

        var feedback = UnityEngine.Object.FindFirstObjectByType<MatchVisualFeedback>();
        if (feedback)
        {
            // Isolate the existing pulse from board generation, audio and match persistence.
            var field = typeof(MatchVisualFeedback).GetField("_target", BindingFlags.Instance | BindingFlags.NonPublic);
            var target = (Transform)field.GetValue(feedback);
            if (target && target.gameObject.activeInHierarchy)
            {
                samples.effectTarget = target.name;
                var watch = Stopwatch.StartNew();
                feedback.Play(GameState.Playing);
                samples.effectStartMs = watch.Elapsed.TotalMilliseconds;
                Vector3 rest = target.localScale;
                samples.effectFrames = await SampleFrames(draw, setPass, target, rest);
                if (!samples.effectFrames.Any(frame => frame.scaleDelta > 0))
                {
                    throw new InvalidOperationException("Authored pulse did not move its target in " + scene);
                }
                feedback.Cancel();
            }
        }
        Snapshots.Add(samples);
        await CaptureOverdraw(scene, output);
    }

    private static async Awaitable<Frame[]> SampleFrames(ProfilerRecorder draw, ProfilerRecorder setPass,
        Transform target = null, Vector3 rest = default)
    {
        var frames = new Frame[30];
        for (int i = 0; i < frames.Length; i++)
        {
            await Awaitable.NextFrameAsync();
            frames[i] = new Frame
            {
                frameMs = Time.unscaledDeltaTime * 1000,
                draws = draw.LastValue,
                setPass = setPass.LastValue,
                scaleDelta = target ? (target.localScale - rest).magnitude : 0
            };
        }
        return frames;
    }

    private static async Awaitable CaptureOverdraw(string name, string output)
    {
        var settings = UniversalRenderPipelineDebugDisplaySettings.Instance.renderingSettings;
        var overlays = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(canvas => canvas.isRootCanvas && canvas.isActiveAndEnabled &&
                canvas.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        foreach (Canvas canvas in overlays)
        {
            canvas.enabled = false;
        }
        Camera[] cameras = Camera.allCameras;
        if (cameras.Length != 1 ||
            cameras[0].GetUniversalAdditionalCameraData().scriptableRenderer.GetType().Name != "Renderer2D")
        {
            throw new InvalidOperationException("Expected one active Renderer2D camera in " + name);
        }
        Camera camera = cameras[0];
        var target = new RenderTexture(390, 844, 24);
        target.Create();
        var request = new RenderPipeline.StandardRequest { destination = target };
        if (!RenderPipeline.SupportsRenderRequest(camera, request))
        {
            throw new InvalidOperationException("Renderer does not support the camera request in " + name);
        }
        settings.maxOverdrawCount = 8;
        try
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.EndOfFrameAsync();
            if (name == "calibration")
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
                var normal = ReadCameraTarget(target);
                File.WriteAllBytes(Path.Combine(output, "calibration-normal.png"), normal.EncodeToPNG());
                int[] normalRegions = ReadCalibrationRegions(normal.GetPixels32(), normal.width)
                    .Select(PackRgb).ToArray();
                if (!normalRegions.SequenceEqual(new[] { 0, 0xffffff, 0xffffff }))
                {
                    throw new InvalidOperationException("Normal calibration sprites were not visible.");
                }
                UnityEngine.Object.Destroy(normal);
            }
            settings.overdrawMode = DebugOverdrawMode.All;
            RenderPipeline.SubmitRenderRequest(camera, request);
            var image = ReadCameraTarget(target);
            try
            {
                File.WriteAllBytes(Path.Combine(output, name + "-overdraw.png"), image.EncodeToPNG());
                var pixels = image.GetPixels32();
                var capture = new Capture
                {
                    scene = name,
                    colorHistogram = pixels.GroupBy(PackRgb).OrderBy(group => group.Key)
                        .Select(group => new ColorBin { rgb = group.Key, pixels = group.Count() }).ToArray(),
                    regionsRgb = ReadCalibrationRegions(pixels, image.width).Select(PackRgb).ToArray(),
                    overlayRootsExcluded = overlays.Select(canvas => canvas.name).ToArray()
                };
                var cameraUi = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                    .Where(canvas => canvas.isRootCanvas && canvas.isActiveAndEnabled &&
                        canvas.renderMode == RenderMode.ScreenSpaceCamera).ToArray();
                capture.cameraCanvasRoots = cameraUi.Select(canvas => canvas.name).ToArray();
                if (cameraUi.Length > 0)
                {
                    foreach (Canvas canvas in cameraUi)
                    {
                        canvas.enabled = false;
                    }
                    try
                    {
                        await Awaitable.NextFrameAsync();
                        await Awaitable.EndOfFrameAsync();
                        RenderPipeline.SubmitRenderRequest(camera, request);
                        var withoutUi = ReadCameraTarget(target);
                        try
                        {
                            File.WriteAllBytes(Path.Combine(output, name + "-without-camera-ui.png"),
                                withoutUi.EncodeToPNG());
                            var reference = withoutUi.GetPixels32();
                            capture.cameraCanvasChangedPixels = pixels.Where((pixel, index) =>
                                !pixel.Equals(reference[index])).Count();
                        }
                        finally
                        {
                            UnityEngine.Object.Destroy(withoutUi);
                        }
                    }
                    finally
                    {
                        foreach (Canvas canvas in cameraUi)
                        {
                            canvas.enabled = true;
                        }
                    }
                }
                Captures.Add(capture);
                if (name == "calibration")
                {
                    Color32[] regions = ReadCalibrationRegions(pixels, image.width);
                    Color32 background = regions[0];
                    Color32 single = regions[1];
                    Color32 overlap = regions[2];
                    if (PackRgb(background) != 0 || single.b <= 200 || single.g >= 32 ||
                        overlap.b <= 200 || overlap.g <= single.g + 100)
                    {
                        throw new InvalidOperationException("Invalid overdraw palette at calibration regions: " +
                            string.Join(",", capture.regionsRgb.Select(value => value.ToString("X6"))));
                    }
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(image);
            }
        }
        finally
        {
            settings.overdrawMode = DebugOverdrawMode.None;
            target.Release();
            UnityEngine.Object.Destroy(target);
            foreach (Canvas canvas in overlays)
            {
                canvas.enabled = true;
            }
        }
    }

    private static Color32[] ReadCalibrationRegions(Color32[] pixels, int width)
    {
        const int row = 422;
        return new[] { pixels[row * width + 20], pixels[row * width + 80], pixels[row * width + 195] };
    }

    private static int PackRgb(Color32 color) => (color.r << 16) | (color.g << 8) | color.b;

    private static Texture2D ReadCameraTarget(RenderTexture target)
    {
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            return image;
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }

    [Serializable]
    private sealed class Results
    {
        public string unity, gpu, graphicsDriver, cpu, quality, persistentPath, product;
        public int width, height, vsync, targetFrameRate;
        public bool development;
        public Snapshot[] scenes;
        public Capture[] overdraw;
    }

    [Serializable]
    private sealed class Snapshot
    {
        public string scene, effectTarget;
        public double loadMs, effectStartMs;
        public long workingSetBytes, privateBytes, unityAllocatedBytes, unityReservedBytes,
            unityGraphicsDriverBytes, textureRuntimeBytes;
        public int textureCount, boardRows, boardColumns, mines;
        public string[] cameras, canvases;
        public Frame[] idle, effectFrames;
        public double[] layoutMs;
    }

    [Serializable]
    private sealed class Frame
    {
        public float frameMs, scaleDelta;
        public long draws, setPass;
    }

    [Serializable]
    private sealed class ColorBin
    {
        public int rgb, pixels;
    }

    [Serializable]
    private sealed class Capture
    {
        public string scene;
        public ColorBin[] colorHistogram;
        public int[] regionsRgb;
        public string[] overlayRootsExcluded, cameraCanvasRoots;
        public int cameraCanvasChangedPixels;
    }
}







using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GeneratedThemes.Editor
{
    /// <summary>Extracts whole alpha islands from source atlases, rather than clipping a fixed grid.</summary>
    public static class ThemeAtlasSlicer
    {
        private sealed class Island
        {
            public int Area, Left, Right, Bottom, Top;
            public int Column(int width, int columns) => Mathf.Clamp((Left + Right) * columns / (2 * width), 0, columns - 1);
            public int Row(int height, int rows) => Mathf.Clamp((height - 1 - (Bottom + Top) / 2) * rows / height, 0, rows - 1);
        }

        private const string Root = "Assets/GeneratedThemes/";
        private static readonly string[] Themes = { "Beach", "Forest", "Space" };

        [MenuItem("Tools/Minesweeper/Repair Theme Atlas Cuts")]
        public static void RepairAll()
        {
            string[] original = { "TileCovered", "TileOpen", "Flag", "Mascot", "Decor0", "Decor1", "Decor2", "Decor3", "Button", "Shovel", "Gear", "Timer", "Foreground", "Prop0", "Prop1", "Panel" };
            string[] revised = { "Covered0", "Covered1", "Covered2", "Covered3", "Open0", "Open1", "Open2", "Open3", "Mascot", "Flag", "Timer", "Gear", "Decor0", "Decor1", "Button", "Shovel" };
            var report = new List<object>();
            foreach (string theme in Themes)
            {
                Extract(Root + "Sources/" + theme + "-atlas.png", 4, 4,
                    index => theme == "Forest" && index == 0 ? null : Root + "Art/" + theme + "/" + original[index] + ".png", report);
                Extract(Root + "Sources/" + theme + "-v2-atlas.png", 4, 4,
                    index => theme == "Forest" && index < 4 ? null : Root + "ArtV2/" + theme + "/" + revised[index] + ".png", report);
            }
            Extract(Root + "Sources/RevealedFloors-depth-atlas.png", 4, 3,
                index => Root + "ArtV3/" + Themes[index / 4] + "/Floor" + index % 4 + ".png", report);
            File.WriteAllText(Root + "Sources/sprite-cut-manifest.json", Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"Re-extracted {report.Count} full sprites from source alpha islands. Existing GUIDs retained.");
        }

        private static void Extract(string source, int columns, int rows, Func<int, string> destination, List<object> report)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(texture, File.ReadAllBytes(source));
            Color32[] pixels = texture.GetPixels32();
            int width = texture.width, height = texture.height;
            int[] labels = new int[pixels.Length], queue = new int[pixels.Length];
            var islands = new List<Island>();
            for (int p = 0; p < pixels.Length; p++)
            {
                if (labels[p] != 0 || pixels[p].a <= 24) continue;
                int label = islands.Count + 1, head = 0, tail = 0;
                var island = new Island { Left = width, Bottom = height };
                queue[tail++] = p; labels[p] = label;
                void Visit(int n)
                {
                    if (labels[n] != 0 || pixels[n].a <= 24) return;
                    labels[n] = label; queue[tail++] = n;
                }
                while (head < tail)
                {
                    int n = queue[head++], x = n % width, y = n / width;
                    island.Area++;
                    island.Left = Mathf.Min(island.Left, x); island.Right = Mathf.Max(island.Right, x);
                    island.Bottom = Mathf.Min(island.Bottom, y); island.Top = Mathf.Max(island.Top, y);
                    if (x > 0) Visit(n - 1); if (x < width - 1) Visit(n + 1);
                    if (y > 0) Visit(n - width); if (y < height - 1) Visit(n + width);
                }
                islands.Add(island);
            }
            for (int index = 0; index < columns * rows; index++)
            {
                // Retired forest caps must not be recreated when repairing the remaining atlas assets.
                string path = destination(index);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }
                int column = index % columns, row = index / columns;
                Island main = null; int mainLabel = 0;
                for (int k = 0; k < islands.Count; k++)
                {
                    Island candidate = islands[k];
                    if (candidate.Column(width, columns) != column || candidate.Row(height, rows) != row) continue;
                    if (main == null || candidate.Area > main.Area) { main = candidate; mainLabel = k + 1; }
                }
                if (main == null || main.Area < 500) throw new InvalidDataException($"No complete sprite at {source} ({column},{row}).");
                int left = main.Left, right = main.Right, bottom = main.Bottom, top = main.Top;
                var accepted = new HashSet<int> { mainLabel };
                // Retain small natural details belonging to this same object (e.g. wave droplets).
                for (int k = 0; k < islands.Count; k++)
                {
                    Island detail = islands[k];
                    if (detail.Area < Mathf.Max(64, main.Area * .003f) || detail.Column(width, columns) != column || detail.Row(height, rows) != row) continue;
                    if (detail.Left > right + 16 || detail.Right < left - 16 || detail.Bottom > top + 16 || detail.Top < bottom - 16) continue;
                    accepted.Add(k + 1);
                    left = Mathf.Min(left, detail.Left); right = Mathf.Max(right, detail.Right);
                    bottom = Mathf.Min(bottom, detail.Bottom); top = Mathf.Max(top, detail.Top);
                }
                left = Mathf.Max(0, left - 3); right = Mathf.Min(width - 1, right + 3);
                bottom = Mathf.Max(0, bottom - 3); top = Mathf.Min(height - 1, top + 3);
                // Add a transparent gutter even if the generated object meets the source canvas edge.
                int outputWidth = right - left + 5, outputHeight = top - bottom + 5;
                var outputPixels = new Color32[outputWidth * outputHeight];
                for (int y = bottom; y <= top; y++) for (int x = left; x <= right; x++)
                {
                    int n = y * width + x;
                    if (labels[n] == 0 || accepted.Contains(labels[n]))
                        outputPixels[(y - bottom + 2) * outputWidth + x - left + 2] = pixels[n];
                }
                var output = new Texture2D(outputWidth, outputHeight, TextureFormat.RGBA32, false);
                output.SetPixels32(outputPixels); output.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (File.Exists(path))
                {
                    string backup = "Logs/SpriteCutBackup/" + path.Substring(Root.Length);
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    if (!File.Exists(backup)) File.Copy(path, backup);
                }
                File.WriteAllBytes(path, ImageConversion.EncodeToPNG(output));
                report.Add(new { path, source, column, row, x = left, y = height - 1 - top, width = right - left + 1, height = top - bottom + 1, mainPixels = main.Area, detachedDetails = accepted.Count - 1 });
                UnityEngine.Object.DestroyImmediate(output);
            }
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}

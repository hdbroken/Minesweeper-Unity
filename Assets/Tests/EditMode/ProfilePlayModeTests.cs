using System;
using System.Collections;
using System.IO;
using Minesweeper.Persistence;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Isolates profile startup across the domain reload in Editor scene tests.</summary>
public abstract class ProfilePlayModeTests
{
    protected static string ProfileRoot =>
        SessionState.GetString(GuestProfileSession.TestRootSessionKey, string.Empty);

    protected static string PreferencesRoot =>
        SessionState.GetString(PlayerPreferencesSession.TestRootSessionKey, string.Empty);

    protected static void PrepareProfileRoot()
    {
        Assert.That(ProfileRoot, Is.Empty, "A previous profile fixture is still active.");
        string root = Path.GetFullPath(Path.Combine("Temp", "MinesweeperProfileTests", Guid.NewGuid().ToString("N")));
        Assert.That(PreferencesRoot, Is.Empty, "A previous preferences fixture is still active.");
        string preferences = Path.Combine(root, "preferences");
        Directory.CreateDirectory(preferences);
        SessionState.SetString(PlayerPreferencesSession.TestRootSessionKey, preferences);
        SessionState.SetString(GuestProfileSession.TestRootSessionKey, root);
        Debug.Log($"Profile fixture: {root}");
    }

    [UnityTearDown]
    public IEnumerator ReleaseProfileRoot()
    {
        bool failed = TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed;
        // Keep the override and files available until scene and session shutdown completes.
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }

        string root = ProfileRoot;
        SessionState.EraseString(GuestProfileSession.TestRootSessionKey);
        SessionState.EraseString(PlayerPreferencesSession.TestRootSessionKey);
        if (!string.IsNullOrEmpty(root) && Directory.Exists(root))
        {
            if (failed)
            {
                string archive = Path.GetFullPath(Path.Combine("Logs", "TestStorageFailures"));
                Directory.CreateDirectory(archive);
                Directory.Move(root, Path.Combine(archive, Path.GetFileName(root)));
                Debug.Log("Isolated scene storage retained under Logs/TestStorageFailures.");
            }
            else
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    protected static void RenderScene(string output, int width, int height, Action updateLayout = null)
    {
        Camera camera = Camera.main;
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            updateLayout?.Invoke();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            File.WriteAllBytes(output, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}

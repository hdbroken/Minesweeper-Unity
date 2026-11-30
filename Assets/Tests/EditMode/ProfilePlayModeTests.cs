using System;
using System.Collections;
using System.IO;
using Minesweeper.Persistence;
using NUnit.Framework;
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
        SessionState.SetString(PlayerPreferencesSession.TestRootSessionKey, Path.Combine(root, "preferences"));
        Directory.CreateDirectory(root);
        SessionState.SetString(GuestProfileSession.TestRootSessionKey, root);
        Debug.Log($"Profile fixture: {root}");
    }

    [UnityTearDown]
    public IEnumerator ReleaseProfileRoot()
    {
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
            Directory.Delete(root, recursive: true);
        }
    }

    protected static void RenderScene(string output, int width, int height)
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

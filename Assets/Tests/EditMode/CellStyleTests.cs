using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class CellStyleTests : ProfilePlayModeTests
{
    private sealed class ClickCounter
    {
        internal int Count { get; private set; }

        internal void Record(int column, int row)
        {
            Count++;
        }
    }

    [UnityTest]
    public IEnumerator ThemedCellsRenderDistinctStatesAndReleaseVisualAndInputState(
        [Values("Beach", "Forest", "Space")] string theme)
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            $"Assets/GeneratedThemes/Scenes/{theme}.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        var initializer = Find("GameInitializer");
        var board = Find("BoardView");
        var hud = Find("HudView");
        Call(initializer, "ConfigureBoard", 7, 6, 10);
        Call(initializer, "InitializeGame", board, hud);
        MonoBehaviour[] cells = Cells();
        Assert.That(cells, Has.Length.EqualTo(42));
        AssertFitsCamera(cells);
        var view = cells[0];
        var presenter = Reference<MonoBehaviour>(view, "_presentation");
        var style = Reference<ScriptableObject>(presenter, "_style");
        var symbol = Reference<SpriteRenderer>(presenter, "_symbol");
        var surface = Reference<SpriteRenderer>(presenter, "_surface");
        var number = Reference<TMP_Text>(presenter, "_number");
        Vector3 symbolScale = symbol.transform.localScale;
        Vector3 numberScale = number.transform.localScale;
        Color numberColor = number.color;
        Material surfaceMaterial = Reference<Material>(style, "_surfaceMaterial");
        Assert.That(surface.sharedMaterial, Is.SameAs(surfaceMaterial));
        Assert.That(number.font, Is.SameAs(Reference<TMP_FontAsset>(style, "_numberFont")));
        Assert.That(number.fontSharedMaterial, Is.SameAs(Reference<Material>(style, "_numberMaterial")));

        var oldClicks = new ClickCounter();
        Action<int, int> recordOldClick = oldClicks.Record;
        var flagCell = new Cell();
        Bind(view, flagCell, recordOldClick);
        Assert.That(surface.enabled && !symbol.enabled, Is.True);
        Assert.That(number.text, Is.Empty);
        flagCell.ToggleMark();
        Call(view, "UpdateVisual");
        Assert.That(symbol.enabled, Is.True);
        Assert.That(symbol.sprite, Is.SameAs(Reference<Sprite>(style, "_flag")));
        Call(view, "OnMouseDown");
        Assert.That(oldClicks.Count, Is.EqualTo(1));

        var questionCell = new Cell();
        questionCell.ToggleMark(CellMarkState.Question);
        Bind(cells[1], questionCell, recordOldClick);
        var question = Reference<MonoBehaviour>(cells[1], "_presentation");
        Assert.That(Reference<TMP_Text>(question, "_number").text, Is.EqualTo("?"));
        Assert.That(Reference<SpriteRenderer>(question, "_symbol").enabled, Is.False);

        for (int value = 1; value <= 8; value++)
        {
            var model = new Cell();
            model.SetProximityCount(value);
            model.Reveal();
            Bind(cells[value + 1], model, recordOldClick);
            var numeral = Reference<TMP_Text>(Reference<MonoBehaviour>(cells[value + 1], "_presentation"), "_number");
            Assert.That(numeral.text, Is.EqualTo(value.ToString()));
        }

        var mineCell = new Cell();
        mineCell.SetMine(true);
        mineCell.Reveal();
        Bind(cells[10], mineCell, recordOldClick);
        Assert.That(Reference<SpriteRenderer>(Reference<MonoBehaviour>(cells[10], "_presentation"), "_symbol").sprite,
            Is.SameAs(Reference<Sprite>(style, "_mine")));
        var empty = new Cell();
        empty.Reveal();
        Bind(cells[11], empty, recordOldClick);
        var emptyView = Reference<MonoBehaviour>(cells[11], "_presentation");
        Assert.That(Reference<TMP_Text>(emptyView, "_number").text, Is.Empty);
        Assert.That(Reference<SpriteRenderer>(emptyView, "_symbol").enabled, Is.False);

        yield return null;
        string captures = Environment.GetEnvironmentVariable("MINESWEEPER_CELL_CAPTURE");
        if (!string.IsNullOrEmpty(captures))
        {
            RenderScene(Path.Combine(captures, theme + "-states.png"), 390, 844);
        }

        // Change a disposable copy of the authored resource and rebind the existing view.
        var alternate = Object.Instantiate(style);
        var alternateFlag = Reference<Sprite>(style, "_mine");
        using (var asset = new SerializedObject(alternate))
        {
            asset.FindProperty("_flag").objectReferenceValue = alternateFlag;
            asset.ApplyModifiedPropertiesWithoutUndo();
        }

        SetReference(presenter, "_style", alternate);
        Bind(view, flagCell, recordOldClick);
        Assert.That(symbol.sprite, Is.SameAs(alternateFlag));
        SetReference(presenter, "_style", style);
        Object.Destroy(alternate);
        flagCell.ToggleMark();
        Bind(view, flagCell, recordOldClick);
        flagCell.ToggleMark();
        Call(view, "UpdateVisual");
        Assert.That(symbol.transform.localScale, Is.Not.EqualTo(symbolScale));
        var depth = Reference<MonoBehaviour>(presenter, "_depth");
        Call(presenter, "SetRevealedNeighbors", true, false, false, false);

        Call(initializer, "Shutdown");
        Assert.That(view.gameObject.activeSelf, Is.False);
        Assert.That(surface.sharedMaterial, Is.SameAs(surfaceMaterial));
        Assert.That(surface.color, Is.EqualTo(Color.white));
        Assert.That(symbol.enabled || symbol.sprite, Is.False);
        Assert.That(symbol.transform.localScale, Is.EqualTo(symbolScale));
        Assert.That(number.transform.localScale, Is.EqualTo(numberScale));
        Assert.That(number.color, Is.EqualTo(numberColor));
        Assert.That(number.text, Is.Empty);
        Assert.That((Vector4)depth.GetType().GetProperty("ShadowEdges").GetValue(depth), Is.EqualTo(Vector4.one));
        Assert.That(Reference<SpriteRenderer>(depth, "_overlay").enabled, Is.False);
        Call(view, "OnMouseDown");
        Assert.That(oldClicks.Count, Is.EqualTo(1));

        Call(initializer, "InitializeGame", board, hud);
        CollectionAssert.AreEquivalent(cells, Cells());
        var newClicks = new ClickCounter();
        Bind(view, new Cell(), newClicks.Record);
        Call(view, "OnMouseDown");
        Assert.That(oldClicks.Count, Is.EqualTo(1));
        Assert.That(newClicks.Count, Is.EqualTo(1));

        Call(initializer, "ConfigureBoard", 9, 9, 10);
        Call(initializer, "InitializeGame", board, hud);
        cells = Cells();
        Assert.That(cells, Has.Length.EqualTo(81));
        AssertFitsCamera(cells);

        AssertLossMine(initializer, cells, style);
    }

    private static void AssertLossMine(MonoBehaviour initializer, MonoBehaviour[] cells, ScriptableObject style)
    {
        object controller = initializer.GetType().GetProperty("GameController").GetValue(initializer);
        Call(controller, "SetInteractionMode", CellInteractionMode.Question);
        Call(controller, "HandleCellClick", 1, 0);
        Call(controller, "SetInteractionMode", CellInteractionMode.Reveal);
        Call(controller, "HandleCellClick", 0, 0);
        MonoBehaviour mineView = cells.First(cell =>
            ((Cell)Call(controller, "GetCell", Coordinate(cell, "Column"), Coordinate(cell, "Row"))).IsMine);
        Call(controller, "HandleCellClick", Coordinate(mineView, "Column"), Coordinate(mineView, "Row"));
        Assert.That(controller.GetType().GetProperty("State").GetValue(controller).ToString(), Is.EqualTo("Lost"));
        var lossPresenter = Reference<MonoBehaviour>(mineView, "_presentation");
        var lossSymbol = Reference<SpriteRenderer>(lossPresenter, "_symbol");
        Assert.That(lossSymbol.enabled, Is.True);
        Assert.That(lossSymbol.sprite, Is.SameAs(Reference<Sprite>(style, "_mine")));
    }

    private static void AssertFitsCamera(MonoBehaviour[] cells)
    {
        Camera camera = Camera.main;
        Assert.That(camera.orthographic, Is.True);
        foreach (var cell in cells)
        {
            var renderer = Reference<SpriteRenderer>(Reference<MonoBehaviour>(cell, "_presentation"), "_surface");
            Vector3 lower = camera.WorldToViewportPoint(renderer.bounds.min);
            Vector3 upper = camera.WorldToViewportPoint(renderer.bounds.max);
            Assert.That(lower.x, Is.GreaterThan(0));
            Assert.That(lower.y, Is.GreaterThan(0));
            Assert.That(upper.x, Is.LessThan(1));
            Assert.That(upper.y, Is.LessThan(1));
        }
    }

    private static MonoBehaviour[] Cells() => Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
        .Where(item => item.GetType().Name == "CellView")
        .OrderBy(item => Coordinate(item, "Row"))
        .ThenBy(item => Coordinate(item, "Column")).ToArray();

    private static MonoBehaviour Find(string name) =>
        Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Single(item => item.GetType().Name == name);

    private static void Bind(MonoBehaviour view, Cell cell, Action<int, int> click)
    {
        Call(view, "Init", cell, Coordinate(view, "Column"), Coordinate(view, "Row"), click, false);
    }

    private static int Coordinate(MonoBehaviour cell, string axis) =>
        (int)cell.GetType().GetProperty(axis).GetValue(cell);

    private static object Call(object target, string method, params object[] arguments)
    {
        var member = target.GetType().GetMethods(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic).Single(candidate =>
            candidate.Name == method && candidate.GetParameters().Length == arguments.Length);
        return member.Invoke(target, arguments);
    }

    private static T Reference<T>(Object owner, string name) where T : Object
    {
        using var bindings = new SerializedObject(owner);
        return (T)bindings.FindProperty(name).objectReferenceValue;
    }

    private static void SetReference(Object owner, string name, Object value)
    {
        using var bindings = new SerializedObject(owner);
        bindings.FindProperty(name).objectReferenceValue = value;
        bindings.ApplyModifiedPropertiesWithoutUndo();
    }
}

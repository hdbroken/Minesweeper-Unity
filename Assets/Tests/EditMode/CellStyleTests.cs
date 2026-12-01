using System;
using System.Collections;
using System.IO;
using System.Linq;
using Minesweeper.Persistence;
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
        Call(initializer, "ConfigureBoard", 16, 16, 40);
        Call(initializer, "InitializeGame", board, hud);
        MonoBehaviour[] cells = Cells();
        Assert.That(cells, Has.Length.EqualTo(256));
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
        Assert.That(Reference<TMP_Text>(question, "_number").text, Is.Empty);
        var questionSymbol = Reference<SpriteRenderer>(question, "_symbol");
        Assert.That(questionSymbol.enabled, Is.True);
        Assert.That(questionSymbol.sprite, Is.SameAs(Reference<Sprite>(style, "_question")));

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
        var wrongFlag = new Cell();
        wrongFlag.ToggleMark();
        wrongFlag.Reveal();
        Bind(cells[12], wrongFlag, recordOldClick);
        var wrongFlagView = Reference<MonoBehaviour>(cells[12], "_presentation");
        Assert.That(Reference<TMP_Text>(wrongFlagView, "_number").text, Is.EqualTo("X"));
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
            RenderScene(Path.Combine(captures, theme + "-states-16.png"), 390, 844);
            RenderScene(Path.Combine(captures, theme + "-states-16-landscape.png"), 960, 600);
        }

        // Change a disposable copy of the authored resource and rebind the existing view.
        var alternate = Object.Instantiate(style);
        var alternateFlag = Reference<Sprite>(style, "_mine");
        using (var asset = new SerializedObject(alternate))
        {
            asset.FindProperty("_flag").objectReferenceValue = alternateFlag;
            asset.FindProperty("_decorationPercentage").floatValue = 100;
            SerializedProperty decorations = asset.FindProperty("_decorations");
            decorations.arraySize = 3;
            SetDecoration(decorations.GetArrayElementAtIndex(0), alternateFlag, 0, 1);
            SetDecoration(decorations.GetArrayElementAtIndex(1), Reference<Sprite>(style, "_flag"), 3, 7);
            SetDecoration(decorations.GetArrayElementAtIndex(2), Reference<Sprite>(style, "_flag"), 1, 1);
            asset.ApplyModifiedPropertiesWithoutUndo();
        }

        SetReference(presenter, "_style", alternate);
        Bind(view, flagCell, recordOldClick);
        Assert.That(symbol.sprite, Is.SameAs(alternateFlag));
        Assert.That(Call(view, "GetDecorationPercentage", 30f), Is.EqualTo(100f));
        object[] firstTicket = { 0u, null };
        object[] lastTicket = { uint.MaxValue, null };
        Call(alternate, "ChooseDecoration", firstTicket);
        Call(alternate, "ChooseDecoration", lastTicket);
        Assert.That(firstTicket[1].ToString(), Is.EqualTo("Covered, Marked, RevealedEmpty"));
        Assert.That(lastTicket[1].ToString(), Is.EqualTo("Covered"));
        using (var asset = new SerializedObject(alternate))
        {
            asset.FindProperty("_decorations").GetArrayElementAtIndex(2).FindPropertyRelative("Weight").intValue = 0;
            asset.ApplyModifiedPropertiesWithoutUndo();
        }

        Bind(view, flagCell, recordOldClick);
        Call(view, "ConfigureDecoration", true, 0.9f);
        var decoration = Reference<SpriteRenderer>(presenter, "_decoration");
        Assert.That(decoration.sprite, Is.SameAs(Reference<Sprite>(style, "_flag")));
        Assert.That(decoration.enabled, Is.True);
        Assert.That(decoration.sortingOrder, Is.LessThan(symbol.sortingOrder));
        AssertDecorationFits(view, decoration);
        var revealedEmpty = new Cell();
        revealedEmpty.Reveal();
        Bind(view, revealedEmpty, recordOldClick);
        Call(view, "ConfigureDecoration", true, 0.9f);
        Assert.That(decoration.enabled, Is.True);
        Bind(view, mineCell, recordOldClick);
        Call(view, "ConfigureDecoration", true, 0.9f);
        Assert.That(decoration.enabled, Is.False);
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
        Assert.That(decoration.enabled || decoration.sprite, Is.False);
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
        if (!string.IsNullOrEmpty(captures))
        {
            yield return null;
            RenderScene(Path.Combine(captures, theme + "-loss.png"), 390, 844);
        }
    }

    [UnityTest]
    public IEnumerator DecorationAndSurfacesReconstructFromMatchIdentityWithoutChangingMines()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/GeneratedThemes/Scenes/Forest.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        MonoBehaviour initializer = Find("GameInitializer");
        MonoBehaviour board = Find("BoardView");
        MonoBehaviour hud = Find("HudView");
        var config = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Forest, 16, 16, 40);
        var first = Unstarted(config, new Guid("ba7f3667-d83a-4c90-bad0-08c92e499181"));
        var second = Unstarted(config, new Guid("ba7f3667-d83a-4c90-bad0-08c92e499182"));

        Call(initializer, "RestoreGame", board, hud, first);
        MonoBehaviour[] firstViews = Cells();
        var firstVisuals = firstViews.Select(ReadVisual).ToArray();
        Assert.That(firstVisuals.Count(visual => visual.Decorated), Is.EqualTo(77));
        foreach (MonoBehaviour view in firstViews)
        {
            var presenter = Reference<MonoBehaviour>(view, "_presentation");
            var decoration = Reference<SpriteRenderer>(presenter, "_decoration");
            if (decoration.enabled)
            {
                AssertDecorationFits(view, decoration);
            }
        }

        object controller = CurrentController(initializer);
        Call(controller, "ActivateRestoredMatch");
        var marked = firstViews.First(view => Coordinate(view, "Column") > 2 && ReadVisual(view).Decorated);
        int column = Coordinate(marked, "Column");
        int row = Coordinate(marked, "Row");
        var original = ReadVisual(marked);
        Call(controller, "SetInteractionMode", CellInteractionMode.Flag);
        Call(controller, "HandleCellClick", column, row);
        Assert.That(ReadVisual(marked), Is.EqualTo((original.Surface, original.Decoration, false)));
        Call(controller, "SetInteractionMode", CellInteractionMode.Question);
        Call(controller, "HandleCellClick", column, row);
        Assert.That(ReadVisual(marked), Is.EqualTo((original.Surface, original.Decoration, false)));
        Call(controller, "HandleCellClick", column, row);
        Assert.That(ReadVisual(marked), Is.EqualTo(original));

        ClickOpening(controller);
        var openedVisuals = firstViews.Select(ReadVisual).ToArray();
        Assert.That(openedVisuals.Select(visual => visual.Decoration),
            Is.EqualTo(firstVisuals.Select(visual => visual.Decoration)));
        bool[] mines = ReadMines(controller, firstViews);
        var saved = (SavedMatchState)Call(controller, "CaptureSavedMatch", config, true);
        for (int index = 0; index < openedVisuals.Length; index++)
        {
            if (!saved.RevealedIndices.Contains(index))
            {
                Assert.That(openedVisuals[index], Is.EqualTo(firstVisuals[index]));
            }
        }

        string checkpointFolder = Path.Combine(ProfileRoot, "VisualCheckpoint");
        GuestProfileSession storage = GuestProfileSession.Open(checkpointFolder);
        Assert.That(storage.TryCreatePendingMatch(first), Is.True);
        Assert.That(storage.TrySavePendingMatch(saved), Is.True);

        Call(initializer, "RestoreGame", board, hud, second);
        MonoBehaviour[] secondViews = Cells();
        CollectionAssert.AreEquivalent(firstViews, secondViews, "The same pooled objects should be rebound.");
        var secondVisuals = secondViews.Select(ReadVisual).ToArray();
        Assert.That(secondVisuals.Select(visual => visual.Surface),
            Is.Not.EqualTo(firstVisuals.Select(visual => visual.Surface)));
        Assert.That(secondVisuals.Select(visual => visual.Decorated),
            Is.Not.EqualTo(firstVisuals.Select(visual => visual.Decorated)));
        controller = CurrentController(initializer);
        Call(controller, "ActivateRestoredMatch");
        ClickOpening(controller);
        Assert.That(ReadMines(controller, secondViews), Is.EqualTo(mines));

        var reopened = GuestProfileSession.Open(checkpointFolder).PendingMatch;
        Assert.That(reopened.MatchId, Is.EqualTo(first.MatchId));
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/GeneratedThemes/Scenes/Forest.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        initializer = Find("GameInitializer");
        Call(initializer, "RestoreGame", Find("BoardView"), Find("HudView"), reopened);
        Assert.That(Cells().Select(ReadVisual).ToArray(), Is.EqualTo(openedVisuals));
        Assert.That(ReadMines(CurrentController(initializer), Cells()), Is.EqualTo(mines));
    }

    private static SavedMatchState Unstarted(MatchConfiguration config, Guid id) =>
        new SavedMatchState(SavedMatchState.CurrentSchemaVersion, id, config, 41,
            Board.GenerationVersion, null, 0, CellInteractionMode.Reveal, false,
            Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>());

    private static object CurrentController(MonoBehaviour initializer) =>
        initializer.GetType().GetProperty("GameController").GetValue(initializer);

    private static void ClickOpening(object controller)
    {
        Call(controller, "SetInteractionMode", CellInteractionMode.Reveal);
        Call(controller, "HandleCellClick", 0, 0);
    }

    private static bool[] ReadMines(object controller, MonoBehaviour[] cells) => cells.Select(view =>
        ((Cell)Call(controller, "GetCell", Coordinate(view, "Column"), Coordinate(view, "Row"))).IsMine).ToArray();

    private static (Sprite Surface, Sprite Decoration, bool Decorated) ReadVisual(MonoBehaviour view)
    {
        var presenter = Reference<MonoBehaviour>(view, "_presentation");
        var decoration = Reference<SpriteRenderer>(presenter, "_decoration");
        return (Reference<SpriteRenderer>(presenter, "_surface").sprite, decoration.sprite, decoration.enabled);
    }

    private static void SetDecoration(SerializedProperty entry, Sprite sprite, int weight, int states)
    {
        entry.FindPropertyRelative("Sprite").objectReferenceValue = sprite;
        entry.FindPropertyRelative("Weight").intValue = weight;
        entry.FindPropertyRelative("States").intValue = states;
    }

    private static void AssertDecorationFits(MonoBehaviour cell, SpriteRenderer decoration)
    {
        Assert.That(decoration.GetComponent<Collider>(), Is.Null);
        Assert.That(decoration.GetComponent<Collider2D>(), Is.Null);
        Bounds bounds = decoration.sprite.bounds;
        Transform transform = decoration.transform;
        Vector3 min = cell.transform.InverseTransformPoint(transform.TransformPoint(bounds.min));
        Vector3 max = cell.transform.InverseTransformPoint(transform.TransformPoint(bounds.max));
        Assert.That(Mathf.Abs(min.x), Is.LessThanOrEqualTo(0.47f));
        Assert.That(Mathf.Abs(min.y), Is.LessThanOrEqualTo(0.47f));
        Assert.That(Mathf.Abs(max.x), Is.LessThanOrEqualTo(0.47f));
        Assert.That(Mathf.Abs(max.y), Is.LessThanOrEqualTo(0.47f));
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
            Assert.That(renderer.bounds.size.x, Is.EqualTo(renderer.bounds.size.y).Within(0.0001f));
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
        Call(view, "Init", cell, Coordinate(view, "Column"), Coordinate(view, "Row"), click, false, 0u);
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

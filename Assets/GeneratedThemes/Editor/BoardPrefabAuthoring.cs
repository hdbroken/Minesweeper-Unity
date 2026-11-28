using UnityEditor;
using UnityEngine;

namespace GeneratedThemes.Editor
{
    /// <summary>Editor-only baking of preview cells, using the same cell prefab as runtime variants.</summary>
    public static class BoardPrefabAuthoring
    {
        [MenuItem("CONTEXT/BoardView/Refresh Decorations")]
        private static void RefreshDecorationsContext(MenuCommand command)
        {
            var view = (BoardView)command.context;
            view.RefreshDecorations();
            view.RefreshBoardSurface();
            RecordDecorations(view);
        }

        private static void RecordDecorations(BoardView view)
        {
            foreach (var renderer in view.GetComponentsInChildren<SpriteRenderer>(true))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
            }
            EditorUtility.SetDirty(view);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        }
        [MenuItem("CONTEXT/BoardView/Bake Preview Grid")]
        private static void BakeContext(MenuCommand command)
        {
            var view = (BoardView)command.context;
            var data = new SerializedObject(view);
            Bake(view, Mathf.Max(1, data.FindProperty("_authoredColumns").intValue),
                Mathf.Max(1, data.FindProperty("_authoredRows").intValue));
        }

        public static void Bake(BoardView view, int columns, int rows)
        {
            var data = new SerializedObject(view);
            var prefab = data.FindProperty("_cellPrefab").objectReferenceValue as CellView;
            if (!prefab) throw new System.InvalidOperationException("Assign the themed Cell prefab first.");
            var parent = data.FindProperty("_cellsParent").objectReferenceValue as Transform;
            if (!parent) parent = view.transform;
            var cells = data.FindProperty("_authoredCells");
            for (int i = cells.arraySize - 1; i >= 0; i--)
                if (cells.GetArrayElementAtIndex(i).objectReferenceValue is CellView previous)
                    Undo.DestroyObjectImmediate(previous.gameObject);
            cells.arraySize = columns * rows;
            var bounds = data.FindProperty("_layoutBounds").vector2Value;
            float baseStep = data.FindProperty("_cellStep").floatValue;
            if (baseStep <= 0) baseStep = prefab.CellSize * 1.1f;
            float step = bounds.x > 0 && bounds.y > 0 ? Mathf.Min(bounds.x / columns, bounds.y / rows) : baseStep;
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent);
                    Undo.RegisterCreatedObjectUndo(instance, "Bake board cell");
                    instance.name = $"Cell_{column:00}_{row:00}";
                    instance.transform.localPosition = new Vector3((column - (columns-1)*.5f)*step,
                        ((rows-1)*.5f-row)*step, 0);
                    instance.transform.localScale = prefab.transform.localScale * (step / baseStep);
                    var presentation = instance.GetComponent<CellPresentation>();
                    if (presentation) presentation.ConfigureCoordinates(column, row, row == rows - 1);
                    foreach (var renderer in instance.GetComponentsInChildren<SpriteRenderer>())
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
                    }
                    cells.GetArrayElementAtIndex(row * columns + column).objectReferenceValue = instance.GetComponent<CellView>();
                }
            data.FindProperty("_authoredColumns").intValue = columns;
            data.FindProperty("_authoredRows").intValue = rows;
            data.ApplyModifiedPropertiesWithoutUndo();
            view.RefreshDecorations();
            view.RefreshBoardSurface();
            RecordDecorations(view);
            EditorUtility.SetDirty(view);
        }
    }
}

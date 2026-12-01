using UnityEngine;

[CreateAssetMenu(menuName = "Minesweeper/Board Decoration Settings")]
public sealed class BoardDecorationSettings : ScriptableObject
{
    [SerializeField, Range(0, 100), Tooltip("Default percentage of the board assigned a decoration, rounded to the nearest whole cell. A Cell Style can override it.")]
    private float _decorationPercentage = 30f;
    [SerializeField, Range(.05f, .9f), Tooltip("Longest decoration side in cell-local units. 0.6 is 50% larger than the previous 0.4.")]
    private float _decorationSize = .6f;
    [SerializeField, Tooltip("Salt for per-match decoration placement. Independent of mine placement.")]
    private int _seed = 37;

    public float DecorationPercentage => Mathf.Clamp(_decorationPercentage, 0, 100);
    public float DecorationSize => Mathf.Clamp(_decorationSize, .05f, .9f);
    public int Seed => _seed;
}

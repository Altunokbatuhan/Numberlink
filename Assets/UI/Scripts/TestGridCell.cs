#if UNITY_EDITOR
using UnityEngine;

namespace NumberLink.UI
{
    /// <summary>
    /// Editor-only temporary IGridCell MonoBehaviour used by HudFakeEvents.SpawnTestCell
    /// to test CellFeedback in Play Mode without Cell.prefab.
    /// Kept outside Editor/ so Unity allows AddComponent at runtime in Editor Play Mode,
    /// and wrapped in UNITY_EDITOR so it is completely excluded from player builds.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class TestGridCell : MonoBehaviour, IGridCell
    {
        [SerializeField] private int _row;
        [SerializeField] private int _column;

        public int Row => _row;
        public int Column => _column;

        public void SetCoordinates(int row, int col)
        {
            _row = row;
            _column = col;
        }
    }
}
#endif

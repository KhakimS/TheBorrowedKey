using UnityEngine;

namespace BorrowedKey
{
    // Keeps a prop's draw order matching its height on screen, so things lower down are drawn in front.
    // Runs in the editor too: drag a prop around a room and it overlaps the others correctly.
    // SelectionBase: clicking the picture in the Scene view selects the whole prop (picture + collision), not just "Artwork".
    [ExecuteAlways, DisallowMultipleComponent, SelectionBase]
    public sealed class DepthSort : MonoBehaviour
    {
        [Tooltip("Sprite to sort. Empty = first SpriteRenderer in the children.")]
        public SpriteRenderer target;

        void OnEnable() { Apply(); }

        void Update()
        {
            if (Application.isPlaying || !transform.hasChanged) return;
            transform.hasChanged = false;
            Apply();
        }

        public void Apply()
        {
            if (!target) target = GetComponentInChildren<SpriteRenderer>();
            if (!target) return;
            int order = PixelArt.Depth(transform.position.y);
            if (target.sortingOrder != order) target.sortingOrder = order;
        }
    }
}

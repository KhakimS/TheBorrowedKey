using System.Collections;
using UnityEngine;

namespace BorrowedKey
{
    [RequireComponent(typeof(DungeonRoom))]
    public sealed class PrisonCell : MonoBehaviour
    {
        [SerializeField] SpriteRenderer[] walls;
        [SerializeField] Sprite[] openingFrames;
        [SerializeField, Min(.01f)] float frameSeconds = .083f;
        DungeonGame game;

        void Awake() => game = GetComponentInParent<DungeonGame>();

        public void Unlock(SpriteRenderer door)
        {
            // Draw the recess behind the hero when crossing the open threshold.
            door.sortingOrder = 70;
            StartCoroutine(OpenDoor(door));
        }

        IEnumerator OpenDoor(SpriteRenderer door)
        {
            // The gate dialogue freezes game time. Let the hinges keep moving.
            for (float t = 0; game.State == GameState.Dialogue; t += Time.unscaledDeltaTime)
            {
                int frame = (int)(t / frameSeconds);
                if (frame >= openingFrames.Length - 1) break;
                door.sprite = openingFrames[frame];
                yield return null;
            }
            door.sprite = openingFrames[openingFrames.Length - 1];
        }

        void LateUpdate()
        {
            if (!game || !game.Hero || !game.GateOpen) return;

            // Reveal the players when walking behind the new, taller masonry.
            foreach (var wall in walls)
            {
                Bounds bounds = wall.bounds;
                bool behind = false;
                foreach (var hero in game.Heroes)
                {
                    Vector2 feet = hero.Feet;
                    behind |= feet.y > bounds.min.y && feet.y < bounds.max.y &&
                        Mathf.Abs(feet.x - bounds.center.x) < bounds.extents.x + .32f;
                }
                Color tint = wall.color;
                tint.a = Mathf.MoveTowards(tint.a, behind ? .38f : 1, 8 * Time.deltaTime);
                wall.color = tint;
            }
        }
    }
}

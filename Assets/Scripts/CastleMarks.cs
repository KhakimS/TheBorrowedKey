using UnityEngine;

namespace BorrowedKey
{
    // World-space shapes share their centre, dimensions and angle with the attack tests.
    static class CastleMarks
    {
        public static SpriteRenderer Put(Transform parent, string art, Vector2 at, Vector2 size, Vector2 direction, Color? tint = null)
        {
            var mark = PixelArt.Child(parent, art, PixelArt.Get("Castle/" + art), Vector2.zero, 285);
            mark.transform.position = at;
            mark.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            mark.color = tint ?? Color.white;
            PixelArt.Resize(mark, size.x, size.y);
            return mark;
        }

        public static void Remove(SpriteRenderer mark)
        {
            if (!mark) return;
            mark.gameObject.SetActive(false);
            Object.Destroy(mark.gameObject);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace BorrowedKey
{
    public static class PixelArt
    {
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite[]> strips = new Dictionary<string, Sprite[]>();
        public static Sprite Get(string path)
        {
            if (!sprites.TryGetValue(path, out var sprite)) sprites[path] = sprite = Resources.Load<Sprite>("Art/" + path);
            return sprite;
        }
        public static Sprite Frame(string actor, string action, int facing, int tick)
        {
            string key = actor + "_" + action;
            if (!strips.TryGetValue(key, out var frames))
            {
                var sheet = Resources.Load<Texture2D>("Art/Actors/" + key);
                if (!sheet) return null;
                int w = sheet.width / 4, h = sheet.height / 4;
                frames = new Sprite[16];
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 4; c++)
                        frames[r * 4 + c] = Sprite.Create(sheet, new Rect(c*w, (3-r)*h, w, h),
                            new Vector2(.5f,.11f), 61, 0, SpriteMeshType.FullRect);
                strips[key] = frames;
            }
            return frames[facing * 4 + (tick % 4)];
        }
        public static SpriteRenderer Child(Transform parent, string name, Sprite sprite, Vector2 local, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false); child.transform.localPosition = local;
            var r = child.AddComponent<SpriteRenderer>(); r.sprite = sprite; r.sortingOrder = order;
            return r;
        }
        public static void Resize(SpriteRenderer r, float width, float height)
        {
            if (r.sprite) r.transform.localScale = new Vector3(width/r.sprite.bounds.size.x, height/r.sprite.bounds.size.y, 1);
        }
        public static int Depth(float y) => 200 - Mathf.RoundToInt(y * 12);
        public static readonly Color Gold = new Color(1,.77f,.32f);
        public static readonly Color Ice = new Color(.43f,.88f,1);
        public static readonly Color Hex = new Color(.88f,.36f,1);
    }
}

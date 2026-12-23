using UnityEngine;

namespace BorrowedKey
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CastleLight : MonoBehaviour
    {
        public Sprite[] frames;
        public SpriteRenderer glow;
        [Range(0,1)] public float offset;
        [Range(1,15)] public float fps = 6;
        SpriteRenderer flame;
        Color tint;

        void Awake()
        {
            flame = GetComponent<SpriteRenderer>();
            if (glow) tint = glow.color;
        }
        void Update()
        {
            float t = Time.time * fps + offset * frames.Length;
            flame.sprite = frames[(int)t % frames.Length];
            if (glow)
                glow.color = new Color(tint.r, tint.g, tint.b, tint.a * (.92f + .08f * Mathf.Sin(t * 1.68f)));
        }
    }
}

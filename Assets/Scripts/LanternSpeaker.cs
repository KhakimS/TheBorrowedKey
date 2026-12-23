using UnityEngine;

namespace BorrowedKey
{
    public enum Resident { Kenny, Mara, Bram, Elin, Innkeeper }

    public sealed class LanternSpeaker : MonoBehaviour
    {
        public Resident id;
        public string displayName;
        public Sprite portrait;
        public StoryLine[] lines;
        [TextArea] public string reminder;
        public GameObject marker;
        public SpriteRenderer body;
        public Sprite[] idle;
        [Range(1, 12)] public float fps = 5;

        void Update()
        {
            if (idle.Length > 1)
                body.sprite = idle[(int)(Time.time * fps) % idle.Length];
        }
    }
}

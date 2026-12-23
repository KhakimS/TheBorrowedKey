using UnityEngine;

namespace BorrowedKey
{
    public sealed class ActorView : MonoBehaviour
    {
        public string actor = "hero";
        public Color team = Color.white;
        public float size = 1f;
        public Vector2 Facing { get; private set; } = Vector2.down;
        SpriteRenderer body, marker;
        int row;
        string action = "idle";
        float elapsed, locked, flash;
        public void StartView(string art, Color tint, float scale)
        {
            actor = art; team = tint; size = scale;
            var shadow = PixelArt.Child(transform,"Contact shadow",PixelArt.Get("Effects/shadow"),Vector2.zero,1);
            PixelArt.Resize(shadow,1.1f*scale,.75f*scale);
            marker = PixelArt.Child(transform,"Foot ring",PixelArt.Get("Effects/ring"),new Vector2(0,.025f),2);
            marker.color = new Color(tint.r,tint.g,tint.b,.52f); PixelArt.Resize(marker,.76f*scale,.26f*scale);
            body = PixelArt.Child(transform,"Animated sprite",PixelArt.Frame(actor,"idle",0,0),Vector2.zero,200);
            body.transform.localScale = Vector3.one*size;
        }
        public void FaceIdle(Vector2 direction)
        {
            locked = flash = elapsed = 0;
            action = "idle";
            Look(direction);
            body.sprite = PixelArt.Frame(actor, action, row, 0);
            body.color = Color.white;
            body.sortingOrder = PixelArt.Depth(transform.position.y);
        }
        public void Look(Vector2 dir)
        {
            if (dir.sqrMagnitude < .001f) return;
            Facing = dir.normalized;
            row = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? (dir.x < 0 ? 2 : 3) : (dir.y < 0 ? 0 : 1);
        }
        public void Motion(Vector2 move)
        {
            if (locked > 0) return;
            if (move.sqrMagnitude > .02f) Look(move);
            string next = move.sqrMagnitude > .02f ? "walk" : "idle";
            if (next != action) { action = next; elapsed = 0; }
        }
        public void Play(string next, float length) { action = next; elapsed = 0; locked = length; }
        public void Hurt() { flash=.15f; Play("hurt",.14f); }
        void Update()
        {
            if (!body) return;
            float dt = action == "death" && actor == "king" ? Time.unscaledDeltaTime : Time.deltaTime;
            elapsed+=dt; locked-=dt; flash-=dt;
            if (locked <= 0 && action != "idle" && action != "walk" && action!="death") {action="idle"; elapsed=0;}
            int tick=action=="death"?Mathf.Min(3,(int)(elapsed*10)):(int)(elapsed*(action=="walk"?9:7));
            body.sprite=PixelArt.Frame(actor,action,row,tick);
            body.sortingOrder=PixelArt.Depth(transform.position.y);
            body.color=flash>0?new Color(1,.53f,.52f):Color.white;
        }
    }
}

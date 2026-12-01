using UnityEngine;

namespace BorrowedKey
{
    public sealed class VisualPulse : MonoBehaviour
    {
        SpriteRenderer render; Color tint; float life,total; string sequence; int frames; bool grow;
        public static void Show(Transform root, Vector2 pos, string art, Color color, Vector2 dimensions,
            float duration, int order=260, bool expand=false, int frameCount=0, float angle=0)
        {
            var r=PixelArt.Child(root,"Effect "+art,PixelArt.Get("Effects/"+art+(frameCount>0?"0":"")),Vector2.zero,order);
            r.transform.position=pos; r.transform.rotation=Quaternion.Euler(0,0,angle); PixelArt.Resize(r,dimensions.x,dimensions.y);
            var effect=r.gameObject.AddComponent<VisualPulse>(); effect.render=r; effect.tint=color; effect.life=effect.total=duration;
            effect.sequence=art; effect.frames=frameCount; effect.grow=expand; r.color=color;
        }
        void Update()
        {
            if(!render)return;
            life-=Time.deltaTime;
            if(life<=0){Destroy(gameObject);return;}
            float t=1-life/total;
            if(frames>0)render.sprite=PixelArt.Get("Effects/"+sequence+Mathf.Min(frames-1,(int)(t*frames)));
            if(grow) transform.localScale*=1+Time.deltaTime/total*.35f;
            render.color=new Color(tint.r,tint.g,tint.b,tint.a*Mathf.Min(1,(1-t)*3));
        }
    }
}

using UnityEngine;

namespace BorrowedKey
{
    public sealed class DarkRitual : MonoBehaviour
    {
        DungeonGame game; float timer,delay,radius; int power; SpriteRenderer ring;
        public static void Cast(DungeonGame game, Vector2 at, float radius, float delay, int power)
        {
            var go=new GameObject("Dark ritual");go.transform.SetParent(game.Room.transform,false);go.transform.position=at;
            var r=go.AddComponent<DarkRitual>();r.game=game;r.delay=delay;r.radius=radius;r.power=power;
            var disk=PixelArt.Child(go.transform,"Marked ground",PixelArt.Get("Effects/disk"),Vector2.zero,5);
            disk.color=new Color(.73f,.14f,.86f,.64f);PixelArt.Resize(disk,radius*2,radius*2);
            r.ring=PixelArt.Child(go.transform,"Warning circle",PixelArt.Get("Effects/ring"),Vector2.zero,6);
            PixelArt.Resize(r.ring,2.23f*radius,2.23f*radius);
        }
        void Update()
        {
            if(!game || game.State!=GameState.Exploring)return;
            timer+=Time.deltaTime;
            ring.color=Color.Lerp(PixelArt.Hex,Color.white,Mathf.PingPong(timer*4,1));
            if(timer<delay)return;
            foreach(var hero in game.Heroes)if(Vector2.Distance(transform.position,hero.Feet)<radius+.12f)hero.Take(power);
            VisualPulse.Show(game.Room.transform,transform.position,"disk",PixelArt.Hex,new Vector2(radius*2,radius*2),.28f,258,true);
            game.Sound("dark");Destroy(gameObject);
        }
    }
}

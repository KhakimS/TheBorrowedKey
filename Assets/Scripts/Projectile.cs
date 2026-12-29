using UnityEngine;

namespace BorrowedKey
{
    public enum ShotKind { Bolt, Fireball, Arrow, Hex, Royal }
    public sealed class Projectile : MonoBehaviour
    {
        DungeonGame game; DungeonRoom room; ShotKind kind; Vector2 direction;
        float speed,remaining; int damage;
        public void Launch(DungeonGame owner, Vector2 at, Vector2 dir, ShotKind type, int power)
        {
            game=owner; room=owner.Room; kind=type; direction=dir.normalized; damage=power; remaining=2.8f;
            transform.position=at;
            speed=type==ShotKind.Royal ? 3.05f : type==ShotKind.Arrow?5.6f:type==ShotKind.Hex?4.6f:type==ShotKind.Fireball?6.4f:8;
            string art=type==ShotKind.Arrow?"arrow":type==ShotKind.Fireball?"flame1":"aura";
            var r=PixelArt.Child(transform,"Missile",PixelArt.Get("Effects/"+art),Vector2.zero,272);
            r.color=type==ShotKind.Royal ? new Color(1,.09f,.07f) : type==ShotKind.Hex?PixelArt.Hex:type==ShotKind.Bolt?PixelArt.Ice:Color.white;
            PixelArt.Resize(r,type==ShotKind.Arrow?.57f:type==ShotKind.Fireball?.67f:.58f,type==ShotKind.Arrow?.14f:.54f);
            r.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
            if(type==ShotKind.Hex || type==ShotKind.Bolt || type==ShotKind.Royal){
                var core=PixelArt.Child(transform,"Core",PixelArt.Get("Effects/disk"),Vector2.zero,273);
                core.color=type==ShotKind.Hex?new Color(1,.69f,1):Color.white; PixelArt.Resize(core,.19f,.19f);}
        }
        static float Along(Vector2 at,Vector2 delta,Vector2 p,out float distance)
        {
            float t=Mathf.Clamp01(Vector2.Dot(p-at,delta)/Mathf.Max(delta.sqrMagnitude,.000001f));
            distance=Vector2.Distance(p,at+delta*t);return t;
        }
        void Update()
        {
            if(!game || game.State!=GameState.Exploring)return;
            remaining-=Time.deltaTime;
            Vector2 at=transform.position, delta=direction*speed*Time.deltaTime;
            if(delta.sqrMagnitude==0)return;
            var wall=Physics2D.CircleCast(at,.07f,direction,delta.magnitude,1<<8);
            float limit=wall.collider?wall.distance/delta.magnitude:1;
            Enemy hit=null; PlayerHero struck=null;
            if(kind==ShotKind.Bolt || kind==ShotKind.Fireball){
                foreach(var e in room.Enemies){
                    float t=Along(at,delta,e.Centre,out float d);
                    if(t<=limit && d<(e.IsBoss?.72f:.43f)){limit=t;hit=e;}
                }
            }else{
                // Enemy shots hit whichever standing hero they reach first (co-op has two).
                foreach(var hero in game.Heroes){
                    if(hero.Down)continue;
                    float t=Along(at,delta,hero.Centre,out float d);
                    if(t<=limit && d<.38f){limit=t;struck=hero;}
                }
            }
            Vector2 pos=at+delta*limit;transform.position=pos;
            if(hit || struck || wall.collider || remaining<=0){
                if(kind==ShotKind.Fireball){game.Area(pos,1.32f,damage,0);VisualPulse.Show(room.transform,pos,"flame",Color.white,new Vector2(1.65f,1.65f),.32f,272,true,5);}
                else if(hit)hit.Take(damage);
                if(struck)struck.Take(damage);
                Destroy(gameObject);
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace BorrowedKey
{
    public enum EnemyKind { Skeleton, Archer, Necromancer }
    public enum UseKind { Key, CellGate, Forward, Return, Chest, HiddenChest, Merchant, Vault, Escape }
    public sealed class DungeonRoom : MonoBehaviour
    {
        public int index;
        public string roomName;
        public Vector2 halfSize;
        public List<Enemy> Enemies { get; } = new List<Enemy>();
        public WorldInteract[] Places { get; private set; }
        public bool Visited { get; private set; }
        public Vector2 Origin => transform.position;
        public void Enter(DungeonGame game)
        {
            gameObject.SetActive(true);
            if (Visited) return;
            Visited=true;
            Places=GetComponentsInChildren<WorldInteract>(true);
            foreach(var place in Places) place.Setup(game);
            foreach(var spot in GetComponentsInChildren<SpawnPoint>(true))
                Spawn(game,spot.kind,spot.transform.position);
        }
        public Enemy Spawn(DungeonGame game,EnemyKind kind,Vector2 at)
        {
            Enemy e=Object.Instantiate(game.enemyPrefabs[(int)kind],at,Quaternion.identity,transform);
            e.StartEnemy(game,this,kind); Enemies.Add(e); return e;
        }
        public int Alive => Enemies.Count;
        public Vector2 Entry(bool fromSouth)
        {
            if(index==0 && fromSouth) return Origin+new Vector2(-1.5f,-1.55f);
            return Origin+new Vector2(0,fromSouth ? -halfSize.y+.78f : halfSize.y-.74f);
        }
        public bool LineOpen(Vector2 a,Vector2 b,float radius=.04f)
        {
            Vector2 delta=b-a;
            return !Physics2D.CircleCast(a,radius,delta.normalized,delta.magnitude,1<<8).collider;
        }
        public Vector2 Steer(Vector2 at,Vector2 direction,int side)
        {
            if(direction.sqrMagnitude<.01f)return Vector2.zero;
            direction.Normalize();
            if(LineOpen(at,at+direction*.85f,.26f))return direction;
            for(int i=1;i<=4;i++)
                for(int flip=1;flip>=-1;flip-=2)
                {
                    Vector2 turn=(Quaternion.Euler(0,0,i*28*side*flip)*direction);
                    if(LineOpen(at,at+turn*.74f,.26f))return turn;
                }
            return Vector2.zero;
        }
    }
}

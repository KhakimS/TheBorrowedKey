using System.Collections.Generic;
using UnityEngine;

namespace BorrowedKey
{
    // New kinds go at the end: SpawnPoints in the scene store the number, not the name.
    public enum EnemyKind { Skeleton, Archer, Necromancer, Orc }
    public enum UseKind { Key, CellGate, Forward, Return, Chest, HiddenChest, Merchant, Vault, Escape }
    // Position of each room in DungeonGame.rooms. Use these instead of raw numbers.
    public static class RoomIndex
    {
        public const int Cell=0, Corridor=1, Storehouse=2, Crypt=3, OrcWarren=4, Merchant=5, Sanctum=6, Count=7;
    }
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
        // Scene view: yellow box = walkable floor (halfSize), green marks = where the hero arrives.
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, .85f, .2f, .9f);
            Gizmos.DrawWireCube(transform.position, new Vector3(halfSize.x * 2, halfSize.y * 2, 0));
            Gizmos.color = new Color(.3f, 1f, .5f, .9f);
            Gizmos.DrawWireSphere(transform.position + new Vector3(0, -halfSize.y + .78f, 0), .2f);
            Gizmos.DrawWireSphere(transform.position + new Vector3(0, halfSize.y - .74f, 0), .2f);
        }
        public Vector2 Entry(bool fromSouth)
        {
            if(index==RoomIndex.Cell && fromSouth) return Origin+new Vector2(-1.5f,-1.55f);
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

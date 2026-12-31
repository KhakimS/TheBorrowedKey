using System.Collections.Generic;
using UnityEngine;

namespace BorrowedKey
{
    // New kinds go at the end: SpawnPoints in the scene store the number, not the name.
    public enum EnemyKind { Skeleton, Archer, Necromancer, Orc, Goblin, CastleNecromancer, DarkKing }
    public enum UseKind { Key, CellGate, Forward, Return, Chest, HiddenChest, Merchant, Vault, Escape, Kenny, InnDoor, Patron, Innkeeper, NorthRoad, Supplies }
    // What has to happen before the north door of a room opens.
    public enum DoorRule
    {
        [Tooltip("Door opens once every enemy in the room is dead.")] ClearEnemies,
        [Tooltip("Prison cell: find the key, then unlock the cell gate.")] CellGate,
        [Tooltip("Shop: door opens after talking to the Merchant. No fighting.")] Merchant,
        [Tooltip("Final room: beat the boss, claim the coffer, escape.")] Boss,
        Forest, Tavern, Entrance, Bones, Throne,
        [Tooltip("Training yard before the run: door always open, enemies are harmless dummies.")] Training
    }

    // Speaker names select portraits. The Mage can have an alternate line.
    [System.Serializable]
    public sealed class StoryLine
    {
        public string speaker = "You";
        [TextArea(2, 4)] public string text;
        [Tooltip("Optional: what the Mage says instead. Leave empty to use the same text for both classes.")]
        [TextArea(2, 4)] public string mageText;
        public Line ToLine(bool mage) => new Line(speaker, mage && !string.IsNullOrEmpty(mageText) ? mageText : text);
    }

    // A room of the dungeon. Everything about it is set in the Inspector; its number is its position
    // in the Rooms list on "Escape from the Dungeon" (set automatically when the game starts).
    public sealed class DungeonRoom : MonoBehaviour
    {
        public int index { get; set; }
        public string roomName;
        [Tooltip("Keep the preceding dungeon stage number for an additional chamber.")]
        public bool subRoom;
        public int DungeonStage { get; set; }
        [Range(0, 3)] public int castleStage;
        public bool InCastle => castleStage > 0;
        public bool InDungeon => !InCastle && doorRule != DoorRule.Forest && doorRule != DoorRule.Tavern;
        public bool Peaceful => doorRule == DoorRule.Forest || doorRule == DoorRule.Tavern || doorRule == DoorRule.Entrance;
        [Tooltip("Half the width/height of the walkable floor (the yellow box in the Scene view).")]
        public Vector2 halfSize;

        [Header("Door")]
        public DoorRule doorRule = DoorRule.ClearEnemies;
        [Tooltip("Shown when the player tries the north door too early.")]
        public string lockedMessage = "Locked! Defeat every enemy first.";

        [Header("Objective (top of the screen)")]
        [Tooltip("Before the door opens. Cell: before the key. Boss: while the boss lives.")]
        public string objective = "Defeat the enemies";
        [Tooltip("Only for Cell gate and Boss rooms. Cell: key found, gate still locked. Boss: boss dead, coffer not claimed.")]
        public string objectiveMiddle;
        [Tooltip("When the door is open (Boss: coffer claimed).")]
        public string objectiveDone = "Head north";

        [Header("Hints and story")]
        [Tooltip("Controls hint at the bottom of the screen. Empty = the default inventory/pause hint.")]
        public string controlsHint;
        [Tooltip("Dialogue played the first time the player walks in.")]
        public StoryLine[] entryStory = new StoryLine[0];

        [Header("Where the hero appears")]
        [Tooltip("Arrival point when coming from the south, relative to the room centre. (0,0) = just inside the bottom door.")]
        public Vector2 southArrival;
        [Tooltip("Optional scene marker. Its local up axis is the arrival facing.")]
        public Transform arrival;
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
        public string ControlsHint => string.IsNullOrEmpty(controlsHint) ? "I inventory   ·   Esc pause" : controlsHint;
        // Scene view: yellow box = walkable floor (halfSize), green marks = where the hero arrives.
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, .85f, .2f, .9f);
            Gizmos.DrawWireCube(transform.position, new Vector3(halfSize.x * 2, halfSize.y * 2, 0));
            Gizmos.color = new Color(.3f, 1f, .5f, .9f);
            Gizmos.DrawWireSphere(Entry(true), .2f);
            Gizmos.DrawWireSphere(transform.position + new Vector3(0, halfSize.y - .74f, 0), .2f);
        }
        public Vector2 Entry(bool fromSouth)
        {
            if(fromSouth && arrival) return arrival.position;
            if(fromSouth && southArrival!=Vector2.zero) return Origin+southArrival;
            return Origin+new Vector2(0,fromSouth ? -halfSize.y+.78f : halfSize.y-.74f);
        }
        // The colliders are at the feet but shots use the upper body. Keep targets
        // just inside the back wall even when an actor is pressed against it.
        public Vector2 AimPoint(Vector2 feet, float height)
        {
            float top = feet.y + height;
            if (InCastle) top = Mathf.Min(top, Origin.y + halfSize.y - .16f);
            return new Vector2(feet.x, top);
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

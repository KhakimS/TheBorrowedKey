using System.Linq;
using UnityEngine;

namespace BorrowedKey
{
    [RequireComponent(typeof(Enemy))]
    public sealed class CastleCaster : MonoBehaviour
    {
        [Min(1)] public int health = 290, hexDamage = 12;
        [Min(.5f)] public float scale = 1.4f;
        [Min(.1f)] public float hexWarning = .5f, hexPeriod = 1.7f;
        public Vector2 firstSummons = new Vector2(1, 2.5f);
        [Min(1)] public float summonPeriod = 5.5f;
        [Min(.1f)] public float summonWarning = .8f;

        public Enemy Servant { get; private set; }
        public bool Pending => emerge > 0;
        DungeonGame game;
        Enemy self;
        ActorView view;
        Vector2 aim, spot;
        float nextHex, nextSummon, release, emerge;
        int flank;

        public void Begin(DungeonGame owner, Enemy caster, ActorView actor, int side)
        {
            game = owner;
            self = caster;
            view = actor;
            flank = side;
            nextSummon = side < 0 ? firstSummons.x : firstSummons.y;
            nextHex = side < 0 ? 1.9f : .8f;
        }

        bool Free(Vector2 p)
        {
            var room = game.Room;
            var local = p - room.Origin;
            if (Mathf.Abs(local.x) > room.halfSize.x - .55f || Mathf.Abs(local.y) > room.halfSize.y - .55f ||
                game.Heroes.Any(h => Vector2.Distance(p, h.Feet) < 1.15f) || Physics2D.OverlapCircle(p, .48f, 1 << 8)) return false;
            foreach (var place in room.Places)
                if (Vector2.Distance(p, place.transform.position) < 1.55f) return false;
            foreach (var enemy in room.Enemies)
            {
                if (Vector2.Distance(p, enemy.transform.position) < .95f) return false;
                var other = enemy.Caster;
                if (other && other != this && other.Pending && Vector2.Distance(p, other.spot) < 1.2f) return false;
            }
            return true;
        }

        void BeginSummon()
        {
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45 + 25) * Mathf.Deg2Rad;
                spot = (Vector2)transform.position + new Vector2(-flank * Mathf.Cos(a), -Mathf.Sin(a)) * 1.85f;
                if (!Free(spot)) continue;
                emerge = summonWarning;
                nextSummon = summonPeriod;
                return;
            }
            nextSummon = 1;
        }

        public void Tick(float dt)
        {
            nextHex -= dt;
            nextSummon -= dt;
            if (Servant && Servant.Health == 0) Servant = null;
            if (Pending)
            {
                emerge -= dt;
                if (emerge <= 0 && Free(spot))
                {
                    Servant = game.Room.Spawn(game, EnemyKind.Skeleton, spot);
                    Servant.Summoner = this;
                    game.Sound("dark", .38f);
                }
            }
            else if (!Servant && nextSummon <= 0) BeginSummon();

            var hero = game.Target(self.Centre);
            Vector2 target = hero.Centre - self.Centre;
            // Lock aim at the start of the casting animation, so sidestepping still works.
            view.Look(release > 0 ? aim : target);
            if (release > 0)
            {
                release -= dt;
                if (release > 0) return;
                game.Shoot(self.Centre, aim, ShotKind.Hex, hexDamage);
                game.Sound("dark", .45f);
            }
            else if (nextHex <= 0 && game.Room.LineOpen(self.Centre, hero.Centre))
            {
                aim = target.sqrMagnitude < .001f ? Vector2.down : target.normalized;
                nextHex = hexPeriod;
                release = hexWarning;
                view.Play("attack", hexWarning);
            }
        }

        public void CancelCasts()
        {
            emerge = release = 0;
            if (Servant && Servant.Health > 0) Servant.Dismiss();
            Servant = null;
        }
    }
}

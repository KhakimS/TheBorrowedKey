using System.Collections.Generic;
using UnityEngine;

namespace BorrowedKey
{
    [RequireComponent(typeof(Enemy))]
    public sealed class DarkKing : MonoBehaviour
    {
        [Header("The King's Blade")]
        [Min(10)] public int health = 2800;
        [Min(.5f)] public float scale = 2.05f;
        [Min(.1f)] public float approachSpeed = 2.5f, sweepReach = 2.07f, chargeSpeed = 13;
        [Min(.1f)] public float sweepWarning = .75f, chargeWarning = .9f, recovery = .8f;
        public int sweepDamage = 20, chargeDamage = 18;
        [Header("Greyford Bridge")]
        [Min(.1f)] public float bridgeWarning = 1.1f, bridgeRecovery = .85f;
        [Range(.7f,2)] public float stripWidth = 1.62f, gap = 1.78f;
        public int fireDamage = 18;
        [Header("The Shattered Crown")]
        [Min(.1f)] public float fanWarning = .8f, fanRecovery = 1f, phaseDelay = .68f;
        public int boltDamage = 14;
        [Range(19,30)] public float spread = 25;

        public enum Move { Approach, Sweep, Lane, Charge, Bridge, Reverse, Fan, Rest, Shift, Dead }
        public Move Action { get; private set; }
        public int Phase { get; private set; } = 1;
        public string Title => "Dark King  ·  Phase " + (Phase == 1 ? "I" : Phase == 2 ? "II" : "III");
        public float Remaining { get; private set; }
        public bool Protected => Action == Move.Shift || Action == Move.Dead || firstWarning;

        readonly List<SpriteRenderer> marks = new List<SpriteRenderer>();
        static readonly Color Amber = new Color(1, .56f, .22f);
        static readonly Color Violet = new Color(.85f, .49f, 1);
        static readonly Color Crimson = new Color(1, .26f, .21f);
        DungeonGame game;
        DungeonRoom room;
        ActorView view;
        Rigidbody2D body;
        Enemy self;
        SpriteRenderer ward;
        Vector2 aim, end;
        public Vector2 LockedAim => aim;
        Vector2 LaunchPoint => room.AimPoint(Feet, scale * .36f);
        public float BridgeCentre { get; private set; }
        bool combo, nextSpecial, firstWarning;
        // Heroes already hit by the current charge (co-op has two).
        readonly HashSet<PlayerHero> charged = new HashSet<PlayerHero>();
        Vector2 Feet => body.position;
        Vector2 Crown => Feet + Vector2.up * (scale * 1.12f);

        public void Begin(DungeonGame owner, Enemy enemy, ActorView actor, Rigidbody2D rigid)
        {
            game = owner;
            self = enemy;
            room = owner.Room;
            view = actor;
            body = rigid;
            ward = CastleMarks.Put(transform, "Ward", Crown, new Vector2(.72f,.37f), Vector2.right);
            ward.color = new Color(1, .89f, .58f, .8f);
            BeginMove(Move.Approach, .78f);
        }

        void BeginMove(Move move, float duration)
        {
            Action = move;
            Remaining = duration;
        }

        public int ApplyDamage(int current, int damage)
        {
            int remaining = Mathf.Max(0, current - damage);
            if (Phase == 3) return remaining;
            int threshold = health * (Phase == 1 ? 65 : 30) / 100;
            if (remaining > threshold) return remaining;

            Phase++;
            firstWarning = true;
            nextSpecial = true;
            combo = false;
            self.Halt();
            ClearMarks();
            game.ClearEffects();
            BeginMove(Move.Shift, phaseDelay);
            if (Phase == 2)
            {
                ward.sprite = PixelArt.Get("Castle/Split");
                ward.color = new Color(1, .58f, .8f);
            }
            else CastleMarks.Remove(ward);
            VisualPulse.Show(room.transform, Crown, "impact", PixelArt.Gold, Vector2.one * 1.45f, .43f, 292, true, 5);
            game.Sound("guard", .95f);
            return threshold;
        }

        public void Stop()
        {
            ClearMarks();
            CastleMarks.Remove(ward);
            BeginMove(Move.Dead, 0);
        }

        void ClearMarks()
        {
            foreach (var mark in marks) CastleMarks.Remove(mark);
            marks.Clear();
        }

        void Warn(Move move, float time, Vector2 direction)
        {
            self.Halt();
            aim = direction.sqrMagnitude > .001f ? direction.normalized : Vector2.down;
            view.Look(aim);
            view.Play("attack", time);
            BeginMove(move, time);
            game.Sound(move == Move.Bridge || move == Move.Fan ? "dark" : "guard", .52f);
        }

        void Sweep(Vector2 direction, bool reverse)
        {
            Warn(reverse ? Move.Reverse : Move.Sweep, sweepWarning, direction);
            marks.Add(CastleMarks.Put(room.transform, "Arc", Feet, Vector2.one * (2 * sweepReach), aim, Amber));
        }

        void Lane(Vector2 direction)
        {
            Warn(Move.Lane, chargeWarning, direction);
            float length = Mathf.Clamp(direction.magnitude + 1.35f, 2.8f, 8.6f);
            var wall = Physics2D.CircleCast(Feet, .47f, aim, length, 1 << 8);
            if (wall.collider) length = Mathf.Max(0, wall.distance - .03f);
            end = Feet + aim * length;
            if (length < .25f)
            {
                // A cornered King must still open the third phase with a complete lane.
                aim = (room.Origin - Feet).normalized;
                view.Look(aim);
                length = Mathf.Min(2.8f, Vector2.Distance(room.Origin, Feet));
            }
            marks.Add(CastleMarks.Put(room.transform, "Lane", Feet + aim * (length * .5f),
                new Vector2(length, 1.1f), aim, Crimson));
        }

        float StripCentre(int side) => BridgeCentre + side * (stripWidth + gap) * .5f;

        void Bridge(Vector2 direction)
        {
            Warn(Move.Bridge, bridgeWarning, direction);
            float max = room.halfSize.x - stripWidth - gap / 2;
            BridgeCentre = firstWarning ? room.Origin.x :
                Mathf.Clamp(Mathf.Lerp(BridgeCentre, game.Target(Feet).Feet.x, .62f), room.Origin.x - max, room.Origin.x + max);
            for (int side = -1; side <= 1; side += 2)
            {
                var centre = new Vector2(StripCentre(side), room.Origin.y);
                marks.Add(CastleMarks.Put(room.transform, "Brand", centre,
                    new Vector2(stripWidth, room.halfSize.y * 2), Vector2.right, Violet));
            }
        }

        Vector2 BoltDirection(int i) => Quaternion.Euler(0, 0, i * spread) * aim;

        void Fan(Vector2 direction)
        {
            Warn(Move.Fan, fanWarning, direction);
            for (int i = -2; i <= 2; i++)
            {
                Vector2 ray = BoltDirection(i);
                marks.Add(CastleMarks.Put(room.transform, "Lane", LaunchPoint + ray * 1.28f,
                    new Vector2(2.56f, .19f), ray, Crimson));
            }
        }

        void Rest(float duration)
        {
            view.Motion(Vector2.zero);
            BeginMove(Move.Rest, duration);
        }

        void Release()
        {
            firstWarning = false;
            ClearMarks();
            switch (Action)
            {
                case Move.Reverse:
                case Move.Sweep:
                    foreach (var hero in game.Heroes)
                    {
                        Vector2 delta = hero.Feet - Feet;
                        if (delta.sqrMagnitude > .0001f && delta.magnitude <= sweepReach && Vector2.Dot(delta, aim) >= .5f * delta.magnitude &&
                            room.LineOpen(Feet, hero.Feet)) hero.Take(sweepDamage);
                    }
                    VisualPulse.Show(room.transform, Feet + aim, "slash", Amber, Vector2.one * sweepReach * 1.5f,
                        .24f, 280, false, 3, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90);
                    game.Sound("slash");
                    Rest(recovery);
                    break;
                case Move.Lane:
                    charged.Clear();
                    view.Play("run", Vector2.Distance(Feet, end) / chargeSpeed);
                    BeginMove(Move.Charge, 0);
                    game.Sound("slash");
                    break;
                case Move.Bridge:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = StripCentre(side);
                        foreach (var hero in game.Heroes) if (Mathf.Abs(hero.Feet.x - x) <= stripWidth / 2) hero.Take(fireDamage);
                        for (int i = -3; i <= 3; i++)
                            VisualPulse.Show(room.transform, new Vector2(x, room.Origin.y + i * .87f), "flame",
                                Violet, new Vector2(stripWidth, 1.46f), .42f, 258, false, 5);
                    }
                    game.Sound("magic");
                    Rest(bridgeRecovery);
                    break;
                case Move.Fan:
                    for (int i = -2; i <= 2; i++) game.Shoot(LaunchPoint, BoltDirection(i), ShotKind.Royal, boltDamage);
                    game.Sound("dark");
                    Rest(fanRecovery);
                    break;
            }
        }

        void Charge(float dt)
        {
            Vector2 from = Feet;
            Vector2 next = Vector2.MoveTowards(from, end, chargeSpeed * dt);
            Vector2 step = next - from;
            // Sweep this frame's segment so a dropped frame cannot tunnel through the hero.
            foreach (var hero in game.Heroes)
            {
                Vector2 p = hero.Feet - from;
                float along = Vector2.Dot(p, aim);
                if (!charged.Contains(hero) && along >= -.05f && along <= step.magnitude + .05f &&
                    Mathf.Abs(Vector2.Dot(p, Vector2.Perpendicular(aim))) <= .55f)
                {
                    charged.Add(hero);
                    hero.Take(chargeDamage);
                }
            }
            body.position = next;
            if ((end - next).sqrMagnitude > .0001f) return;
            if (combo) Sweep(-aim, true);
            else Rest(recovery);
        }

        public Vector2 Tick(float dt, Vector2 toHero)
        {
            Remaining -= dt;
            if (Action == Move.Charge) Charge(dt);
            else if (Action == Move.Approach)
            {
                view.Look(toHero);
                if (toHero.magnitude > 1.48f && Remaining > 0)
                {
                    Vector2 velocity = toHero.normalized * approachSpeed;
                    view.Motion(velocity);
                    return velocity;
                }
                if (Phase == 1 && toHero.magnitude > sweepReach) Lane(toHero);
                else Sweep(toHero, false);
            }
            else if (Remaining <= 0)
            {
                if (Action == Move.Rest || Action == Move.Shift)
                {
                    if (Phase == 3)
                    {
                        combo = nextSpecial;
                        if (combo) Lane(toHero);
                        else Fan(game.Target(Feet).Centre - LaunchPoint);
                    }
                    else if (Phase == 2 && nextSpecial) Bridge(toHero);
                    else BeginMove(Move.Approach, Phase == 2 ? 1.35f : .65f);
                    nextSpecial = !nextSpecial;
                }
                else Release();
            }
            return Vector2.zero;
        }
    }
}

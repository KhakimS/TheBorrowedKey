using System.Collections.Generic;
using UnityEngine;

namespace BorrowedKey
{
    // Optional training yard before the run (offered after class select, solo and co-op).
    // Walks the players through the basics one step at a time: move, attack, skills, potion and, in co-op, revive.
    // Nothing is forced: the north door is open the whole time and starts the real escape with fresh heroes.
    // The step texts below can be changed in the Inspector.
    [RequireComponent(typeof(DungeonRoom))]
    public sealed class TrainingYard : MonoBehaviour
    {
        [Header("Steps (shown at the top of the screen)")]
        public string moveStep = "Walk around the yard";
        public string attackStep = "Attack the training dummies";
        public string skillStep = "Try all three of your skills";
        public string potionStep = "You are hurt: drink a healing potion";
        public string reviveStep = "Your partner is down: stand next to them to help them up";
        public string doneStep = "Well done! Take the north door to start the escape";
        [Tooltip("How far each hero walks in the first step (units).")]
        public float walkDistance = 6f;
        [Tooltip("Basic attacks each hero makes in the attack step.")]
        public int attacksNeeded = 4;

        enum Step { Move, Attack, Skills, Potion, Revive, Done }
        sealed class Progress
        {
            public float walked;
            public Vector2 last;
            public int attacksAtStart, potionsAtStart;
            public readonly bool[] skills = new bool[3];
            public bool done;
        }

        DungeonGame game;
        DungeonRoom room;
        Step step;
        PlayerHero downed;
        readonly Dictionary<PlayerHero, Progress> progress = new Dictionary<PlayerHero, Progress>();

        public void Begin(DungeonGame owner)
        {
            game = owner;
            room = GetComponent<DungeonRoom>();
            progress.Clear();
            downed = null;
            StartStep(Step.Move);
            game.Notify("Training yard: try things out here. Leave by the north door whenever you like.");
        }

        Progress Of(PlayerHero h)
        {
            if (!progress.TryGetValue(h, out var p))
                progress[h] = p = new Progress { last = h.Feet, attacksAtStart = h.AttacksMade, potionsAtStart = h.Bag.Count("red") };
            return p;
        }

        void StartStep(Step next)
        {
            step = next;
            foreach (var h in game.Heroes)
            {
                var p = Of(h);
                p.done = false;
                p.last = h.Feet;
                p.attacksAtStart = h.AttacksMade;
                for (int i = 0; i < 3; i++) p.skills[i] = false;
                if (step == Step.Potion)
                {
                    h.Wound(.5f);
                    if (h.Bag.Count("red") == 0) h.Bag.Add("red");
                }
                p.potionsAtStart = h.Bag.Count("red");
            }
            if (step == Step.Revive && game.Partner)
            {
                downed = game.Partner;
                downed.KnockDown();
            }
            if (step == Step.Done) game.Notify("Training done. Take the north door when you are ready.");
            else if (game.Coop && CoopKeys() != null) game.Notify(CoopKeys());
            room.controlsHint = SoloHint();
        }

        // Hint at the bottom of the screen in single player (co-op shows each player's own keys there).
        string SoloHint()
        {
            bool mage = game.Hero && game.Hero.IsMage;
            switch (step)
            {
                case Step.Move: return "[WASD] move";
                case Step.Attack: return "[Left click] attack   (aim with the mouse)";
                case Step.Skills: return "[Q] [E] [R] skills   (they need time to recharge)";
                case Step.Potion: return "[H] healing potion" + (mage ? "   [M] mana potion" : "");
                default: return "[F] use the north door   [I] inventory   [Esc] pause";
            }
        }

        // Co-op: the keys for this step for both players, e.g. "P1 [Z]   P2 [/]".
        string CoopKeys()
        {
            var a = game.Hero.Keys; var b = game.Partner.Keys;
            if (a == null || b == null) return null;
            string Both(System.Func<HeroKeys, string> key) => "P1 [" + key(a) + "]   P2 [" + key(b) + "]";
            switch (step)
            {
                case Step.Move: return "Move:  " + Both(k => k.MoveName);
                case Step.Attack: return "Attack:  " + Both(k => HeroKeys.Name(k.attack));
                case Step.Skills: return "Skills:  " + Both(k => HeroKeys.Name(k.skill1) + " " + HeroKeys.Name(k.skill2) + " " + HeroKeys.Name(k.skill3));
                case Step.Potion: return "Healing potion:  " + Both(k => HeroKeys.Name(k.healPotion));
                default: return null;
            }
        }

        public string Objective
        {
            get
            {
                string text = step switch
                {
                    Step.Move => moveStep,
                    Step.Attack => attackStep,
                    Step.Skills => skillStep,
                    Step.Potion => potionStep,
                    Step.Revive => reviveStep,
                    _ => doneStep
                };
                if (step == Step.Done || step == Step.Revive || !game) return text;
                // Who still has to do it: "P1 done  P2 2/4" in co-op, "(2/4)" alone.
                var parts = new List<string>();
                foreach (var h in game.Heroes)
                {
                    var p = Of(h);
                    string count = p.done ? "done" : step switch
                    {
                        Step.Move => Mathf.FloorToInt(Mathf.Clamp01(p.walked / walkDistance) * 100) + "%",
                        Step.Attack => Mathf.Min(attacksNeeded, h.AttacksMade - p.attacksAtStart) + "/" + attacksNeeded,
                        Step.Skills => Count(p.skills) + "/3",
                        _ => "..."
                    };
                    parts.Add(game.Coop ? (h == game.Hero ? "P1 " : "P2 ") + count : "(" + count + ")");
                }
                return text + "   " + string.Join("   ", parts);
            }
        }

        static int Count(bool[] flags) { int n = 0; foreach (bool f in flags) if (f) n++; return n; }

        void Update()
        {
            if (!game || !game.InTraining || game.State != GameState.Exploring || step == Step.Done) return;
            bool everyone = true;
            foreach (var h in game.Heroes)
            {
                var p = Of(h);
                switch (step)
                {
                    case Step.Move:
                        p.walked += Vector2.Distance(p.last, h.Feet);
                        p.done = p.walked >= walkDistance;
                        break;
                    case Step.Attack:
                        p.done = h.AttacksMade - p.attacksAtStart >= attacksNeeded;
                        break;
                    case Step.Skills:
                        for (int i = 0; i < 3; i++) if (h.ReadyIn[i] > 0) p.skills[i] = true;
                        p.done = Count(p.skills) == 3;
                        break;
                    case Step.Potion:
                        p.done = h.Bag.Count("red") < p.potionsAtStart;
                        break;
                    case Step.Revive:
                        p.done = !downed || !downed.Down;
                        break;
                }
                p.last = h.Feet;
                everyone &= p.done;
            }
            if (!everyone) return;
            game.Sound("key", .5f);
            var next = step + 1;
            if (next == Step.Revive && !game.Coop) next = Step.Done;
            StartStep(next);
        }
    }
}

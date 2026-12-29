using System.Collections;
using UnityEngine;

namespace BorrowedKey
{
    [RequireComponent(typeof(DungeonGame))]
    public sealed class CastleChapter : MonoBehaviour
    {
        public DungeonRoom entrance, bones, throne;
        public Sprite portrait;
        public SpriteRenderer window, daylight;
        public StoryLine[] epilogue;
        public string findKing = "Find the Dark King";
        public string breakWard = "Break the ward";
        public string reachKing = "Reach the Dark King";
        public string killKing = "Defeat the Dark King";
        [Min(.1f)] public float countHold = 1.25f;
        [Min(.1f)] public float dawnSeconds = 1.4f;

        public bool Won { get; private set; }
        public int CastersSlain { get; private set; }
        float showExitAt;
        bool WardBroken => CastersSlain == 2 && Time.time >= showExitAt;

        public string Quest(DungeonRoom room)
        {
            if (room == entrance) return findKing;
            if (room == bones) return WardBroken ? reachKing : breakWard;
            return killKing;
        }

        public string Step(DungeonRoom room)
        {
            if (room != bones) return room.objective;
            return WardBroken ? room.objectiveDone : $"{room.objective} {CastersSlain}/2";
        }

        public void CasterFell(DungeonGame game)
        {
            if (game.Room != bones || CastersSlain >= 2) return;
            CastersSlain++;
            if (CastersSlain != 2) return;
            showExitAt = Time.time + countHold;
            game.ClearEffects();
            game.RefreshDoors();
            game.Sound("key");
        }

        public void Victory(DungeonGame game, Enemy king)
        {
            if (Won) return;
            Won = true;
            StartCoroutine(Dawn(game, king));
        }

        IEnumerator Dawn(DungeonGame game, Enemy king)
        {
            game.Sound("dark", .65f);
            // Finishing attacks can create a slash or fireball pulse after Take returns.
            yield return null;
            game.ClearEffects();
            yield return new WaitForSecondsRealtime(.48f);
            Destroy(king.gameObject);
            var light = daylight.color;
            var glass = window.color;
            game.Sound("key", .7f);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / dawnSeconds)
            {
                float f = Mathf.SmoothStep(0, 1, t);
                daylight.color = new Color(light.r, light.g, light.b, .94f * f);
                window.color = Color.Lerp(glass, new Color(1, .89f, .62f), f);
                yield return null;
            }
            game.Talk(Story.Lines(epilogue, game.SpeakerIsMage), () => StartCoroutine(Finish(game)));
        }

        IEnumerator Finish(DungeonGame game)
        {
            game.To(GameState.Transition);
            yield return game.chapter.Fade(0, 1);
            game.Restart(false);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BorrowedKey
{
    [RequireComponent(typeof(DungeonGame))]
    public sealed class LanternChapter : MonoBehaviour
    {
        public DungeonRoom forest, tavern;
        public LanternSpeaker kenny, innkeeper;
        public LanternSpeaker[] patrons;

        [Header("Quest Description")]
        public string dungeonQuest = "Escape the dungeon";
        public string forestQuest = "Reach the tavern";
        public string tavernQuest = "Talk to the patrons and set out for battle";
        public string northQuest = "Set out for battle";
        public string countLabel = "Patrons spoken to";

        [Header("Road north")]
        public StoryLine thought;
        public Image curtain;
        [Range(.1f, 1f)] public float fadeSeconds = .42f;
        [Tooltip("Maximum distance of the camera from the centre of the forest.")]
        public float cameraTravel = 18;

        readonly HashSet<Resident> heard = new HashSet<Resident>();
        DungeonGame game;
        public bool MetKenny { get; private set; }
        public bool MetInnkeeper { get; private set; }
        public bool Leaving { get; private set; }
        public bool InTavern => game.Room == tavern;
        public int Count => heard.Count;
        public bool Ready => patrons.Length > 0 && Count == patrons.Length;
        public bool Heard(Resident who) => heard.Contains(who);
        public string MainQuest => game.Room && game.Room.InCastle ? game.castle.Quest(game.Room) :
            game.Room == forest ? forestQuest :
            InTavern ? (Ready ? northQuest : tavernQuest) : dungeonQuest;
        public string Progress => $"{countLabel}: {Count}/{patrons.Length}";

        internal void RestoreConversations(bool metKenny, bool metInnkeeper, Resident[] patronsHeard)
        {
            MetKenny = metKenny;
            MetInnkeeper = metInnkeeper;
            heard.Clear();
            heard.UnionWith(patronsHeard);
        }

        void Awake()
        {
            game = GetComponent<DungeonGame>();
            curtain.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (game.Room == forest) Follow();
        }
public Vector2 LimitCoopMovement(PlayerHero hero, Vector2 velocity)
{
    if (!game.Coop || game.Room != forest)
        return velocity;

    var other = hero == game.Hero ? game.Partner : game.Hero;
    float maxDistance = Mathf.Max(0.5f,
        game.View.orthographicSize * game.View.aspect * 2f - 3f);

    float dx = hero.Feet.x - other.Feet.x;
    float remaining = Mathf.Max(0f, maxDistance - Mathf.Abs(dx));
    float maxSpeed = remaining / (2f * Time.fixedDeltaTime);

    if (dx * velocity.x > 0f)
        velocity.x = Mathf.Clamp(velocity.x, -maxSpeed, maxSpeed);

    return velocity;
}
        public void Follow()
        {
            var centre = forest.Origin;
            float x = Mathf.Clamp(game.PartyFeet.x - centre.x, -cameraTravel, cameraTravel);   // midpoint of both heroes in co-op
            game.View.transform.position = new Vector3(centre.x + x, centre.y + Mathf.InverseLerp(cameraTravel - 6, cameraTravel, x), -10);
        }

        public Sprite Portrait(string speaker)
        {
            if (speaker == "Dark King") return game.castle.portrait;
            if (speaker == kenny.displayName) return kenny.portrait;
            if (speaker == innkeeper.displayName) return innkeeper.portrait;
            foreach (var person in patrons)
                if (speaker == person.displayName) return person.portrait;
            return null;
        }

        public void Travel(DungeonRoom destination)
        {
            if (game.State != GameState.Exploring) return;
            if (!game.CanAdvance) return;
            if (destination == forest && game.Room.doorRule != DoorRule.Boss) return;
            if (destination == tavern && game.Room != forest) return;
            if (destination != forest && destination != tavern) return;
            StartCoroutine(Crossing(destination));
        }

        public IEnumerator Fade(float from, float to)
        {
            curtain.gameObject.SetActive(true);
            for (float elapsed = 0; elapsed < fadeSeconds; elapsed += Time.unscaledDeltaTime)
            {
                curtain.color = new Color(0, 0, 0, Mathf.SmoothStep(from, to, elapsed / fadeSeconds));
                yield return null;
            }
            curtain.color = new Color(0, 0, 0, to);
            if (to == 0) curtain.gameObject.SetActive(false);
        }

        IEnumerator Crossing(DungeonRoom destination)
        {
            game.To(GameState.Transition);
            if (destination == tavern)
            {
                foreach (var place in forest.Places)
                    if (place.kind == UseKind.InnDoor) place.OpenEntrance();
                game.Sound("door");
                yield return new WaitForSecondsRealtime(.25f);
            }
            yield return Fade(0, 1);
            game.EnterRoom(destination.index, true);
            yield return null;
            yield return Fade(1, 0);
            if (destination == forest && !MetKenny)
                game.Talk(Story.Lines(kenny.lines, game.SpeakerIsMage), () => MetKenny = true);
            else game.To(GameState.Exploring);
        }

        public void Speak(LanternSpeaker person)
        {
            if (game.State != GameState.Exploring) return;
            game.ClearNotice();
            if (person == innkeeper)
            {
                if (MetInnkeeper) OpenShop();
                else game.Talk(Story.Lines(person.lines, game.SpeakerIsMage), OpenShop);
                return;
            }
            if (person == kenny || Heard(person.id))
            {
                game.Talk(new[] { new Line(person.displayName, person.reminder) });
                return;
            }
            game.Talk(Story.Lines(person.lines, game.SpeakerIsMage), () =>
            {
                if (!heard.Add(person.id)) return;
                game.RefreshDoors();
                if (Ready) game.Talk(new[] { thought.ToLine(game.SpeakerIsMage) });
            });
        }

        void OpenShop()
        {
            MetInnkeeper = true;
            game.ShopSell = false;
            game.To(GameState.Shop);
        }

        public void InspectDoor()
        {
            if (!Ready) game.Notify(tavern.lockedMessage + "  " + Progress);
            else game.To(GameState.ConfirmDeparture);
        }

        public void Leave()
        {
            if (!Leaving && InTavern && Ready && game.State == GameState.ConfirmDeparture)
                StartCoroutine(Departure());
        }

        IEnumerator Departure()
        {
            Leaving = true;
            game.To(GameState.Transition);
            yield return Fade(0, 1);
            var hall = game.castle.entrance;
            bool firstVisit = !hall.Visited;
            game.EnterRoom(hall.index, true);
            yield return null;
            yield return Fade(1, 0);
            Leaving = false;
            if (firstVisit) game.Talk(Story.Lines(hall.entryStory, game.SpeakerIsMage));
            else game.To(GameState.Exploring);
        }
    }
}

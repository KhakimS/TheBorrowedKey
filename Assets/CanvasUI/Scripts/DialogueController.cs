
using UnityEngine;
using UnityEngine.UI;

namespace BorrowedKey
{
    public class DialogueController : MonoBehaviour
    {
        [Header("Game Reference")]
        [SerializeField] private DungeonGame game;

        [Header("Dialogue UI")]
        [SerializeField] private GameObject dialogue;
        [SerializeField] private Image speakerPortrait;
        [SerializeField] private Text speakerName;
        [SerializeField] private Text dialogueContent;
        [SerializeField] private Text dialogueProgress;

        private void Update()
        {
            if (game == null) return;

            bool showDialogue =
                game.State == GameState.Dialogue;

            dialogue.SetActive(showDialogue);

            if (!showDialogue || !game.Hero) return;

            var line = game.CurrentLine;

            // "You" = the hero speaking this moment (in co-op: whoever triggered it).
            speakerName.text = line.speaker == "You" && (!game.Room.InCastle || game.Coop)
                ? game.SpeakerName
                : line.speaker;

            dialogueContent.text = line.text;

            dialogueProgress.text =
                game.LineNumber + " / " +
                game.LineCount + "   -   F, Enter or Space";

            UpdatePortrait(line.speaker);
        }

        private void UpdatePortrait(string speaker)
        {
            var frame = speakerPortrait.transform.parent.gameObject;
            frame.SetActive(speaker != "Narrator");
            if (speaker == "Narrator") return;

            var portrait = game.chapter.Portrait(speaker);
            if (!portrait)
            {
                string actor = speaker == "You" ? game.Speaker.Stats.actor : speaker.ToLowerInvariant();
                portrait = speaker == "Recovered"
    ? PixelArt.Get(game.CurrentLine.text.Contains("Graveheart") ? "Icons/shard" : "Icons/gem")
    : PixelArt.Get("Shell/portrait_" + actor);
            }
            speakerPortrait.sprite = portrait;
            speakerPortrait.preserveAspect = true;
        }

        public void ContinueDialogue()
        {
            if (game.State == GameState.Dialogue && Time.frameCount != game.DialogueFrame &&
                !Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter) &&
                !Input.GetKeyDown(KeyCode.Space) && !Input.GetKeyDown(KeyCode.F))
            {
                game.Advance();
            }
        }
    }
}

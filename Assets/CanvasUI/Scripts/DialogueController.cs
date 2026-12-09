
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

            speakerName.text = line.speaker == "You"
                ? game.Hero.Stats.role.ToString()
                : line.speaker;

            dialogueContent.text = line.text;

            dialogueProgress.text =
                game.LineNumber + " / " +
                game.LineCount + "   ·   F or Enter";

            UpdatePortrait(line.speaker);
        }

        private void UpdatePortrait(string speaker)
        {
            if (speaker == "Recovered")
            {
                speakerPortrait.sprite =
                    PixelArt.Get("Icons/gem");

                speakerPortrait.rectTransform.sizeDelta =
                    new Vector2(35f, 35f);
            }
            else
            {
                bool npc = speaker == "Merchant" ||
                           speaker == "Necromancer";

                string actor = npc
                    ? speaker.ToLowerInvariant()
                    : game.Hero.Stats.actor;

                speakerPortrait.sprite =
                    PixelArt.Get("Shell/portrait_" + actor);

                speakerPortrait.rectTransform.sizeDelta =
                    new Vector2(41.48f, 43.92f);
            }
        }

        public void ContinueDialogue()
        {
            if (game.State == GameState.Dialogue)
            {
                game.Advance();
            }
        }
    }
}

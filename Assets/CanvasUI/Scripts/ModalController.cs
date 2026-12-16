
using UnityEngine;
using UnityEngine.UI;

namespace BorrowedKey
{
    public class ModalController : MonoBehaviour
    {
        [Header("Game Reference")]
        [SerializeField] private DungeonGame game;

        [Header("Modal")]
        [SerializeField] private GameObject modal;
        [SerializeField] private Image modalPanel;
        [SerializeField] private Sprite stonePanel;
        [SerializeField] private Sprite woodPanel;

        [Header("Text")]
        [SerializeField] private Text titleText;
        [SerializeField] private Text infoTitle;
        [SerializeField] private Text infoDescription;
        [SerializeField] private Text primaryLabel;

        [Header("Buttons")]
        [SerializeField] private GameObject secondaryButton;

        private void Update()
        {
            if (game == null) return;
            
            bool paused = game.State == GameState.Paused;
            bool dead = game.State == GameState.Defeated;
            bool won = game.State == GameState.Complete;

            bool showModal = paused || dead || won;

            modal.SetActive(showModal);

            if (!showModal) return;

            modalPanel.sprite = won ? woodPanel : stonePanel;
            secondaryButton.SetActive(!won);

            if (paused)
            {
                titleText.text = "Paused";
                infoTitle.text = game.Room.roomName;

                infoDescription.text =
                    "WASD move · LMB attack · Q / E / R skills\n" +
                    "F interact · I inventory · H heal · M mana";

                primaryLabel.text = "Resume";
            }
            else if (dead)
            {
                titleText.text = "You fell in the dark";
                infoTitle.text = "Escape from the Dungeon";

                infoDescription.text =
                    "The key is still there. Try the lock again.";

                primaryLabel.text =
                    "Retry as " + game.Hero.Stats.role;
            }
            else if (won)
            {
                titleText.text = "Dungeon escaped";
                infoTitle.text = "Level 1 Completed";

                infoDescription.text =
                    game.FoesFallen + " foes defeated · " +
                    game.ChestsOpened + " chests opened · " +
                    game.Hero.Bag.Gold + " gold";

                primaryLabel.text = "Play again";
            }
        }

        public void PrimaryAction()
        {
            switch (game.State)
            {
                case GameState.Paused:
                    game.To(GameState.Exploring);
                    break;

                case GameState.Defeated:
                    game.Restart(true);
                    break;

                case GameState.Complete:
                    game.Restart(false);
                    break;
            }
        }

        public void ReturnToMainMenu()
        {
            game.Restart(false);
        }
    }
}

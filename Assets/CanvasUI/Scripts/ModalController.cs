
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
        [SerializeField] private Text secondaryLabel;

        private void Update()
        {
            if (game == null) return;
            
            bool paused = game.State == GameState.Paused;
            bool dead = game.State == GameState.Defeated;

            bool confirming = game.State == GameState.ConfirmDeparture;
            bool showModal = paused || dead || confirming;

            modal.SetActive(showModal);

            if (!showModal) return;

            modalPanel.sprite = confirming ? woodPanel : stonePanel;
            secondaryButton.SetActive(true);

            secondaryLabel.text = confirming ? "Stay" : "Main menu";
            if (confirming)
            {
                titleText.text = "The North Road";
                infoTitle.text = "The Last Lantern";
                infoDescription.text = "Ready to leave the tavern and fight?";
                primaryLabel.text = "Leave";
            }
            else if (paused)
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
                titleText.text = "You were defeated";
                if (game.HasTavernCheckpoint)
                {
                    infoTitle.text = "The Last Lantern";
                    infoDescription.text = "Wake up at the tavern with full health\nand the gear you left with.";
                    primaryLabel.text = "Retry at tavern";
                }
                else
                {
                    infoTitle.text = "Escape from the Dungeon";
                    infoDescription.text = "Don't give up! The key is still in your cell.";
                    primaryLabel.text = game.Coop ? "Retry together" : "Retry as " + game.Hero.Stats.role;
                }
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

                case GameState.ConfirmDeparture:
                    game.chapter.Leave();
                    break;
            }
        }

        public void ReturnToMainMenu()
        {
            if (game.State == GameState.ConfirmDeparture) game.To(GameState.Exploring);
            else if (game.State == GameState.Defeated || game.State == GameState.Paused) game.Restart(false);
        }
    }
}

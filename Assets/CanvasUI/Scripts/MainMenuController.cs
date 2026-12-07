using UnityEngine;
using UnityEngine.UI;

namespace BorrowedKey
{
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private DungeonGame game;
        [SerializeField] private GameObject mainMenu;

        [SerializeField] private Text soundLabel;
        [SerializeField] private Image soundIcon;

        [SerializeField] private Sprite soundOnSprite;
        [SerializeField] private Sprite soundOffSprite;

        private void Update()
        {
            if (game == null)
                return;

            bool showMenu = game.State == GameState.Title;

            if (mainMenu.activeSelf != showMenu)
            {
                mainMenu.SetActive(showMenu);
            }

            if (showMenu)
            {
                UpdateSoundUI();
            }
        }

        private void UpdateSoundUI()
        {
            soundLabel.text = game.Muted
                ? "Sound off"
                : "Sound on";

            soundIcon.sprite = game.Muted
                ? soundOffSprite
                : soundOnSprite;
        }
    }
}

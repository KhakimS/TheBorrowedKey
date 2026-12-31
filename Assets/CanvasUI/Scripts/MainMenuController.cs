using UnityEngine;
using UnityEngine.UI;

namespace BorrowedKey
{
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private DungeonGame game;
        [SerializeField] private GameObject mainMenu;
        [SerializeField] private GameObject characterSelection;

        [Header("Character Selection")]
        [SerializeField] private Text knightStats;
        [SerializeField] private Text mageStats;

        [SerializeField] private Text[] knightSkillNames;
        [SerializeField] private Text[] mageSkillNames;
        [SerializeField] private Image[] knightSkillIcons;
        [SerializeField] private Image[] mageSkillIcons;

        private void Update()
        {
            if (game == null)
                return;

            bool showMenu = game.State == GameState.Title;
            bool showSelection = game.State == GameState.ChooseClass;

            if (mainMenu.activeSelf != showMenu)
            {
                mainMenu.SetActive(showMenu);
            }
            if (characterSelection != null && characterSelection.activeSelf != showSelection)
            {
                characterSelection.SetActive(showSelection);

                if (showSelection)
                {
                    UpdateCharacterSelectionUI();
                }
            }
        }

        public void BackToMainMenu()
        {
            game.To(GameState.Title);
        }

        public void ChooseKnight()
        {
            game.PickClass(HeroClass.Knight);
        }

        public void ChooseMage()
        {
            game.PickClass(HeroClass.Mage);
        }

        // Local co-op: Player 1 Knight (WASD), Player 2 Mage (arrow keys). Hook a button's On Click to this.
        public void ChooseCoop()
        {
            game.PickClass(HeroClass.Knight, true);
        }

        private void UpdateCharacterSelectionUI()
        {
            foreach (ClassData data in game.classes)
            {
                if (data.role == HeroClass.Knight)
                {
                    knightStats.text =
                        $"{data.health} HP / {data.defence} Defence";

                    for (int i = 0; i < 3; i++)
                    {
                        knightSkillNames[i].text = data.abilities[i];

                        knightSkillIcons[i].sprite =
                            PixelArt.Get("Icons/" + data.icons[i]);
                    }
                }
                else if (data.role == HeroClass.Mage)
                {
                    mageStats.text =
                        $"{data.health} HP / {data.mana} MP / {data.defence} Defence";

                    for (int i = 0; i < 3; i++)
                    {
                        mageSkillNames[i].text = data.abilities[i];

                        mageSkillIcons[i].sprite =
                            PixelArt.Get("Icons/" + data.icons[i]);
                    }
                }
            }
        }
    }
}

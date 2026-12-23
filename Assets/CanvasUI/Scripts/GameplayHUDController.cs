using UnityEngine;
using UnityEngine.UI;

namespace BorrowedKey
{
    public class GameplayHUDController : MonoBehaviour
    {
        [Header("Game Reference")]
        [SerializeField] private DungeonGame game;

        [Header("HUD Panels")]
        [SerializeField] private GameObject gameplayHUD;
        [SerializeField] private GameObject hotbar;
        [SerializeField] private GameObject interactionPrompt;
        [SerializeField] private GameObject noticePanel;
        [Header("Player Status")]
        [SerializeField] private RectTransform playerStatusPanel;
        [SerializeField] private Image playerPortrait;
        [SerializeField] private Text className;

        [SerializeField] private Image healthBarFill;
        [SerializeField] private Text healthText;

        [SerializeField] private GameObject manaBarFrame;
        [SerializeField] private Image manaBarFill;
        [SerializeField] private Text manaText;
        [Header("Quest")]
        [SerializeField] private Text roomProgressText;
        [SerializeField] private Text objectiveText;
        [SerializeField] private Text mainQuestText;

        [Header("Currency")]
        [SerializeField] private Text goldText;

        [Header("Boss Status")]
        [SerializeField] private GameObject bossStatusPanel;
        [SerializeField] private Text bossNameText;
        [SerializeField] private Image bossHealthBarFill;
        [Header("HUD Buttons")]
        [SerializeField] private Button inventoryButton;
        [SerializeField] private Button pauseButton;
        [Header("Hotbar")]
        [SerializeField] private Image attackIcon;
        [SerializeField] private Image[] skillIcons;

        [SerializeField] private GameObject manaPotionSlot;
        [SerializeField] private Text healthPotionCount;
        [SerializeField] private Text manaPotionCount;
        [Header("Skill Cooldowns")]
        [SerializeField] private GameObject[] cooldownOverlays;
        [SerializeField] private Text[] cooldownTexts;
        [Header("HUD Messages")]
        [SerializeField] private Text promptText;
        [SerializeField] private Text noticeText;
        [Header("Hotbar Hover")]
        [SerializeField] private Image[] slotBackgrounds;
        [SerializeField] private Sprite normalSlotSprite;
        [SerializeField] private Sprite selectedSlotSprite;
        private void Update()
        {
            if (game == null)
                return;

            bool exploring = game.State == GameState.Exploring;
            bool dialogue = game.State == GameState.Dialogue && !game.chapter.Leaving && !game.castle.Won;
            inventoryButton.interactable = exploring;
            pauseButton.interactable = exploring;
            gameplayHUD.SetActive(exploring || dialogue);

            hotbar.SetActive(exploring);
            interactionPrompt.SetActive(exploring);

            noticePanel.SetActive(
                exploring &&
                Time.unscaledTime < game.NoticeUntil
            );
            if (exploring || dialogue)
            {
                UpdatePlayerStatus();
                UpdateQuest();
                UpdateCurrency();
            }

            UpdateBossStatus();
            if (exploring)
            {
                UpdateHotbar();
                UpdateCooldowns();
                UpdateInteractionPrompt();
                UpdateNotice();
                UpdateHotbarHover();
            }
        }
        private void UpdatePlayerStatus()
        {
            var h = game.Hero;

            if (!h || !game.Room)
                return;

            bool mage = game.IsMage;

            // Panel size and position
            playerStatusPanel.sizeDelta =
                new Vector2(157f, mage ? 56f : 42f);

            playerStatusPanel.anchoredPosition =
                new Vector2(84.5f, mage ? -33f : -26f);

            // Class information
            className.text = h.Stats.role.ToString();

            playerPortrait.sprite =
                PixelArt.Get("Shell/portrait_" + h.Stats.actor);

            // Health
            healthBarFill.fillAmount =
                h.Health / (float)h.Stats.health;

            healthText.text =
                h.Health + "/" + h.Stats.health;

            // Mana visibility
            manaBarFrame.SetActive(mage);
            manaText.gameObject.SetActive(mage);

            if (mage)
            {
                manaBarFill.fillAmount =
                    h.Mana / h.Stats.mana;

                manaText.text =
                    Mathf.FloorToInt(h.Mana) + "/" + h.Stats.mana;
            }
        }
        private void UpdateQuest()
        {
            if (!game.Room)
                return;

            roomProgressText.text = game.Room.InCastle ? $"Castle {game.Room.castleStage}/3  ·  {game.Room.roomName}" :
                game.Room.Peaceful ? game.Room.roomName :
                $"{game.Room.DungeonStage}/{game.DungeonStages}  -  {game.Room.roomName}";
            mainQuestText.text = game.chapter.MainQuest;
            objectiveText.text = game.Objective;
        }
        private void UpdateCurrency()
        {
            var h = game.Hero;

            if (!h)
                return;

            goldText.text = h.Bag.Gold.ToString();
        }
        private void UpdateBossStatus()
        {
            var boss = game.Boss;

            bool showBoss =
                boss && game.State == GameState.Exploring;

            bossStatusPanel.SetActive(showBoss);

            if (!showBoss)
                return;

            bossNameText.text = boss.BossTitle;

            bossHealthBarFill.fillAmount =
                boss.Health / (float)boss.MaxHealth;
        }
        public void OpenInventory()
        {
            if (game.State == GameState.Exploring)
            {
                game.To(GameState.Inventory);
            }
        }

        public void OpenPauseMenu()
        {
            if (game.State == GameState.Exploring)
            {
                game.To(GameState.Paused);
            }
        }
        private void UpdateHotbar()
        {
            var h = game.Hero;

            if (!h)
                return;

            bool mage = game.IsMage;

            // Basic attack icon
            attackIcon.sprite = h.Bag.Weapon
                ? PixelArt.Get("Icons/" + h.Bag.Weapon.icon)
                : PixelArt.Get(mage ? "Effects/impact2" : "Effects/slash1");

            // Class skill icons
            for (int i = 0; i < 3; i++)
            {
                skillIcons[i].sprite =
                    PixelArt.Get("Icons/" + h.Stats.icons[i]);
            }

            // Health potion count
            healthPotionCount.text =
                h.Bag.Count("red").ToString();

            // Mana potion visibility and count
            manaPotionSlot.SetActive(mage);

            if (mage)
            {
                manaPotionCount.text =
                    h.Bag.Count("blue").ToString();
            }
        }
        private void UpdateCooldowns()
        {
            var h = game.Hero;

            if (!h)
                return;

            for (int i = 0; i < 3; i++)
            {
                float cooldown = h.ReadyIn[i];

                bool coolingDown = cooldown > 0f;

                cooldownOverlays[i].SetActive(coolingDown);

                if (coolingDown)
                {
                    cooldownTexts[i].text =
                        cooldown.ToString("0.0");
                }
            }
        }
        private void UpdateInteractionPrompt()
        {
            if (!game.Room)
                return;

            if (game.Nearest)
            {
                promptText.text =
                    "[F] " + game.Nearest.Prompt;
            }
            else
            {
                // Each room's "Controls Hint" field (Inspector); empty = inventory/pause hint.
                promptText.text =
                    game.Room.ControlsHint;
            }

            promptText.color = game.Nearest
                ? new Color32(255, 207, 91, 255)
                : new Color32(255, 244, 216, 255);
        }
        private void UpdateNotice()
        {
            if (Time.unscaledTime < game.NoticeUntil)
            {
                var panel = (RectTransform)noticePanel.transform;
                bool castle = game.Room && game.Room.InCastle;
                panel.anchorMin = panel.anchorMax = new Vector2(.5f, castle ? 1 : 0);
                panel.anchoredPosition = new Vector2(0, castle ? -72 : 83.5f);
                noticeText.text = game.Notice;
            }
        }
        private void UpdateHotbarHover()
        {
            var h = game.Hero;

            if (!h)
                return;

            bool mage = game.IsMage;

            for (int i = 0; i < slotBackgrounds.Length; i++)
            {
                Image slot = slotBackgrounds[i];

                bool over =
                    slot.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(
                        slot.rectTransform,
                        Input.mousePosition,
                        null
                    );

                slot.sprite = over
                    ? selectedSlotSprite
                    : normalSlotSprite;

                if (!over || game.Nearest)
                    continue;

                if (i == 0)
                {
                    promptText.text =
                        mage ? "Arcane Bolt" : "Strike";
                }
                else if (i >= 1 && i <= 3)
                {
                    promptText.text =
                        h.Stats.abilities[i - 1];
                }
                else if (i == 4)
                {
                    promptText.text = "Healing potion";
                }
                else if (i == 5)
                {
                    promptText.text = "Mana potion";
                }
            }
        }
        public void UseSkill(int slot)
        {
            if (game.State != GameState.Exploring || !game.Hero)
                return;

            game.Hero.Ability(slot, game.Hero.Facing);
        }

        public void UseHealthPotion()
        {
            if (game.State != GameState.Exploring || !game.Hero)
                return;

            game.Hero.Drink(false);
        }

        public void UseManaPotion()
        {
            if (game.State != GameState.Exploring || !game.Hero)
                return;

            game.Hero.Drink(true);
        }
    }
}

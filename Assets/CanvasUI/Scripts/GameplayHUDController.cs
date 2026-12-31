using System.Collections.Generic;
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
            if (partnerBar != null) partnerBar.root.gameObject.SetActive(exploring);
            interactionPrompt.SetActive(exploring);
            if (partnerPromptRoot) partnerPromptRoot.gameObject.SetActive(exploring);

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
                UpdateInteractionPrompt();
                UpdateNotice();
                UpdateHotbarHover();
            }
        }
        // One player's status box: the original from the scene, or a copy of it for Player 2 in co-op.
        sealed class StatusView
        {
            public RectTransform panel;
            public Image portrait, healthFill, manaFill;
            public Text name, healthText, manaText;
            public GameObject manaFrame;
        }
        StatusView playerView, partnerView;

        StatusView MainView() => playerView ??= new StatusView
        {
            panel = playerStatusPanel, portrait = playerPortrait, name = className,
            healthFill = healthBarFill, healthText = healthText,
            manaFrame = manaBarFrame, manaFill = manaBarFill, manaText = manaText
        };

        // Finds the part of a copied UI object that matches a part of the original (same child path).
        static T Twin<T>(Component original, Transform source, Transform copy) where T : Component
        {
            if (!original) return null;
            var parts = new List<string>();
            var t = original.transform;
            while (t && t != source) { parts.Insert(0, t.name); t = t.parent; }
            if (t != source) return null;   // not inside the original object
            var found = parts.Count == 0 ? copy : copy.Find(string.Join("/", parts));
            return found ? found.GetComponent<T>() : null;
        }

        // Co-op: copy Player 1's box once and find the same parts inside the copy.
        StatusView PartnerView()
        {
            if (partnerView != null) return partnerView;
            var copy = Instantiate(playerStatusPanel, playerStatusPanel.parent);
            copy.name = "Player 2 Status";
            T Twin<T>(Component original) where T : Component => GameplayHUDController.Twin<T>(original, playerStatusPanel, copy);
            var frame = Twin<Transform>(manaBarFrame ? manaBarFrame.transform : null);
            return partnerView = new StatusView
            {
                panel = copy, portrait = Twin<Image>(playerPortrait), name = Twin<Text>(className),
                healthFill = Twin<Image>(healthBarFill), healthText = Twin<Text>(healthText),
                manaFrame = frame ? frame.gameObject : null, manaFill = Twin<Image>(manaBarFill), manaText = Twin<Text>(manaText)
            };
        }

        private void UpdatePlayerStatus()
        {
            var h = game.Hero;

            if (!h || !game.Room)
                return;

            var main = MainView();
            DrawStatus(main, h, 0f);
            if (game.Coop)
            {
                // Player 2's box sits right under Player 1's.
                float top = main.panel.anchoredPosition.y - main.panel.sizeDelta.y / 2f - 6f;
                DrawStatus(PartnerView(), game.Partner, top);
            }
        }

        private void DrawStatus(StatusView v, PlayerHero h, float below)
        {
            bool mage = h.IsMage;
            float height = mage ? 56f : 42f;

            // Panel size and position (Player 1 at the top, Player 2 under it)
            v.panel.sizeDelta = new Vector2(157f, height);
            v.panel.anchoredPosition = below == 0f
                ? new Vector2(84.5f, mage ? -33f : -26f)
                : new Vector2(84.5f, below - height / 2f);

            // Class information
            if (v.name)
            {
                v.name.supportRichText = true;
                v.name.horizontalOverflow = HorizontalWrapMode.Overflow;
                v.name.text = !game.Coop ? h.Stats.role.ToString()
                    : (h == game.Hero ? "P1 " : "P2 ") + h.Stats.role + "   <color=#FFCF5B>" + h.Bag.Gold + " gold</color>";
            }
            if (v.portrait)
            {
                v.portrait.sprite = PixelArt.Get("Shell/portrait_" + h.Stats.actor);
                v.portrait.color = h.Down ? new Color(.45f, .45f, .45f) : Color.white;
            }

            // Health (a downed hero shows how far their partner is with helping them up)
            if (v.healthFill) v.healthFill.fillAmount = h.Health / (float)h.Stats.health;
            if (v.healthText)
                v.healthText.text = !h.Down ? h.Health + "/" + h.Stats.health
                    : h.ReviveProgress > 0 ? "Reviving " + Mathf.RoundToInt(100 * h.ReviveProgress / game.reviveSeconds) + "%"
                    : "DOWN";

            // Mana visibility
            if (v.manaFrame) v.manaFrame.SetActive(mage);
            if (v.manaText) v.manaText.gameObject.SetActive(mage);

            if (mage)
            {
                if (v.manaFill) v.manaFill.fillAmount = h.Mana / h.Stats.mana;
                if (v.manaText) v.manaText.text = Mathf.FloorToInt(h.Mana) + "/" + h.Stats.mana;
            }
        }
        private void UpdateQuest()
        {
            if (!game.Room)
                return;

            roomProgressText.text = game.Room.InCastle ? $"Castle {game.Room.castleStage}/3  ·  {game.Room.roomName}" :
                game.Room.Peaceful || game.InTraining ? game.Room.roomName :
                $"{game.Room.DungeonStage}/{game.DungeonStages}  -  {game.Room.roomName}";
            mainQuestText.text = game.chapter.MainQuest;
            objectiveText.text = game.Objective;
        }
        private void UpdateCurrency()
        {
            var h = game.Hero;

            if (!h)
                return;

            // Co-op: each player's gold is in their own status box instead (see DrawStatus).
            var box = goldText.transform.parent.gameObject;
            if (box.activeSelf == game.Coop) box.SetActive(!game.Coop);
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
        // One player's hotbar: the original from the scene, or a copy of it for Player 2 in co-op.
        sealed class HotbarView
        {
            public RectTransform root;
            public Image attack;
            public Image[] skills;
            public GameObject manaSlot;
            public Text healCount, manaCount;
            public GameObject[] overlays;
            public Text[] cooldowns, hotkeys;
            public bool labelled;
        }
        HotbarView mainBar, partnerBar;

        static Text HotkeyOf(Component slot)
        {
            var label = slot ? slot.transform.Find("HotkeyText") : null;
            return label ? label.GetComponent<Text>() : null;
        }

        HotbarView MainBar() => mainBar ??= new HotbarView
        {
            root = (RectTransform)hotbar.transform, attack = attackIcon, skills = skillIcons,
            manaSlot = manaPotionSlot, healCount = healthPotionCount, manaCount = manaPotionCount,
            overlays = cooldownOverlays, cooldowns = cooldownTexts,
            hotkeys = System.Array.ConvertAll(slotBackgrounds, HotkeyOf)
        };

        // Co-op: copy the hotbar once for Player 2. Its buttons are switched off (no mouse in co-op,
        // and the copied click events would still fire Player 1's skills).
        HotbarView PartnerBar()
        {
            if (partnerBar != null) return partnerBar;
            var source = hotbar.transform;
            var copy = Instantiate(hotbar, source.parent).transform;
            copy.name = "Player 2 Hotbar";
            foreach (var button in copy.GetComponentsInChildren<Button>(true)) button.enabled = false;
            T Twin<T>(Component original) where T : Component => GameplayHUDController.Twin<T>(original, source, copy);
            GameObject TwinObject(GameObject original) { var t = Twin<Transform>(original ? original.transform : null); return t ? t.gameObject : null; }
            return partnerBar = new HotbarView
            {
                root = (RectTransform)copy, attack = Twin<Image>(attackIcon),
                skills = System.Array.ConvertAll(skillIcons, i => Twin<Image>(i)),
                manaSlot = TwinObject(manaPotionSlot),
                healCount = Twin<Text>(healthPotionCount), manaCount = Twin<Text>(manaPotionCount),
                overlays = System.Array.ConvertAll(cooldownOverlays, TwinObject),
                cooldowns = System.Array.ConvertAll(cooldownTexts, t => Twin<Text>(t)),
                hotkeys = System.Array.ConvertAll(slotBackgrounds, s => HotkeyOf(Twin<Image>(s)))
            };
        }

        private void UpdateHotbar()
        {
            if (!game.Hero)
                return;

            var main = MainBar();
            if (!game.Coop)
            {
                DrawHotbar(main, game.Hero);
                return;
            }
            // Co-op: Player 1's hotbar on the left half of the screen, Player 2's on the right.
            var partner = PartnerBar();
            partner.root.gameObject.SetActive(true);
            main.root.anchoredPosition = new Vector2(-160f, main.root.anchoredPosition.y);
            partner.root.anchoredPosition = new Vector2(160f, main.root.anchoredPosition.y);
            DrawHotbar(main, game.Hero);
            DrawHotbar(partner, game.Partner);
        }

        private void DrawHotbar(HotbarView v, PlayerHero h)
        {
            bool mage = h.IsMage;

            // Basic attack icon
            if (v.attack)
                v.attack.sprite = h.Bag.Weapon
                    ? PixelArt.Get("Icons/" + h.Bag.Weapon.icon)
                    : PixelArt.Get(mage ? "Effects/impact2" : "Effects/slash1");

            // Class skill icons
            for (int i = 0; i < 3 && i < v.skills.Length; i++)
                if (v.skills[i]) v.skills[i].sprite = PixelArt.Get("Icons/" + h.Stats.icons[i]);

            // Potion counts (mana only for the Mage)
            if (v.healCount) v.healCount.text = h.Bag.Count("red").ToString();
            if (v.manaSlot) v.manaSlot.SetActive(mage);
            if (mage && v.manaCount) v.manaCount.text = h.Bag.Count("blue").ToString();

            // Skill cooldowns
            for (int i = 0; i < 3 && i < v.overlays.Length; i++)
            {
                float cooldown = h.ReadyIn[i];
                bool coolingDown = cooldown > 0f;
                if (v.overlays[i]) v.overlays[i].SetActive(coolingDown);
                if (coolingDown && i < v.cooldowns.Length && v.cooldowns[i])
                    v.cooldowns[i].text = cooldown.ToString("0.0");
            }

            // Co-op: show each player's own keys on their slots (set once).
            if (h.Keys == null || v.labelled)
                return;
            var k = h.Keys;
            var keys = new[] { k.attack, k.skill1, k.skill2, k.skill3, k.healPotion, k.manaPotion };
            for (int i = 0; i < keys.Length && i < v.hotkeys.Length; i++)
            {
                if (!v.hotkeys[i]) continue;
                v.hotkeys[i].text = HeroKeys.Name(keys[i]);
                v.hotkeys[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            v.labelled = true;
        }
        Text partnerPrompt;
        RectTransform partnerPromptRoot;

        // Co-op: Player 1's prompt above their hotbar (left), a copy for Player 2 above theirs (right).
        // Each shows what that player can use right now, or that player's own controls.
        private void UpdateCoopPrompts()
        {
            var main = (RectTransform)interactionPrompt.transform;
            if (!partnerPrompt)
            {
                var copy = Instantiate(interactionPrompt, main.parent);
                copy.name = "Player 2 Prompt";
                partnerPromptRoot = (RectTransform)copy.transform;
                partnerPrompt = Twin<Text>(promptText, main, partnerPromptRoot);
                FitInside(promptText, main);
                FitInside(partnerPrompt, partnerPromptRoot);
            }
            if (!partnerPrompt) return;
            partnerPromptRoot.gameObject.SetActive(interactionPrompt.activeSelf);
            main.anchoredPosition = new Vector2(-160f, main.anchoredPosition.y);
            partnerPromptRoot.anchoredPosition = new Vector2(160f, main.anchoredPosition.y);
            DrawPrompt(promptText, game.Hero);
            DrawPrompt(partnerPrompt, game.Partner);
        }

        // Keep a prompt's text inside its box: same width as the box minus a margin, shrinking the font if needed.
        static void FitInside(Text text, RectTransform box)
        {
            if (!text) return;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(box.sizeDelta.x - 12f, box.sizeDelta.y);
            rect.anchoredPosition = new Vector2(0f, rect.anchoredPosition.y);
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = Mathf.Max(6, text.fontSize - 5);
        }

        void DrawPrompt(Text text, PlayerHero h)
        {
            var near = h.Down ? null : game.NearestTo(h);
            text.text = near ? "[" + h.Keys.InteractName + "] " + near.Prompt
                : h.Down ? "Down: your partner can revive you"
                : h.Keys.Hint;
            text.color = near ? new Color32(255, 207, 91, 255) : new Color32(255, 244, 216, 255);
        }

        private void UpdateInteractionPrompt()
        {
            if (!game.Room)
                return;
            if (game.Coop && game.Partner && game.Partner.Keys != null)
            {
                UpdateCoopPrompts();
                return;
            }

            if (game.Nearest)
            {
                promptText.text =
                    "[" + game.InteractKey + "] " + game.Nearest.Prompt;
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

            bool mage = h.IsMage;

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

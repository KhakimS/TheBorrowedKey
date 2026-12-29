using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BorrowedKey
{
    // The dungeon merchant and the innkeeper share the same Canvas and trade controls.
    public sealed class InnShopController : MonoBehaviour
    {
        [Serializable]
        public class Row
        {
            public Button select;
            public Image icon;
            public Text title, stats, value;
        }

        public DungeonGame game;
        public DungeonHud hud;
        public GameObject panel;
        public Text shopkeeper;
        public Button buy, sell, close, ask, previous, next, action;
        public Row[] rows;
        public Text balance, page, title, power, description, reason, actionLabel;
        public Image preview;
        public Color selectedColor = new Color32(255, 208, 92, 255);
        public Color defaultColor = new Color32(255, 244, 216, 255);

        ItemData[] items;
        int selected;
        Inventory Bag => game.Hero.Bag;
        int Offset => selected / rows.Length * rows.Length;
        // Co-op uses the split-screen shop in DungeonHud instead (P1 left, P2 right).
        bool Open => game.State == GameState.Shop && !game.Coop;

        void Awake()
        {
            panel.SetActive(false);
            buy.onClick.AddListener(() => List(false));
            sell.onClick.AddListener(() => List(true));
            close.onClick.AddListener(() => { if (Open) game.To(GameState.Exploring); });
            previous.onClick.AddListener(() => Select(Offset - rows.Length));
            next.onClick.AddListener(() => Select(Offset + rows.Length));
            ask.onClick.AddListener(game.AskMerchant);
            action.onClick.AddListener(Trade);
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i].select.onClick.AddListener(() => Select(Offset + row));
            }
        }

        void LateUpdate()
        {
            if (panel.activeSelf == Open) return;
            panel.SetActive(Open);
            if (!Open) return;

            bool atInn = game.chapter.InTavern;
            shopkeeper.text = atInn ? "Innkeeper" : "Merchant";
            ask.gameObject.SetActive(!atInn);
            List(game.ShopSell);
        }

        void List(bool selling)
        {
            game.ShopSell = selling;
            selected = selling ? 0 : Mathf.Max(0, Array.FindIndex(hud.Stock, it => it.Fits(Bag.Hero)));
            Refresh();
        }

        void Select(int index)
        {
            if (index < 0 || index >= items.Length) return;
            selected = index;
            Draw("");
        }

        void Trade()
        {
            if (!Open || items.Length == 0 || !hud.Trade(items[selected])) return;
            Refresh(game.Notice);
        }

        void Refresh(string message = "")
        {
            items = game.ShopSell
                ? Bag.Counts.Keys.Select(id => Bag.Catalog[id]).OrderBy(it => it.kind).ThenBy(it => it.title).ToArray()
                : hud.Stock;
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, items.Length - 1));
            Draw(message);
        }

        string Stats(ItemData item)
        {
            string who = item.affinity == Affinity.Any ? "Both classes" : item.affinity.ToString();
            if (item.kind == ItemKind.Armour) return $"{who}  ·  +{item.power} DEF";
            if (item.kind != ItemKind.Weapon) return who + "  -  " + item.Stat;
            int delta = item.power - game.Hero.Attack;
            return $"{who}  -  {item.power} ATK ({delta:+0;-0;0})";
        }

        void Draw(string message)
        {
            bool selling = game.ShopSell;
            balance.text = $"{Bag.Hero}  /  {game.Hero.Attack} ATK  /  {game.Hero.Defence} DEF  /  {Bag.Gold} G";
            buy.interactable = selling;
            sell.interactable = !selling;
            previous.interactable = Offset > 0;
            next.interactable = Offset + rows.Length < items.Length;
            bool paging = items.Length > rows.Length;
            previous.gameObject.SetActive(paging);
            next.gameObject.SetActive(paging);
            page.text = paging ? $"{Offset / rows.Length + 1} / {(items.Length + rows.Length - 1) / rows.Length}" :
                selling ? "You can't sell gear you're using" : "Equip gear in your inventory (I)";
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                int n = Offset + i;
                row.select.gameObject.SetActive(n < items.Length);
                if (n >= items.Length) continue;
                var item = items[n];
                row.icon.sprite = PixelArt.Get("Icons/" + item.icon);
                row.title.text = item.title + (selling && Bag.Count(item.id) > 1 ? " x" + Bag.Count(item.id) : "");
                row.title.color = selected == n ? selectedColor : defaultColor;
                row.stats.text = Stats(item);
                row.value.text = (selling ? item.sellPrice : item.buyPrice) + " G";
            }

            preview.enabled = items.Length > 0;
            if (items.Length == 0)
            {
                title.text = "Empty";
                description.text = reason.text = power.text = actionLabel.text = "";
                action.interactable = false;
                return;
            }

            var chosen = items[selected];
            preview.sprite = PixelArt.Get("Icons/" + chosen.icon);
            title.text = chosen.title;
            power.text = Stats(chosen);
            description.text = chosen.description;
            string blocked = "";
            if (selling && !Bag.CanSell(chosen))
                blocked = Bag.Equipped(chosen) ? "You're using this" : "You can't sell this";
            else if (!selling && !chosen.Fits(Bag.Hero)) blocked = chosen.affinity + " only";
            else if (!selling && Bag.Gold < chosen.buyPrice) blocked = $"Need {chosen.buyPrice - Bag.Gold} more gold";
            if (!selling && message.Length == 0 && chosen.kind == ItemKind.Healing)
                message = $"Owned {Bag.Count(chosen.id)}   /   H to drink";
            if (!selling && message.Length == 0 && chosen.kind == ItemKind.Armour)
                message = Bag.Equipped(chosen) ? "Equipped" : $"Defence   {game.Hero.Defence} to {game.Hero.Stats.defence + chosen.power}";
            reason.text = blocked.Length == 0 ? message : blocked;
            action.interactable = blocked.Length == 0;
            actionLabel.text = (selling ? "Sell  " + chosen.sellPrice : "Buy  " + chosen.buyPrice) + " G";
        }
    }
}

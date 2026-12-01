using UnityEngine;

namespace BorrowedKey
{
    public enum HeroClass { Knight, Mage }
    public enum ItemKind { Weapon, Armour, Healing, Mana, Treasure, Quest }
    public enum Rarity { Common, Uncommon, Rare, Epic }
    public enum Affinity { Any, Knight, Mage }

    [CreateAssetMenu(menuName = "Borrowed Key/Item")]
    public sealed class ItemData : ScriptableObject
    {
        public string id, title, icon;
        [TextArea] public string description;
        public ItemKind kind;
        public Rarity rarity;
        public Affinity affinity;
        public int power, buyPrice, sellPrice;
        public bool Fits(HeroClass hero) => affinity == Affinity.Any || (int)affinity == (int)hero + 1;
        public string Stat => kind == ItemKind.Weapon ? "+" + power + " attack" :
            kind == ItemKind.Armour ? "+" + power + " defence" :
            kind == ItemKind.Healing ? "+" + power + " health" :
            kind == ItemKind.Mana ? "+" + power + " mana" : kind == ItemKind.Quest ? "Quest item" : "Trade good";
    }
}

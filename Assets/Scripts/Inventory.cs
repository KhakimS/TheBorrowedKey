using System.Collections.Generic;
using UnityEngine;

namespace BorrowedKey
{
    public sealed class Inventory
    {
        public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
        public readonly Dictionary<string, ItemData> Catalog = new Dictionary<string, ItemData>();
        public readonly HeroClass Hero;
        public int Gold { get; private set; }
        public ItemData Weapon { get; private set; }
        public ItemData Armour { get; private set; }
        public Inventory(ClassData stats)
        {
            Hero = stats.role;
            foreach (var item in Resources.LoadAll<ItemData>("Items")) Catalog.Add(item.id, item);
        }
        public void RecoverKit(ClassData stats)
        {
            if (Weapon) return;
            Add(stats.startingWeapon);
            Equip(Catalog[stats.startingWeapon]);
            Add("red", 2);
            if (Hero == HeroClass.Mage) Add("blue");
        }
        public int Count(string id) => Counts.TryGetValue(id, out int count) ? count : 0;
        public void AddGold(int amount) { if (amount > 0) Gold += amount; }
        public void Add(string id, int count = 1)
        {
            if (count > 0 && Catalog.ContainsKey(id)) Counts[id] = Count(id) + count;
        }
        public bool Take(string id)
        {
            int count = Count(id);
            if (count == 0) return false;
            if (count == 1) Counts.Remove(id); else Counts[id] = count - 1;
            return true;
        }
        public bool Equipped(ItemData item) => item == Weapon || item == Armour;
        public bool Equip(ItemData item)
        {
            if (Count(item.id) == 0 || !item.Fits(Hero)) return false;
            if (item.kind == ItemKind.Weapon) Weapon = item;
            else if (item.kind == ItemKind.Armour) Armour = item;
            else return false;
            return true;
        }
        public bool Buy(ItemData item)
        {
            if (item.buyPrice <= 0 || Gold < item.buyPrice || !item.Fits(Hero)) return false;
            Gold -= item.buyPrice; Add(item.id); return true;
        }
        public bool Sell(ItemData item)
        {
            if (item.sellPrice <= 0 || Count(item.id) <= (Equipped(item) ? 1 : 0)) return false;
            if (!Take(item.id)) return false;
            AddGold(item.sellPrice); return true;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace BorrowedKey
{
    public sealed class Inventory
    {
        readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        public IReadOnlyDictionary<string, int> Counts => counts;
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

        // Keep item IDs and counts independent of both the live bag and the scene.
        internal sealed class Snapshot
        {
            readonly Dictionary<string, int> items;
            readonly int gold;
            readonly string weapon, armour;

            internal Snapshot(Inventory bag)
            {
                items = new Dictionary<string, int>(bag.counts);
                gold = bag.Gold;
                weapon = bag.Weapon?.id;
                armour = bag.Armour?.id;
            }

            internal void Restore(Inventory bag)
            {
                bag.counts.Clear();
                foreach (var item in items) bag.counts.Add(item.Key, item.Value);
                bag.Gold = gold;
                bag.Weapon = weapon == null ? null : bag.Catalog[weapon];
                bag.Armour = armour == null ? null : bag.Catalog[armour];
            }
        }

        public void RecoverSupplies()
        {
            Add("red", 2);
            if (Hero == HeroClass.Mage) Add("blue");
        }
        public int Count(string id) => Counts.TryGetValue(id, out int count) ? count : 0;
        public void AddGold(int amount) { if (amount > 0) Gold += amount; }
        public void Add(string id, int count = 1)
        {
            // Loot and story rewards cannot grant weapons. Only a purchase can.
            if (count > 0 && Catalog.TryGetValue(id, out var item) && item.kind != ItemKind.Weapon)
                counts[id] = Count(id) + count;
        }
        public bool Take(string id)
        {
            int count = Count(id);
            if (count == 0) return false;
            if (count == 1) counts.Remove(id); else counts[id] = count - 1;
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
            if (!item || !Catalog.TryGetValue(item.id, out var listed) || listed != item ||
                item.buyPrice <= 0 || Gold < item.buyPrice || !item.Fits(Hero)) return false;
            Gold -= item.buyPrice;
            counts[item.id] = Count(item.id) + 1;
            return true;
        }
        public bool CanSell(ItemData item) => item.kind != ItemKind.Quest && item.sellPrice > 0 &&
            Count(item.id) > (Equipped(item) ? 1 : 0);
        public bool Sell(ItemData item)
        {
            if (!CanSell(item)) return false;
            if (!Take(item.id)) return false;
            AddGold(item.sellPrice); return true;
        }
    }
}

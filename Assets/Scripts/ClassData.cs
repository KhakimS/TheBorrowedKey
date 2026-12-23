using UnityEngine;

namespace BorrowedKey
{
    [CreateAssetMenu(menuName = "Borrowed Key/Class")]
    public sealed class ClassData : ScriptableObject
    {
        public HeroClass role;
        public string actor;
        [Min(1)] public int baseAttack = 10;
        public int health, mana, defence;
        public float speed;
        public string[] abilities, icons;
        public float[] cooldowns;
        public int[] costs;
    }
}

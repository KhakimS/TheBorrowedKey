using System;

namespace BorrowedKey
{
    public readonly struct Line
    {
        public readonly string speaker, text;
        public Line(string speaker, string text) { this.speaker=speaker; this.text=text; }
    }
    public static class Story
    {
        static Line Self(string s) => new Line("You",s);
        static Line Seller(string s) => new Line("Merchant",s);
        static Line Boss(string s) => new Line("Necromancer",s);
        public static Line[] Opening(bool mage) => new[] {
            Self(mage ? "Cold stone. No staff. The last thing I remember is a bone hand closing around my wrist."
                      : "Stone under my cheek. They took my good sword. I still have the nick on my wrist where the skeleton bound it."),
            Self("Something brass is rocking on the floor. A key. Whoever threw it through the bars has already gone.") };
        public static Line[] Key => new[]{Self("Three teeth, and a length of black thread tied through the bow. Warm, too. Someone was here a moment ago.")};
        public static Line[] Gate(bool mage) => new[]{Self(mage ? "The lock gives. That broken length of ash by the door still holds a spark." : "The lock gives. A guard left an old sword by the door. It'll do.")};
        public static Line[] Entry(int room, bool mage)
        {
            switch(room) {
                case RoomIndex.Corridor:return new[]{Self("The archer is watching the far door. If I move first, I can get inside its line of fire.")};
                case RoomIndex.Storehouse:return new[]{Self("My pack had a brass clasp like that. They piled everything they took from us in here.")};
                case RoomIndex.Crypt:return new[]{Self(mage?"The dust shifts against the draught. There's a hollow behind the western tomb.":"Fresh scratches by the western tomb. Something heavy has been dragged across the floor.")};
                case RoomIndex.OrcWarren:return new[]{Self("Straw, gnawed bones, a cookfire still warm. Orcs. So that's what dragged the tomb slab."),
                    Self(mage?"They swing wide and slow. Keep my distance and let the frost do the work.":"They swing wide and slow. Wait for the axe to drop, then step in.")};
                case RoomIndex.Merchant:return new[]{Seller("Hands where I can see them. Ah. Still flesh, then. Come to the counter before you open that door.")};
                case RoomIndex.Sanctum:return new[]{Boss("I set six wards and posted two guards. Yet here you are, smelling of rust and carrying a key I buried."),
                    Self("Who else has one?"),Boss("Ask me again when you're on the other side of the stone.")};
                default:return Array.Empty<Line>();
            }
        }
        public static Line[] Merchant => new[]{Seller("Put what you don't need on the counter. I'll pay in coins, and I'll take those same coins for a potion or a better weapon."),
            Seller("Beyond that arch, the Necromancer draws circles under living feet. When the stone turns violet, step clear. Don't wait for the sound.")};
        public static Line[] MerchantLore => new[]{Seller("The jailer used to tie black thread through every key. We put him in the ground nine winters ago. That's all I know.")};
        public static Line[] Phase => new[]{Boss("You can break a rib. Can you count them all? Rise, then. Every last one of you.")};
        public static Line[] Death => new[]{Boss("The thread … on that key. I cut it myself."),Self("His hands stop moving. Under the altar, a lock clicks open.")};
        public static Line[] Treasure => new[]{Self("Someone wrapped these supplies in an old prison tunic. I can use them, or trade what I won't carry.")};
        public static Line[] End(bool mage) => new[]{Self(mage?"Outside air. The key is cold now, but the thread on it still stirs.":"Daylight. There's a scrap of black thread caught on the gate, tied in the same knot."),
            new Line("The passage","Beyond the last stair, a set of wet footprints crosses the dust. They lead away from the dungeon. You follow them into the morning.")};
    }
}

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
        public static Line[] Gate(bool mage) => new[]{Self(mage ? "The lock gives. Potions by the door, but no staff. Good thing I can still cast a bolt." : "The lock gives. Two healing potions by the door. I'll have to fight my way out with my fists.")};
        // Room entry dialogue is no longer here: each room has its own "Entry Story" in the Inspector.
        public static Line[] Merchant => new[]{Seller("Put what you don't need on the counter. I'll pay in coins, and I'll take those same coins for a potion or a weapon."),
            Seller("Beyond that arch, the Necromancer draws circles under living feet. When the stone turns violet, step clear. Don't wait for the sound.")};
        public static Line[] MerchantLore => new[]{Seller("The jailer used to tie black thread through every key. We put him in the ground nine winters ago. That's all I know.")};
        public static Line[] Phase => new[]{Boss("You can break a rib. Can you count them all? Rise, then. Every last one of you.")};
        public static Line[] Death => new[]{Boss("The thread … on that key. I cut it myself."),Self("His hands stop moving. Under the altar, a lock clicks open.")};
        public static Line[] Treasure => new[]{Self("Someone wrapped these supplies in an old prison tunic. I can use them, or trade what I won't carry.")};
        public static Line[] Lines(StoryLine[] entries, bool mage) =>
            System.Array.ConvertAll(entries ?? System.Array.Empty<StoryLine>(), entry => entry.ToLine(mage));
    }
}

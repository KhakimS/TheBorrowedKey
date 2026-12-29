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
            Self(mage ? "Ugh, cold stone. My staff is gone. The last thing I remember is a bony hand on my wrist."
                      : "Ugh, cold stone. They took my good sword. And my wrist still hurts where that skeleton tied me up."),
            Self("Wait. A brass key on the floor! Someone threw it through the bars and ran.") };
        public static Line[] Key => new[]{Self("Black thread, tied around the key. And it's still warm. Whoever left it can't be far.")};
        public static Line[] Gate(bool mage) => new[]{Self(mage ? "It's open! There are potions by the door, but no staff. Good thing I can still cast bolts." : "It's open! Two healing potions, but no sword. Fists it is, then.")};
        // Room entry dialogue is no longer here: each room has its own "Entry Story" in the Inspector.
        public static Line[] Merchant => new[]{Seller("Welcome, welcome! Sell me your junk, then buy something sharp. I love a happy customer."),
            Seller("The Necromancer is next door. If the floor under you turns violet, move! Don't stand there admiring it.")};
        public static Line[] MerchantLore => new[]{Seller("Black thread? The old jailer tied it to every key. He's been dead nine years. That's all I know.")};
        public static Line[] Phase => new[]{Boss("You broke one bone? I have hundreds! Rise, my servants. All of you!")};
        public static Line[] Death => new[]{Boss("That thread on the key... I cut it myself. How?"),Self("He's finished. And something just clicked open under the altar.")};
        public static Line[] Treasure => new[]{Self("Supplies, wrapped in an old prison shirt. I'll use what I need and sell the rest.")};
        public static Line[] Lines(StoryLine[] entries, bool mage) =>
            System.Array.ConvertAll(entries ?? System.Array.Empty<StoryLine>(), entry => entry.ToLine(mage));
    }
}

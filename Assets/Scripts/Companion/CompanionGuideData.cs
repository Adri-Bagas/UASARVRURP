using CozyValley.Dialogue;

namespace CozyValley.Companion
{
    /// <summary>
    /// Categorized in-character game guide lessons Momoka can teach the player.
    /// </summary>
    public static class CompanionGuideData
    {
        public readonly struct GuideTopic
        {
            public readonly string label;
            public readonly DialogueLine[] lines;

            public GuideTopic(string label, params DialogueLine[] lines)
            {
                this.label = label;
                this.lines = lines;
            }
        }

        public static readonly GuideTopic[] Topics =
        {
            new GuideTopic(
                "Farming & Watering",
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = "To start farming, select seeds in your hotbar (keys 1-9), walk up to any empty plot outside our house, and press [E] to plant!"
                },
                new DialogueLine
                {
                    expression = Expression.Neutral,
                    text = "Next, equip your Watering Can (Slot 1) and press [E] on each planted plot. If the can runs dry, refill it at our Well with [E]."
                },
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = "Watered crops grow overnight whenever you sleep. Once they look ripe, press [E] to harvest them!"
                }
            ),
            new GuideTopic(
                "Selling, Bin & Shops",
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = "Need gold? Hold a harvested crop or wild forage item in your hotbar and press [E] on our Shipping Bin beside the farmhouse—you'll collect the gold next morning!"
                },
                new DialogueLine
                {
                    expression = Expression.Neutral,
                    text = "You can also head east to Cozy Town Plaza to visit Bram and Flora's shops (open 8 AM-6 PM weekdays, 10 AM-3 PM Saturdays) to buy seeds or sell directly."
                }
            ),
            new GuideTopic(
                "Foraging & Energy",
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = "Keep an eye out around the woods, lake shore, and hillsides for wild berries, mushrooms, wildflowers, and fallen timber—press [E] to gather them!"
                },
                new DialogueLine
                {
                    expression = Expression.Neutral,
                    text = "Planting, watering, and foraging use Stamina. Hold any edible berry or crop and Left-Click to eat it for Energy, or sleep at home to recover!"
                }
            ),
            new GuideTopic(
                "Townsfolk & Perks",
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = "Talk to villagers once a day and gift them items you're holding to raise their hearts—they each share helpful perks as you grow closer!"
                },
                new DialogueLine
                {
                    expression = Expression.Neutral,
                    text = "Bram increases your sell prices (+5%/heart), and Flora discounts seeds (-5%/heart) plus unlocks Pumpkin & Watermelon seeds at 2 hearts!"
                },
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = "Mayor Arthur gives a daily town stipend, Milo shares +15 Energy & a bonus seed packet daily at 1+ heart, and I'll cheer you up with Energy too!"
                }
            ),
            new GuideTopic(
                "Sleep & Quick Controls",
                new DialogueLine
                {
                    expression = Expression.Neutral,
                    text = "When you're done for the day, interact with our farmhouse door ([E]) to sleep until 6:30 AM. That settles Shipping Bin earnings and grows watered crops."
                },
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = "Handy keys: WASD move, Shift sprint, 1-9 hotbar, I/Tab Bag, H Help card, and press [G] anytime to call me to follow or wait!"
                }
            )
        };
    }
}

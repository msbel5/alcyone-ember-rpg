using System;
using System.Collections.Generic;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// How the figures that walk the streets look, in words, so that a painted portrait shows the person the player
    /// has just seen: the same age, hair, clothes and colours. The key is the file name of the figure.
    /// </summary>
    public static class FigureLooks
    {
        private static readonly Dictionary<string, (string Person, string Clothes)> Looks =
            new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["npc_artisan"] = ("young crafter with short auburn hair", "a teal work tunic, dark red scarf and crossed leather straps"),
            ["npc_bandit"] = ("lean clean-shaven young robber", "a dark red hood, dark red scarf and steel shoulder plates"),
            ["npc_bard"] = ("young man with long straight brown hair", "a thick red scarf and a dark leather coat"),
            ["npc_beggar"] = ("tired clean-shaven young beggar with brown hair", "a rust-brown hood, rust-brown scarf and worn robe"),
            ["npc_blacksmith"] = ("stern narrow-faced young woman with long brown hair", "a dark brown hood, brown cowl and leather coat"),
            ["npc_farmer"] = ("clean-shaven middle-aged farmer with a deeply lined face", "a brown hood, rust-red scarf and brown work coat"),
            ["npc_guard"] = ("clean-shaven young guard", "a grey-green pointed hood, red scarf and olive coat"),
            ["npc_knight"] = ("knight with a raised visor", "a golden brown steel helm and plate armour"),
            ["npc_mage"] = ("sly clean-shaven mage with a half-shadowed face", "a bright red pointed hood, long red scarf and brown robe"),
            ["npc_merchant"] = ("young trader with a short dark beard", "a red hood, thick red scarf and dark travelling coat"),
            ["npc_outlaw"] = ("pale man with hollow cheeks and grey eyes", "a bright red hood, red scarf and leather shoulder guards"),
            ["npc_priest"] = ("old grey-bearded priest", "a black hooded robe with a glowing gold sigil"),
            ["npc_rogue"] = ("young woman with brown hair", "a red hood, red scarf and steel shoulder plates"),
            ["npc_sage"] = ("old white-haired man with a white beard", "a red scarf and a red-brown robe"),
            ["art_bandit_fixed"] = ("masked fighter", "a black hood, spiked iron mask and dark plated leather"),
            ["art_bard"] = ("ginger-bearded singer", "a broad dark hat with a red feather and a dark embroidered coat"),
            ["art_beggar_fixed"] = ("gaunt bald old man with a long pale beard", "a torn dark leather coat"),
            ["art_blacksmith"] = ("broad-shouldered smith with tied-back dark hair", "a black leather apron"),
            ["art_goblin_fixed"] = ("masked fighter", "a black hood, spiked iron mask and dark plated leather"),
            ["art_healer"] = ("bald green-skinned elder with pointed ears", "a green open robe and an amber necklace"),
            ["art_innkeeper"] = ("man with long dark hair and a short beard", "a brown shirt and a worn dark apron"),
            ["art_knight"] = ("stern-faced knight", "a deep blue hood, blue cape and gold-chased breastplate"),
            ["art_orc"] = ("green-skinned orc with long black hair", "a leather chest strap"),
            ["art_sage"] = ("bald old man with a long white beard", "a dark red coat"),
            ["art_spy"] = ("spy with a shadowed face", "a deep dark red hood, dark cloak and gold star brooch"),
            ["art_thief"] = ("gaunt bald old man with a long pale beard", "a torn dark leather coat"),
            ["art_witch"] = ("gaunt long-haired hedge mage", "a crooked pointed hat, dark green coat and black vest"),
            ["art_farmer_field"] = ("weathered old man with a white beard", "a wide straw hat and a loose yellow-brown coat"),
            ["art_farmer_hand"] = ("tanned old man with a short grey beard", "a straw hat and a white open-necked shirt"),
            ["art_guard_watchman"] = ("man with a full brown beard", "a blue kettle helmet and a blue padded coat"),
            ["art_healer_bonesetter"] = ("man with a full grey beard", "a dark beret and a long dark green apron"),
            ["art_healer_herbwife"] = ("old woman with short white hair and round glasses", "a green apron over a white blouse"),
            ["art_innkeeper_cook"] = ("burly man with a dark beard", "a tall red felt cap and a red leather apron"),
            ["art_innkeeper_hostess"] = ("dark-skinned young woman with a warm smile", "a white headscarf, olive bodice and white blouse"),
            ["art_merchant_broker"] = ("grey-bearded man", "a black top hat, red neckerchief and long dark coat"),
            ["art_merchant_pedlar"] = ("woman with long dark curls", "a blue shawl and a dark travelling dress"),
            ["art_noble_elder"] = ("stern old nobleman with a full white beard", "a black velvet coat over a plum waistcoat"),
            ["art_noble_lady"] = ("pale noblewoman with dark hair piled high", "a green velvet riding coat with gold embroidery"),
            ["art_priest_abbess"] = ("old woman with a deeply lined face", "a white hooded robe and a long silver chain"),
            ["art_scholar_clerk"] = ("thin young man with round glasses", "a grey cap, grey coat and brown waistcoat"),
            ["art_scholar_reader"] = ("pale young woman with long black braids", "a grey robe with rust-red trim"),
        };

        // How far under the uppermost dot of the picture the eyes are, in hundredths of its height. Under a hat or a hood that is far.
        private static readonly Dictionary<string, float> Eyes = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            ["art_bandit_fixed"] = 8f, ["art_goblin_fixed"] = 8f, ["art_beggar_fixed"] = 7.5f, ["art_thief"] = 7.5f, ["art_farmer_field"] = 5.2f, ["art_farmer_hand"] = 8f,
            ["art_guard_watchman"] = 9.7f, ["art_healer_herbwife"] = 11f, ["art_innkeeper"] = 7.8f, ["art_innkeeper_cook"] = 12.3f, ["art_innkeeper_hostess"] = 9f, ["art_knight"] = 10f,
            ["art_merchant_broker"] = 8.3f, ["art_merchant_pedlar"] = 8.5f, ["art_noble_elder"] = 7f, ["art_noble_lady"] = 12.7f, ["art_sage"] = 7f, ["art_scholar_clerk"] = 9f,
            ["art_scholar_reader"] = 8.5f, ["art_spy"] = 11f, ["art_witch"] = 13f, ["npc_sage"] = 5.5f,
        };
        private const float BareHeaded = 6.4f, EyesUp = 1.64f, WomanLess = 0.08f, Differs = 0.06f;

        /// <summary>How tall a figure stands, in metres from its soles to the top of its hat. Painters fill their paper, so the eyes and not
        /// the pictures are what is brought to one height. The same person is always as tall.</summary>
        public static float EyeHeightFraction(string figure)
            => 1f - (figure != null && Eyes.TryGetValue(figure, out float under) ? under : BareHeaded) / 100f;

        public static float HeightOf(string figure, int seed)
        {
            float eyes = EyesUp - (Of(figure).Person.Contains("woman") ? WomanLess : 0f) + Differs * (EmberCrpg.Domain.Core.Fnv1a.Fold32(unchecked((uint)seed), "height") % 201u / 100f - 1f);
            return eyes / EyeHeightFraction(figure);
        }

        // How many degrees the painter let a figure look past the one who looks at it, to the right of the picture. Whoever is not named looks straight ahead.
        private static readonly Dictionary<string, float> Turned = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            ["art_bandit_fixed"] = 30f, ["art_goblin_fixed"] = 30f, ["art_bard"] = 15f, ["art_beggar_fixed"] = 35f, ["art_thief"] = 35f, ["art_blacksmith"] = -45f, ["art_farmer_field"] = -30f,
            ["art_healer_bonesetter"] = 15f, ["art_healer_herbwife"] = -15f, ["art_innkeeper"] = -15f, ["art_innkeeper_hostess"] = -35f, ["art_merchant_pedlar"] = -20f, ["art_necromancer"] = -50f,
            ["art_noble_elder"] = -25f, ["art_noble_lady"] = -25f, ["art_scholar_clerk"] = 25f, ["art_scholar_reader"] = -15f,
        };

        public static float TurnedOf(string figure) => figure != null && Turned.TryGetValue(figure, out float degrees) ? degrees : 0f;

        /// <summary>The words for one figure. A figure nobody has described yet gets the words of its trade.</summary>
        public static (string Person, string Clothes) Of(string figure)
        {
            if (figure != null && Looks.TryGetValue(figure, out var look)) return look;
            string role = string.IsNullOrEmpty(figure) ? "traveller" : figure.Replace("npc_", string.Empty).Replace('_', ' ');
            return (role, Clothes(role));
        }

        public static bool Knows(string figure) => figure != null && Looks.ContainsKey(figure);

        private static string Clothes(string role) => role switch
        {
            "guard" or "knight" => "a chain mail collar and steel helm",
            "sage" or "scholar" => "an ash-grey robe with a book clasp",
            "merchant" => "a layered travelling cloak with brass fastenings",
            "noble" => "a velvet court coat with gilt trim",
            "farmer" => "a weathered linen shirt and wool mantle",
            "blacksmith" or "artisan" => "a worn leather apron over a work shirt",
            "priest" => "ash-grey vestments and a sacred charm",
            "innkeeper" => "a tavern apron and linen shirt",
            _ => "a leather coat and hooded cloak"
        };
    }
}

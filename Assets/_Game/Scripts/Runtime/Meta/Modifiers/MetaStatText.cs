using System.Globalization;
using System.Text;

namespace AlienDefense.Meta.Modifiers
{
    /// <summary>Display names and "+5%" formatting for meta stats, shared by every screen that lists bonuses.</summary>
    public static class MetaStatText
    {
        public static string Label(MetaStat stat)
        {
            switch (stat)
            {
                case MetaStat.CaptureSpeed: return "Capture Speed";
                case MetaStat.BeamRadius: return "Beam Radius";
                case MetaStat.DnaYield: return "DNA Yield";
                case MetaStat.BioSampleYield: return "Bio Sample Yield";
                case MetaStat.ScrapYield: return "Scrap Yield";
                case MetaStat.TowerDamage: return "Tower Damage";
                case MetaStat.CoinBonus: return "Coin Bonus";
                case MetaStat.MoveSpeed: return "Move Speed";
                case MetaStat.BossDamage: return "Boss Damage";
                default: return stat.ToString();
            }
        }

        public static string FormatValue(ModifierOp op, float value)
        {
            if (op == ModifierOp.Flat)
            {
                return (value >= 0f ? "+" : string.Empty) + value.ToString("0.#", CultureInfo.InvariantCulture);
            }

            return (value >= 0f ? "+" : string.Empty) + (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>Appends "Label  +5%" lines (one per modifier) to <paramref name="into"/>.</summary>
        public static void AppendLines(StatModifier[] modifiers, StringBuilder into)
        {
            for (int i = 0; i < modifiers.Length; i++)
            {
                if (into.Length > 0)
                {
                    into.Append('\n');
                }

                into.Append(Label(modifiers[i].Stat)).Append("  <color=#2EAD4B>")
                    .Append(FormatValue(modifiers[i].Op, modifiers[i].Value)).Append("</color>");
            }
        }
    }
}

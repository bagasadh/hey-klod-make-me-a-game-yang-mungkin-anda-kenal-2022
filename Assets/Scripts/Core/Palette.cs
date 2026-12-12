using UnityEngine;

namespace Colosseum.Core
{
    public static class Palette
    {
        public static readonly Color SandFloor = Hex("#7A5C43");
        public static readonly Color RuinedStone = Hex("#3F3B3A");
        public static readonly Color StoneTrim = Hex("#5E5652");
        public static readonly Color Steel = Hex("#8C929B");
        public static readonly Color BladeSteel = Hex("#B7BEC8");
        public static readonly Color DarkIron = Hex("#2B2D34");
        public static readonly Color Bronze = Hex("#A8793E");
        public static readonly Color CrimsonCloth = Hex("#6E2326");
        public static readonly Color MinotaurHide = Hex("#3A2B26");
        public static readonly Color MinotaurMane = Hex("#1F1918");
        public static readonly Color HornBone = Hex("#C9BA9B");
        public static readonly Color CursedEmber = Hex("#E84A27");
        public static readonly Color BlazingEmber = Hex("#FF5B24");
        public static readonly Color DuskSun = Hex("#FFBA82");
        public static readonly Color SkyCool = Hex("#2E3548");
        public static readonly Color EquatorWarm = Hex("#4B3638");
        public static readonly Color GroundDark = Hex("#241918");
        public static readonly Color FogDusk = Hex("#382529");

        // UI & HUD colors (all derived from the Cursed Blood-Dusk bible)
        public static readonly Color ShadowScrim = new Color(0.09f, 0.08f, 0.11f, 0.84f);
        public static readonly Color HudFrame = new Color(0.14f, 0.12f, 0.14f, 0.90f);
        public static readonly Color HudBorder = Hex("#7E6242");
        public static readonly Color HealthCrimson = Hex("#9E2424");
        public static readonly Color BossCrimson = Hex("#8F1D22");
        public static readonly Color DamageGold = Hex("#D9A441");
        public static readonly Color StaminaJade = Hex("#4B8B5A");
        public static readonly Color TextBone = Hex("#EDE3D2");
        public static readonly Color TextMuted = Hex("#B3A594");
        public static readonly Color VictoryGold = Hex("#E5B454");
        public static readonly Color DefeatBlood = Hex("#A82020");

        public static Color Hex(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                c.a = alpha;
                return c;
            }
            return new Color(0.8f, 0.75f, 0.7f, alpha);
        }
    }
}


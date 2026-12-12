using UnityEngine;

namespace Colosseum.Core
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Colosseum/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Project Identity (Easy Rename Placeholder)")]
        public string gameTitle = "PROJECT COLOSSEUM";
        public string gameSubtitle = "TRIAL OF THE CURSED ARENA";
        public string authorName = "Muhammad Bagas Adhyaksa";
        public string authorNpm = "51424419";
        public string authorClass = "3IA08";
        public string courseLabel = "Projek Akhir Praktikum Grafik Komputer";
        public string teamCreditsBlock =
            "Muhammad Bagas Adhyaksa  (51424419)  -  Project Lead & Unity Integration\n" +
            "Keny Groban  (50424617)  -  3D Character & Weapon Modeler\n" +
            "Hilmi Muammar Dzakwan  (50424541)  -  3D Environment & Prop Modeler\n" +
            "Zaki Padantya Setiawan  (51424401)  -  3D Boss Modeler & QA Playtest";

        [Header("Gladiator Stats")]
        public float maxHp = 100f;
        public float maxStamina = 100f;
        public float staminaRegenPerSec = 28f;
        public float staminaRegenDelay = 0.72f;
        public int maxCrimsonVials = 3;
        public float vialHealAmount = 55f;

        [Header("Gladiator Combat Costs & Damage")]
        public float rollStaminaCost = 20f;
        public float lightStaminaCost = 15f;
        public float heavyStaminaCost = 30f;
        public float guardStaminaDrainOnHit = 18f;
        public float lightAttackDamage = 26f;
        public float comboFinisherDamage = 38f;
        public float heavySlamDamage = 58f;
        public float criticalRiposteDamage = 145f;
    }
}


using UnityEngine;

namespace Colosseum.Core
{
    [CreateAssetMenu(fileName = "BossConfig", menuName = "Colosseum/Boss Config")]
    public class BossConfig : ScriptableObject
    {
        [Header("Identity")]
        public string bossTitle = "ASTERION, SCOURGE OF THE CURSED ARENA";
        public string phase2Subtitle = "LORD OF BLOODFLAME";

        [Header("Vitality & Stagger (Poise)")]
        public float maxHp = 820f;
        public float maxPoise = 100f;
        public float poiseDecayPerSec = 7f;
        public float poiseDecayDelay = 5.0f;
        public float kneelDuration = 3.6f;
        [Range(0.25f, 0.75f)] public float phase2Threshold = 0.50f;

        [Header("Stride-Synced Movement")]
        public float walkSpeed = 4.65f;
        public float phase2SpeedMultiplier = 1.18f;
        public float bullChargeSpeed = 19.5f;
        public float turnSpeedDeg = 185f;

        [Header("Attack Damages")]
        public float overheadSlamDamage = 36f;
        public float cleaveDamage = 26f;
        public float bullChargeDamage = 40f;
        public float closeStompDamage = 22f;
        public float phase2RoarDamage = 24f;
        public float leapCraterDamage = 44f;
        public float spinSweepDamage = 30f;
        public float hornGoreDamage = 48f;
    }
}

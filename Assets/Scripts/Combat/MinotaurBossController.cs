using System;
using Colosseum.Core;
using Colosseum.Environment;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Colosseum.Combat
{
    public enum MinotaurState
    {
        Dormant,
        CutsceneScripted,
        IntroRoar,
        Chase,
        EvasiveBackhop,
        DeflectRecoil,
        HeavyFlinch,
        DelayedOverheadSlam,
        TectonicEarthshaker,
        Cleave1,
        Cleave2,
        QuickSwipeFollowup,
        BullChargePrep,
        BullCharging,
        BullChargeBraking,
        WallStunned,
        CloseStomp,
        Phase2Transition,
        LeapCraterSlam,
        BloodflameMeteor,
        SpinSweep,
        PerilousHornGore,
        PoiseKneel,
        Dead
    }

    [RequireComponent(typeof(Rigidbody))]
    public class MinotaurBossController : MonoBehaviour
    {
        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimWalkSpeedMul = Animator.StringToHash("WalkSpeedMul");

        private static readonly int StateIdle = Animator.StringToHash("BossIdle");
        private static readonly int StateWalk = Animator.StringToHash("BossWalk");
        private static readonly int StateOverhead = Animator.StringToHash("DelayedOverheadSlam");
        private static readonly int StateCleave1 = Animator.StringToHash("BossCleave1");
        private static readonly int StateCleave2 = Animator.StringToHash("BossCleave2");
        private static readonly int StateQuickSwipe = Animator.StringToHash("QuickSwipe");
        private static readonly int StateChargePrep = Animator.StringToHash("BullChargePrep");
        private static readonly int StateChargeLoop = Animator.StringToHash("BullChargeLoop");
        private static readonly int StateWallStun = Animator.StringToHash("ChargeWallStun");
        private static readonly int StateStomp = Animator.StringToHash("CloseStomp");
        private static readonly int StatePhase2Roar = Animator.StringToHash("Phase2Roar");
        private static readonly int StateLeapSlam = Animator.StringToHash("LeapCraterSlam");
        private static readonly int StateSpinSweep = Animator.StringToHash("SpinSweep");
        private static readonly int StateHornGore = Animator.StringToHash("PerilousHornGore");
        private static readonly int StatePoiseKneel = Animator.StringToHash("Kneeling_Idle");
        private static readonly int StatePoiseKneelName = Animator.StringToHash("PoiseKneel");
        private static readonly int StateDeath = Animator.StringToHash("BossDeath");

        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly int DissolveAmountProp = Shader.PropertyToID("_DissolveAmount");
        private static readonly int HitFlashProp = Shader.PropertyToID("_HitFlash");
        private static readonly int HitFlashColorProp = Shader.PropertyToID("_HitFlashColor");

        // Scaled for 2.45x (~5.1m) Colossal Elden Ring Demigod Minotaur!
        private const float NaturalWalkStrideSpeed = 3.02f;

        public event Action OnPhase2CutsceneTriggered;

        [Header("References")]
        [SerializeField] private BossConfig config;
        [SerializeField] private Animator animator;
        [SerializeField] private BossLookAtIkSolver bossLookIk;
        [SerializeField] private Transform bossVisualRoot;
        [SerializeField] private GladiatorController targetPlayer;
        [SerializeField] private Renderer minotaurBodyRenderer;
        [SerializeField] private Renderer greataxeRenderer;
        [SerializeField] private Transform greataxeHandSocket;
        [SerializeField] private Transform greataxeModelTransform;
        [SerializeField] private int axeEmberMaterialIndex = 3;
        [SerializeField] private Renderer[] allDissolveRenderers;
        [SerializeField] private SweptBladeHitbox axeHitbox;
        [SerializeField] private SweptBladeHitbox hornHitbox;
        [SerializeField] private WeaponSlashTrail axeSlashTrail;
        [SerializeField] private ParticleSystem phase2AxeFlameParticles;
        [SerializeField] private ParticleSystem phase2MoltenDripParticles;
        [SerializeField] private Light phase2AxePointLight;
        [SerializeField] private GameObject phase2HeatShimmerVisual;
        [SerializeField] private GameObject riposteWeakSpotVisual;
        [SerializeField] private ParticleSystem bossDeathAshParticles;
        [SerializeField] private Collider plantedAxeCollider;
        [SerializeField] private ParticleSystem plantedAxeSmokeParticles;
        [SerializeField] private ParticleSystem arenaAshParticles;
        [SerializeField] private Light directionalSunLight;
        [SerializeField] private Material phase1SkyboxMaterial;
        [SerializeField] private Material phase2SkyboxMaterial;
        [SerializeField] private FlickeringBrazierLight[] arenaBraziers;
        [SerializeField] private DestructiblePillar[] arenaPillars;
        [SerializeField] private Collider[] arenaObstacleColliders;
        [SerializeField] private Collider fogGateObstacleCollider;
        [SerializeField] private BreakableArenaProp[] breakableProps;
        [SerializeField] private Transform lockOnChestAnchor;

        private CapsuleCollider _bossPhysicsCapsule;
        private Collider _lastHitObstacle;

        private MinotaurState _state = MinotaurState.Dormant;
        private float _hp;
        private float _effectiveMaxHp = 680f;
        private float _poiseDamage;
        private float _lastPoiseHitTime;
        private bool _isPhase2;

        private float _stateTimer;
        private float _stateDuration = 1f;
        private float _desiredAnimBaseSpeed = 1f;
        private float _attackCooldown = 0.8f;
        private bool _whooshPlayed;
        private bool _hit1Done;
        private bool _hit2Done;
        private Vector3 _chargeDir;
        private Vector3 _leapStartPos;
        private Vector3 _leapTargetPos;
        private int _lastAttackIndex = -1;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private MaterialPropertyBlock _mpb;

        private float _currentWalkVel;
        private float _hoofStepAccum;
        private float _skidDustTimer;
        private float _axeDragSparkTimer;

        // Tactical Boss Brain State
        private float _stalkTimer;
        private float _stalkDirectionSign = 1f;
        private int _consecutiveHitsTaken;
        private float _lastPlayerHitTime;
        private float _backhopCooldown;
        private float _meteorCooldown;
        private float _earthshakerCooldown;
        private float _voiceCalloutCooldown;
        private bool _rollCatchHold;

        // Additive Spine Hit-Flinch, Heavy Weight Squat, & Secondary Breathing
        private Transform _hipsBone;
        private Transform _spineBone;
        private Transform _headBone;
        private float _flinchAngle;
        private float _flinchVelocity;
        private Vector3 _flinchLocalAxis = Vector3.right;
        private float _microShakeTimer;
        private float _microShakeAmp;
        private float _bossSquatY;
        private float _bossSquatVelY;
        private float _bossHitFlash;
        private Color _bossHitFlashColor = new Color(4.4f, 2.8f, 1.15f, 1f);
        private Vector3 _staggerSkidVel;
        private float _dissolveProgress;

        // Persistent planted battleaxe monument on Boss death
        private bool _greataxeBasePoseCached;
        private Vector3 _greataxeBaseLocalPos = Vector3.zero;
        private Quaternion _greataxeBaseLocalRot = Quaternion.identity;
        private Vector3 _greataxeBaseLocalScale = Vector3.one;
        private bool _axeDetached;
        private bool _axePlanted;
        private float _axePlantElapsed;
        private float _axeCoolElapsed;
        private Vector3 _axeDetachStartPos;
        private Quaternion _axeDetachStartRot;
        private Vector3 _axePlantTargetPos;
        private Quaternion _axePlantTargetRot;
        private Vector3 _axePlantGroundPt;
        private Color _axeDeathStartEmberColor;

        // Hidden Elden Ring Bleed / Hemorrhage buildup meter
        private static readonly float[] BleedThresholds = { 100f, 165f, 240f, 320f };
        private float _bleedBuildUp;
        private int _bleedProcCount;
        private float _lastBleedTime;

        private float _baseSunIntensity = 2.6f;
        private Color _baseSunColor = new Color(1.0f, 0.72f, 0.46f);
        private Color _baseFogColor = new Color(0.26f, 0.18f, 0.15f);

        public MinotaurState State => _state;
        public Animator BossAnimator => animator;
        public BossConfig Config => config;
        public float CurrentHp => _hp;
        public float MaxHp => _effectiveMaxHp;
        public float PoiseNormalized => Mathf.Clamp01(_poiseDamage / (config != null ? config.maxPoise : 100f));
        public float BleedNormalized => Mathf.Clamp01(_bleedBuildUp / BleedThresholds[Mathf.Clamp(_bleedProcCount, 0, BleedThresholds.Length - 1)]);
        public int BleedProcCount => _bleedProcCount;
        public bool IsPhase2 => _isPhase2;
        public bool IsDead => _state == MinotaurState.Dead;
        public bool IsGreataxePlanted => _axePlanted;
        public Vector3 PlantedAxeGroundPoint => _axePlantGroundPt;
        public bool IsVulnerableToRiposte => _state == MinotaurState.PoiseKneel;
        public bool IsPerilousWarningActive => _state == MinotaurState.PerilousHornGore && (_stateTimer / Mathf.Max(0.1f, _stateDuration)) < 0.36f;
        public Transform LockOnAnchor => lockOnChestAnchor != null ? lockOnChestAnchor : transform;
        public SweptBladeHitbox AxeHitbox => axeHitbox;

        public bool IsInClashableAxeSwing
        {
            get
            {
                float u = _stateTimer / Mathf.Max(0.1f, _stateDuration);
                return (_state == MinotaurState.Cleave1 && u >= 0.40f && u <= 0.68f)
                       || (_state == MinotaurState.Cleave2 && u >= 0.30f && u <= 0.58f)
                       || (_state == MinotaurState.QuickSwipeFollowup && u >= 0.36f && u <= 0.60f)
                       || (_state == MinotaurState.SpinSweep && u >= 0.25f && u <= 0.54f);
            }
        }

        public bool IsInAttackWindup
        {
            get
            {
                float u = _stateTimer / Mathf.Max(0.1f, _stateDuration);
                return (_state == MinotaurState.DelayedOverheadSlam && u < 0.40f)
                       || (_state == MinotaurState.Cleave1 && u < 0.46f)
                       || (_state == MinotaurState.BullChargePrep)
                       || (_state == MinotaurState.LeapCraterSlam && u < 0.25f)
                       || (_state == MinotaurState.PerilousHornGore && u < 0.34f);
            }
        }

        private void Awake()
        {
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _mpb = new MaterialPropertyBlock();

            _bossPhysicsCapsule = GetComponent<CapsuleCollider>();
            if (_bossPhysicsCapsule == null) _bossPhysicsCapsule = gameObject.AddComponent<CapsuleCollider>();
            _bossPhysicsCapsule.radius = 1.65f;
            _bossPhysicsCapsule.height = 5.0f;
            _bossPhysicsCapsule.center = new Vector3(0f, 2.5f, 0f);
            _bossPhysicsCapsule.isTrigger = true;

            _bossRb = GetComponent<Rigidbody>();
            if (_bossRb == null) _bossRb = gameObject.AddComponent<Rigidbody>();
            _bossRb.mass = 650f;
            _bossRb.useGravity = false;
            _bossRb.isKinematic = true;
            _bossRb.interpolation = RigidbodyInterpolation.None;
            _bossRb.constraints = RigidbodyConstraints.FreezeRotation;

            if (animator != null)
            {
                if (bossVisualRoot == null) bossVisualRoot = animator.transform;
                if (animator.isHuman)
                {
                    _hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
                    _spineBone = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                    if (_spineBone == null) _spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
                    _headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                }
            }

            if (directionalSunLight != null)
            {
                _baseSunIntensity = directionalSunLight.intensity;
                _baseSunColor = directionalSunLight.color;
            }
            _baseFogColor = RenderSettings.fogColor;

            DestructiblePillar.OnAnyPillarCollapsed += HandlePillarCollapsed;
            BreakableArenaProp.OnVolatileOilExplosion += HandleVolatileOilExplosion;

            // Preserve ExecutionerGreataxe prefab orientation (+90 deg X) before ResetBoss re-parents it
            CacheGreataxeBaseLocalPose();
            ResetBoss(dormant: true);
        }

        private void OnDestroy()
        {
            DestructiblePillar.OnAnyPillarCollapsed -= HandlePillarCollapsed;
            BreakableArenaProp.OnVolatileOilExplosion -= HandleVolatileOilExplosion;
        }

        public void ResetBoss(bool dormant)
        {
            float baseHp = config != null ? config.maxHp : 680f;
            float hpMult = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.GetBossHpMultiplier() : 1f;
            _effectiveMaxHp = Mathf.Max(200f, baseHp * hpMult);
            _hp = _effectiveMaxHp;
            _poiseDamage = 0f;
            _isPhase2 = false;
            _stateTimer = 0f;
            _desiredAnimBaseSpeed = 1f;
            _attackCooldown = 0.65f;
            _whooshPlayed = false;
            _hit1Done = false;
            _hit2Done = false;
            _currentWalkVel = 0f;
            _hoofStepAccum = 0f;
            _stalkTimer = 0f;
            _consecutiveHitsTaken = 0;
            _backhopCooldown = 0f;
            _meteorCooldown = 4.0f;
            _earthshakerCooldown = 3.0f;
            _voiceCalloutCooldown = 0f;
            _flinchAngle = 0f;
            _flinchVelocity = 0f;
            _microShakeTimer = 0f;
            _bossSquatY = 0f;
            _bossSquatVelY = 0f;
            _bossHitFlash = 0f;
            _staggerSkidVel = Vector3.zero;
            _dissolveProgress = 0f;
            _bleedBuildUp = 0f;
            _bleedProcCount = 0;
            _lastBleedTime = 0f;
            RestoreGreataxeToHandImmediate();

            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            if (bossVisualRoot != null) bossVisualRoot.localPosition = Vector3.zero;
            if (axeSlashTrail != null) axeSlashTrail.ClearImmediate();
            ApplyDissolve(0f);
            ApplyHitFlashMpb(0f);
            ApplyPhase2Visuals(false);
            if (riposteWeakSpotVisual != null) riposteWeakSpotVisual.SetActive(false);
            if (bossDeathAshParticles != null) bossDeathAshParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            _state = dormant ? MinotaurState.Dormant : MinotaurState.Chase;
            if (animator != null)
            {
                animator.speed = 1f;
                animator.SetFloat(AnimSpeed, 0f);
                animator.SetFloat(AnimWalkSpeedMul, 1f);
                animator.CrossFadeInFixedTime(StateIdle, 0.08f);
            }
        }

        public void SetCutsceneScriptedPose(string stateName, float crossfade = 0.20f, float animSpd = 1.0f)
        {
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.CancelHitstopImmediate();
            _state = MinotaurState.CutsceneScripted;
            _desiredAnimBaseSpeed = animSpd;
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
            if (animator != null)
            {
                animator.speed = animSpd;
                int stateHash = Animator.StringToHash(stateName);
                if (animator.HasState(0, stateHash))
                    animator.CrossFadeInFixedTime(stateHash, crossfade, 0);
                else
                    animator.CrossFadeInFixedTime(StateIdle, crossfade, 0);
            }
        }

        public void ActivatePhase2VisualsFromCutscene()
        {
            _isPhase2 = true;
            ApplyPhase2Visuals(true);
            TriggerBossWeightSquat(1.8f);
        }

        private void TriggerBossWeightSquat(float downwardImpulse)
        {
            _bossSquatVelY -= Mathf.Clamp(downwardImpulse, 0.2f, 3.2f);
        }

        public void TriggerIntroRoar()
        {
            _state = MinotaurState.IntroRoar;
            _stateTimer = 0f;
            _stateDuration = 2.05f;
            _desiredAnimBaseSpeed = 1.02f;
            _hit1Done = false;
            if (animator != null)
            {
                animator.speed = 1.02f;
                animator.CrossFadeInFixedTime(StatePhase2Roar, 0.16f);
            }
        }

        public void BeginFightingImmediate()
        {
            _state = MinotaurState.Chase;
            _stateTimer = 0f;
            _desiredAnimBaseSpeed = 1f;
            _attackCooldown = 0.55f;
            _stalkTimer = 0.9f;
            _stalkDirectionSign = Random.value < 0.5f ? -1f : 1f;
            if (animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(StateWalk, 0.18f);
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0.0001f) return;

            float hitstopMul = CombatFeelDirector.Instance != null ? CombatFeelDirector.Instance.HitstopAnimMultiplier : 1f;
            if (_microShakeTimer > 0f)
                _microShakeTimer = Mathf.Max(0f, _microShakeTimer - Time.unscaledDeltaTime);
            if (_bossHitFlash > 0.001f)
            {
                _bossHitFlash = Mathf.MoveTowards(_bossHitFlash, 0f, 11.5f * Time.unscaledDeltaTime);
                ApplyHitFlashMpb(_bossHitFlash);
            }

            // Freeze ONLY Boss Animator during 68ms Animator-Local Hitstop while keeping hooves planted & sparks flying!
            if (hitstopMul < 0.25f && _state != MinotaurState.Dormant && _state != MinotaurState.Dead && _state != MinotaurState.CutsceneScripted)
            {
                if (animator != null) animator.speed = _desiredAnimBaseSpeed * hitstopMul;
                return;
            }

            float dt = Time.deltaTime;
            if (_staggerSkidVel.sqrMagnitude > 0.02f)
            {
                MoveInsideArena(_staggerSkidVel * dt, avoidPillars: true);
                _staggerSkidVel = Vector3.Lerp(_staggerSkidVel, Vector3.zero, 1f - Mathf.Exp(-11f * dt));
            }
            if (_backhopCooldown > 0f) _backhopCooldown = Mathf.Max(0f, _backhopCooldown - dt);
            if (_meteorCooldown > 0f) _meteorCooldown = Mathf.Max(0f, _meteorCooldown - dt);
            if (_earthshakerCooldown > 0f) _earthshakerCooldown = Mathf.Max(0f, _earthshakerCooldown - dt);
            if (_voiceCalloutCooldown > 0f) _voiceCalloutCooldown = Mathf.Max(0f, _voiceCalloutCooldown - dt);
            if (_consecutiveHitsTaken > 0 && (Time.time - _lastPlayerHitTime) > 2.4f)
                _consecutiveHitsTaken = 0;
            if (_bleedBuildUp > 0f && (Time.time - _lastBleedTime) > 4.8f)
                _bleedBuildUp = Mathf.Max(0f, _bleedBuildUp - 8.5f * dt);

            TickPoiseDecay(dt);
            UpdateAdaptiveLockOnAnchor(dt);
            TickArenaPhase2Atmosphere(dt);
            UpdateRiposteWeakSpotVisual();

            if (bossLookIk != null)
            {
                bool canLook = _state == MinotaurState.Chase
                               || _state == MinotaurState.Cleave1
                               || _state == MinotaurState.DelayedOverheadSlam;
                bossLookIk.SetLookActive(canLook && targetPlayer != null && !targetPlayer.IsDead);
            }

            if (_state == MinotaurState.Dead)
            {
                _stateTimer += dt;
                TickPlantedDeathAxe(dt);
                if (_stateTimer > 0.85f && _dissolveProgress < 1.05f)
                {
                    if (bossDeathAshParticles != null && !bossDeathAshParticles.isPlaying)
                        bossDeathAshParticles.Play();
                    if (_stateTimer > 1.15f)
                    {
                        float prev = _dissolveProgress;
                        _dissolveProgress = Mathf.MoveTowards(_dissolveProgress, 1.05f, 0.48f * dt);
                        ApplyDissolve(_dissolveProgress);
                        if (Mathf.FloorToInt(_dissolveProgress * 12f) > Mathf.FloorToInt(prev * 12f) && CombatFeelDirector.Instance != null)
                            CombatFeelDirector.Instance.SpawnEmberBurst(transform.position + Vector3.up * 1.4f, 10);
                    }
                }
                else if (_dissolveProgress >= 1.02f && bossDeathAshParticles != null && bossDeathAshParticles.isPlaying)
                {
                    bossDeathAshParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                if (animator != null) animator.speed = 1f;
                return;
            }

            if (_state == MinotaurState.Dormant || _state == MinotaurState.CutsceneScripted)
            {
                if (animator != null) animator.speed = _desiredAnimBaseSpeed;
                return;
            }

            if (targetPlayer != null && targetPlayer.IsDead && _state != MinotaurState.IntroRoar)
            {
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                _state = MinotaurState.Dormant;
                _desiredAnimBaseSpeed = 1f;
                if (animator != null)
                {
                    animator.speed = 1f;
                    animator.CrossFadeInFixedTime(StateIdle, 0.25f);
                }
                return;
            }

            float p2Mul = _isPhase2 ? (config != null ? config.phase2SpeedMultiplier : 1.18f) : 1f;

            switch (_state)
            {
                case MinotaurState.IntroRoar:
                    TickIntroRoar(dt);
                    break;
                case MinotaurState.Chase:
                    TickChase(dt, p2Mul);
                    break;
                case MinotaurState.EvasiveBackhop:
                    TickEvasiveBackhop(dt, p2Mul);
                    break;
                case MinotaurState.DeflectRecoil:
                    TickDeflectRecoil(dt);
                    break;
                case MinotaurState.HeavyFlinch:
                    TickHeavyFlinch(dt);
                    break;
                case MinotaurState.DelayedOverheadSlam:
                    TickOverheadSlam(dt, p2Mul);
                    break;
                case MinotaurState.TectonicEarthshaker:
                    TickTectonicEarthshaker(dt, p2Mul);
                    break;
                case MinotaurState.Cleave1:
                    TickCleave1(dt, p2Mul);
                    break;
                case MinotaurState.Cleave2:
                    TickCleave2(dt, p2Mul);
                    break;
                case MinotaurState.QuickSwipeFollowup:
                    TickQuickSwipeFollowup(dt, p2Mul);
                    break;
                case MinotaurState.BullChargePrep:
                    TickBullChargePrep(dt, p2Mul);
                    break;
                case MinotaurState.BullCharging:
                    TickBullCharging(dt);
                    break;
                case MinotaurState.BullChargeBraking:
                    TickBullChargeBraking(dt);
                    break;
                case MinotaurState.WallStunned:
                    TickWallStunned(dt);
                    break;
                case MinotaurState.CloseStomp:
                    TickCloseStomp(dt, p2Mul);
                    break;
                case MinotaurState.Phase2Transition:
                    TickPhase2Transition(dt);
                    break;
                case MinotaurState.LeapCraterSlam:
                    TickLeapCraterSlam(dt);
                    break;
                case MinotaurState.BloodflameMeteor:
                    TickBloodflameMeteor(dt);
                    break;
                case MinotaurState.SpinSweep:
                    TickSpinSweep(dt, p2Mul);
                    break;
                case MinotaurState.PerilousHornGore:
                    TickPerilousHornGore(dt, p2Mul);
                    break;
                case MinotaurState.PoiseKneel:
                    TickPoiseKneel(dt);
                    break;
            }

            if (animator != null)
                animator.speed = _desiredAnimBaseSpeed * hitstopMul;
        }

        private void LateUpdate()
        {
            if (_spineBone == null) return;

            float dt = Time.deltaTime;
            if (Mathf.Abs(_flinchAngle) > 0.05f || Mathf.Abs(_flinchVelocity) > 0.05f)
            {
                float spring = -_flinchAngle * 155f - _flinchVelocity * 17f;
                _flinchVelocity += spring * dt;
                _flinchAngle = Mathf.Clamp(_flinchAngle + _flinchVelocity * dt, -24f, 24f);
            }

            // Struck-torso hitstop shudder (feet stay 100% planted on sand!) + Secondary Beast Breathing
            float shudderDeg = 0f;
            if (_microShakeTimer > 0f)
            {
                float damp = _microShakeTimer / 0.11f;
                shudderDeg = Mathf.Sin(Time.unscaledTime * 210f) * (_microShakeAmp * 260f) * damp;
            }

            // Colossal 5.1m Demigod Knee/Pelvis Weight Squat on landings & ground-shattering slams!
            float sqAccel = -_bossSquatY * 125f - _bossSquatVelY * 14f;
            _bossSquatVelY += sqAccel * dt;
            _bossSquatY = Mathf.Clamp(_bossSquatY + _bossSquatVelY * dt, -0.26f, 0.05f);
            if (_hipsBone != null && Mathf.Abs(_bossSquatY) > 0.001f)
                _hipsBone.position += Vector3.up * _bossSquatY;

            float breathDeg = (_state != MinotaurState.Dead) ? Mathf.Sin(Time.time * (_isPhase2 ? 3.8f : 2.3f)) * 2.3f : 0f;
            Quaternion flinchRot = Quaternion.AngleAxis(_flinchAngle + shudderDeg, _flinchLocalAxis);
            Quaternion breathRot = Quaternion.Euler(breathDeg, 0f, 0f);
            _spineBone.localRotation = _spineBone.localRotation * flinchRot * breathRot;
        }

        private void UpdateAdaptiveLockOnAnchor(float dt)
        {
            if (lockOnChestAnchor == null) return;
            float desiredLocalY = (_state == MinotaurState.PoiseKneel) ? 1.65f : (_state == MinotaurState.WallStunned ? 2.15f : 2.75f);
            Vector3 lp = lockOnChestAnchor.localPosition;
            lp.y = Mathf.Lerp(lp.y, desiredLocalY, 1f - Mathf.Exp(-8f * dt));
            lockOnChestAnchor.localPosition = lp;
        }

        private void TickArenaPhase2Atmosphere(float dt)
        {
            // Keep Enir-Ilim warm golden palette in Phase 2 (no blood-red scene tint); sun & skybox are driven by ArenaWindStormController.
            Color targetFog = _isPhase2 ? new Color(0.74f, 0.66f, 0.48f) : _baseFogColor;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFog, 1f - Mathf.Exp(-2.0f * dt));

            // Flickering fiery bounce light on Asterion's burning greataxe in Phase 2
            if (phase2AxePointLight != null && phase2AxePointLight.enabled)
            {
                float flick = 5.4f + Mathf.Sin(Time.time * 19.3f) * 0.9f + Mathf.Sin(Time.time * 31.7f) * 0.45f;
                phase2AxePointLight.intensity = flick;
            }
        }

        private void TickPoiseDecay(float dt)
        {
            if (_state == MinotaurState.PoiseKneel || _poiseDamage <= 0f) return;
            float delay = config != null ? config.poiseDecayDelay : 5f;
            if (Time.time - _lastPoiseHitTime >= delay)
            {
                float rate = config != null ? config.poiseDecayPerSec : 7f;
                _poiseDamage = Mathf.Max(0f, _poiseDamage - rate * dt);
            }
        }

        private void SmashNearbyProps(float radius, Vector3 dir)
        {
            if (breakableProps == null) return;
            for (int i = 0; i < breakableProps.Length; i++)
            {
                if (breakableProps[i] != null && !breakableProps[i].IsBroken)
                    breakableProps[i].TrySmashNear(transform.position, radius, dir);
            }
        }

        private void EmitSnortSteam(int count = 12)
        {
            if (CombatFeelDirector.Instance != null && _headBone != null)
                CombatFeelDirector.Instance.SpawnBossSteam(_headBone.position + transform.forward * 0.38f + Vector3.down * 0.1f, count);
        }

        private void EmitAxeGroundDragSparks(float dt)
        {
            _axeDragSparkTimer -= dt;
            if (_axeDragSparkTimer > 0f || CombatFeelDirector.Instance == null) return;
            _axeDragSparkTimer = 0.045f;

            Vector3 tipWorld = (axeHitbox != null && axeHitbox.BladeTip != null)
                ? axeHitbox.BladeTip.position
                : (transform.position + transform.right * 1.4f + transform.forward * 1.6f);
            Vector3 groundDragPt = new Vector3(tipWorld.x, 0.04f, tipWorld.z);
            CombatFeelDirector.Instance.SpawnAxeDragSparks(groundDragPt, transform.right, _isPhase2 ? 10 : 6);
        }

        private void TickIntroRoar(float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            _desiredAnimBaseSpeed = 1.02f;

            if (!_hit1Done && u >= 0.24f)
            {
                _hit1Done = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayRoar();
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.58f);
                    CombatFeelDirector.Instance.TriggerRumble(0.55f, 0.35f, 0.45f);
                    CombatFeelDirector.Instance.SpawnGroundDust(transform.position, 24, leaveCrater: false);
                }
                if (CombatVfxPool.Instance != null)
                    CombatVfxPool.Instance.SpawnShockwaveRing(transform.position, endRadius: 7.5f, duration: 0.42f, fieryInferno: false);
                EmitSnortSteam(18);
            }

            if (_stateTimer >= _stateDuration)
                BeginFightingImmediate();
        }

        // Tactical boss brain: stalking, backhop, & adaptive attacks
        private void TickChase(float dt, float speedScale)
        {
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
            _desiredAnimBaseSpeed = 1f;
            if (targetPlayer == null) return;

            float p2Thresh = config != null ? config.phase2Threshold : 0.5f;
            if (!_isPhase2 && _hp <= _effectiveMaxHp * p2Thresh)
            {
                if (OnPhase2CutsceneTriggered != null)
                {
                    OnPhase2CutsceneTriggered.Invoke();
                }
                else
                {
                    EnterPhase2Transition();
                }
                return;
            }

            _attackCooldown -= dt;
            if (_stalkTimer > 0f) _stalkTimer = Mathf.Max(0f, _stalkTimer - dt);

            Vector3 toPlayer = targetPlayer.transform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            float angleToPlayer = toPlayer.sqrMagnitude > 0.05f ? Vector3.Angle(transform.forward, toPlayer.normalized) : 0f;

            // Evasive Backhop if Player aggressively lands 3 consecutive close hits!
            if (_consecutiveHitsTaken >= 3 && dist < 5.8f && _backhopCooldown <= 0f)
            {
                EnterEvasiveBackhop();
                return;
            }

            // Context-Aware Crimson Vial Heal Punish!
            if (targetPlayer.IsDrinkingVialNow && dist > 5.2f && _attackCooldown < 0.65f)
            {
                if (_isPhase2 && dist > 7.5f)
                {
                    BeginLeapCraterAttack();
                    return;
                }
                EmitSnortSteam(14);
                StartAttack(MinotaurState.BullChargePrep, StateChargePrep, 2, duration: 0.92f, crossfade: 0.15f);
                return;
            }

            TurnTowardPlayer(dt, (config != null ? config.turnSpeedDeg : 185f) * speedScale);

            if (_attackCooldown <= 0f && _stalkTimer <= 0f && angleToPlayer < 52f)
            {
                if (ChooseNextAttack(dist, speedScale))
                    return;
            }

            bool isTurningHard = angleToPlayer > 60f;
            bool isPredatorStalking = _stalkTimer > 0f && dist >= 5.2f && dist <= 11.2f && !isTurningHard;

            float baseWalk = (config != null ? config.walkSpeed : 4.25f) * speedScale;
            float desiredSpeed = 0f;
            Vector3 desiredMoveDir = transform.forward;

            if (isPredatorStalking)
            {
                desiredSpeed = baseWalk * 0.72f;
                desiredMoveDir = (transform.right * _stalkDirectionSign * 0.88f + transform.forward * (dist > 7.6f ? 0.45f : -0.15f)).normalized;
            }
            else if (dist > 3.35f)
            {
                desiredSpeed = baseWalk * (isTurningHard ? 0.35f : 1f);
                desiredMoveDir = transform.forward;
            }

            _currentWalkVel = Mathf.Lerp(_currentWalkVel, desiredSpeed, 1f - Mathf.Exp(-8.5f * dt));

            if (_currentWalkVel > 0.15f)
            {
                Vector2 arenaFlat = new Vector2(transform.position.x, transform.position.z);
                if (arenaFlat.magnitude > 24.8f)
                {
                    Vector3 toCenter = new Vector3(-transform.position.x, 0f, -transform.position.z).normalized;
                    desiredMoveDir = Vector3.Lerp(desiredMoveDir, toCenter, 0.36f).normalized;
                    if (isPredatorStalking) _stalkDirectionSign = -_stalkDirectionSign;
                }

                MoveInsideArena(desiredMoveDir * (_currentWalkVel * dt), avoidPillars: true);
                SmashNearbyProps(2.5f, desiredMoveDir);

                _hoofStepAccum += _currentWalkVel * dt;
                if (_hoofStepAccum >= 4.10f)
                {
                    _hoofStepAccum -= 4.10f;
                    if (AudioDirector.Instance != null)
                        AudioDirector.Instance.PlayStompAt(transform.position);
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(0.14f);
                        CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.08f, 10);
                    }
                }
            }

            if (animator != null)
            {
                if (_currentWalkVel > 0.25f)
                {
                    float strideRatio = Mathf.Clamp(_currentWalkVel / NaturalWalkStrideSpeed, 0.65f, 2.25f);
                    animator.SetFloat(AnimSpeed, 1f, 0.14f, dt);
                    animator.SetFloat(AnimWalkSpeedMul, strideRatio, 0.10f, dt);
                }
                else if (isTurningHard)
                {
                    animator.SetFloat(AnimSpeed, 0.72f, 0.12f, dt);
                    animator.SetFloat(AnimWalkSpeedMul, 1.35f, 0.10f, dt);
                }
                else
                {
                    animator.SetFloat(AnimSpeed, 0f, 0.18f, dt);
                    animator.SetFloat(AnimWalkSpeedMul, 1f, 0.12f, dt);
                }
            }
        }

        private void EnterEvasiveBackhop()
        {
            _consecutiveHitsTaken = 0;
            _backhopCooldown = 5.5f;
            _state = MinotaurState.EvasiveBackhop;
            _stateTimer = 0f;
            _stateDuration = 0.62f;
            _desiredAnimBaseSpeed = 1.38f;
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);

            EmitSnortSteam(14);
            TriggerBossWeightSquat(1.4f);
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayStompAt(transform.position);
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.SpawnGroundDust(transform.position, 18);
                CombatFeelDirector.Instance.ShakeCamera(0.32f);
            }
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnShockwaveRing(transform.position, endRadius: 4.5f, duration: 0.28f, fieryInferno: false);
            if (animator != null)
                animator.CrossFadeInFixedTime(StateStomp, 0.12f);
        }

        private void TickEvasiveBackhop(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            TurnTowardPlayer(dt, 260f);

            float hopBackSpeed = u < 0.72f ? Mathf.Lerp(10.5f, 4.2f, u / 0.72f) : 0.8f;
            MoveInsideArena(-transform.forward * (hopBackSpeed * dt), avoidPillars: true);

            if (_stateTimer >= _stateDuration)
            {
                if (_isPhase2 && Random.value < 0.55f)
                {
                    BeginLeapCraterAttack();
                    return;
                }
                StartAttack(MinotaurState.BullChargePrep, StateChargePrep, 2, duration: 0.86f / p2Mul, crossfade: 0.14f);
            }
        }

        private void TickDeflectRecoil(float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            _desiredAnimBaseSpeed = 1.15f;
            MoveInsideArena(-transform.forward * (3.2f * (1f - u) * dt), avoidPillars: true);

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.42f, startStalk: false);
        }

        private void EnterHeavyFlinch()
        {
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
            _state = MinotaurState.HeavyFlinch;
            _stateTimer = 0f;
            _stateDuration = 0.48f;
            _desiredAnimBaseSpeed = 1.25f;
            TriggerBossWeightSquat(1.35f);
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayRoarAt(transform.position);
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.08f, 12);
            if (animator != null)
                animator.CrossFadeInFixedTime(StateWallStun, 0.10f);
        }

        private void TickHeavyFlinch(float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            _desiredAnimBaseSpeed = Mathf.Lerp(1.35f, 0.95f, u);
            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.35f, startStalk: false);
        }

        private void BeginLeapCraterAttack()
        {
            EmitSnortSteam(16);
            StartAttack(MinotaurState.LeapCraterSlam, StateLeapSlam, 5, duration: 2.15f, crossfade: 0.16f);
            _leapStartPos = transform.position;
            Vector3 offset = transform.position - targetPlayer.transform.position;
            offset.y = 0f;
            _leapTargetPos = targetPlayer.transform.position + (offset.sqrMagnitude > 0.1f ? offset.normalized * 1.85f : Vector3.zero);
            _leapTargetPos.y = 0f;
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnGoldenSlamRing(_leapTargetPos + transform.forward * 2.0f, radius: 5.0f, duration: 0.95f);
        }

        private bool ChooseNextAttack(float distToPlayer, float speedScale)
        {
            // Phase 2 Ultimate Spectacle: Cataclysmic Bloodflame Meteor!
            if (_isPhase2 && _meteorCooldown <= 0f && distToPlayer >= 4.5f && UnityEngine.Random.value < 0.42f)
            {
                BeginBloodflameMeteor();
                return true;
            }

            // Anti-Turtle Guard Punish
            if (targetPlayer != null && targetPlayer.IsGuardingNow && distToPlayer <= 5.6f)
            {
                if (_isPhase2 && UnityEngine.Random.value < 0.55f && _lastAttackIndex != 6)
                {
                    TriggerPerilousHornGore(speedScale);
                    return true;
                }
                if (distToPlayer <= 4.8f && _lastAttackIndex != 3)
                {
                    StartAttack(MinotaurState.CloseStomp, StateStomp, 3, duration: 1.24f / speedScale, crossfade: 0.18f);
                    return true;
                }
            }

            // Mid-to-Long Range: Tectonic Earthshaker, Leap Crater, or Bull Charge!
            if (distToPlayer > 7.4f)
            {
                if (_earthshakerCooldown <= 0f && distToPlayer <= 16.5f && UnityEngine.Random.value < 0.46f)
                {
                    BeginTectonicEarthshaker(speedScale);
                    return true;
                }
                if (_isPhase2 && UnityEngine.Random.value < 0.56f && _lastAttackIndex != 5)
                {
                    BeginLeapCraterAttack();
                    return true;
                }
                if (_lastAttackIndex != 2)
                {
                    EmitSnortSteam(14);
                    StartAttack(MinotaurState.BullChargePrep, StateChargePrep, 2, duration: 0.94f / speedScale, crossfade: 0.16f);
                    if (CombatVfxPool.Instance != null)
                        CombatVfxPool.Instance.SpawnGoldenChargeLine(transform.position, transform.forward, 22f, 3.2f, 0.72f);
                    return true;
                }
            }

            if (distToPlayer <= 7.4f)
            {
                int pool = _isPhase2 ? 7 : 5;
                int roll = UnityEngine.Random.Range(0, pool);
                if (roll == _lastAttackIndex) roll = (roll + 1) % pool;

                switch (roll)
                {
                    case 0:
                        EmitSnortSteam(12);
                        StartAttack(MinotaurState.DelayedOverheadSlam, StateOverhead, 0, duration: 1.72f / speedScale, crossfade: 0.20f);
                        if (CombatVfxPool.Instance != null)
                            CombatVfxPool.Instance.SpawnGoldenSlamRing(transform.position + transform.forward * 3.85f, 3.85f, 0.68f);
                        return true;
                    case 1:
                        _rollCatchHold = false;
                        StartAttack(MinotaurState.Cleave1, StateCleave1, 1, duration: 1.44f / speedScale, crossfade: 0.20f);
                        return true;
                    case 2:
                        if (distToPlayer < 4.8f)
                        {
                            StartAttack(MinotaurState.CloseStomp, StateStomp, 3, duration: 1.24f / speedScale, crossfade: 0.18f);
                            return true;
                        }
                        if (_earthshakerCooldown <= 0f)
                        {
                            BeginTectonicEarthshaker(speedScale);
                            return true;
                        }
                        StartAttack(MinotaurState.DelayedOverheadSlam, StateOverhead, 0, duration: 1.72f / speedScale, crossfade: 0.20f);
                        return true;
                    case 3:
                        if (_earthshakerCooldown <= 0f && distToPlayer >= 4.2f)
                        {
                            BeginTectonicEarthshaker(speedScale);
                            return true;
                        }
                        EmitSnortSteam(14);
                        StartAttack(MinotaurState.BullChargePrep, StateChargePrep, 2, duration: 0.94f / speedScale, crossfade: 0.16f);
                        if (CombatVfxPool.Instance != null)
                            CombatVfxPool.Instance.SpawnGoldenChargeLine(transform.position, transform.forward, 22f, 3.2f, 0.72f);
                        return true;
                    case 4:
                        StartAttack(MinotaurState.SpinSweep, StateSpinSweep, 4, duration: 1.78f / speedScale, crossfade: 0.20f);
                        return true;
                    case 5:
                        TriggerPerilousHornGore(speedScale);
                        return true;
                    case 6:
                        BeginBloodflameMeteor();
                        return true;
                }
            }
            return false;
        }

        private void BeginTectonicEarthshaker(float speedScale)
        {
            _earthshakerCooldown = _isPhase2 ? 7.5f : 10.5f;
            EmitSnortSteam(16);
            if (_voiceCalloutCooldown <= 0f && AudioDirector.Instance != null)
            {
                _voiceCalloutCooldown = 11f;
                AudioDirector.Instance.PlayVoiceBossKneel();
            }
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.PingDirectionalThreat(transform.position, new Color(1.0f, 0.65f, 0.22f), 1.1f);
            StartAttack(MinotaurState.TectonicEarthshaker, StateOverhead, 8, duration: 1.88f / speedScale, crossfade: 0.20f);
        }

        private void BeginBloodflameMeteor()
        {
            _meteorCooldown = 16.5f;
            EmitSnortSteam(24);
            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlayVoiceBossBurn();
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.PingDirectionalThreat(transform.position, new Color(1.0f, 0.16f, 0.12f), 1.4f);
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnRedLightningBurst(transform.position, boltCount: 6, spreadRadius: 3.4f, heightScale: 1.25f);

            StartAttack(MinotaurState.BloodflameMeteor, StateLeapSlam, 9, duration: 2.55f, crossfade: 0.18f);
            _leapStartPos = transform.position;
            _leapTargetPos = targetPlayer != null ? targetPlayer.transform.position : Vector3.zero;
            _leapTargetPos.y = 0f;
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnGoldenSlamRing(_leapTargetPos, radius: 6.2f, duration: 1.15f);
        }

        private static float EvaluateBossSwingSpeed(float u, float windupEnd, float strikeEnd, float windupSpd, float whipSpd, float settleSpd)
        {
            if (u < windupEnd)
            {
                float t = Mathf.Clamp01(u / Mathf.Max(0.02f, windupEnd));
                return Mathf.Lerp(windupSpd, whipSpd, t * t * t);
            }
            if (u <= strikeEnd)
            {
                float t = Mathf.Clamp01((u - windupEnd) / Mathf.Max(0.02f, strikeEnd - windupEnd));
                return Mathf.Lerp(whipSpd, settleSpd, t * t);
            }
            float rec = Mathf.Clamp01((u - strikeEnd) / Mathf.Max(0.05f, 1f - strikeEnd));
            return Mathf.Lerp(settleSpd, 1.0f, rec * rec);
        }

        private void TriggerPerilousHornGore(float speedScale)
        {
            StartAttack(MinotaurState.PerilousHornGore, StateHornGore, 6, duration: 1.64f / speedScale, crossfade: 0.18f);
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHornWarning(transform.position + Vector3.up * 2.2f);
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.PingDirectionalThreat(transform.position, new Color(1.0f, 0.12f, 0.10f), 1.45f);
                if (_headBone != null)
                {
                    CombatFeelDirector.Instance.SpawnEmberBurst(_headBone.position, 22);
                    CombatFeelDirector.Instance.SpawnBossSteam(_headBone.position + transform.forward * 0.3f, 16);
                }
            }
            if (CombatVfxPool.Instance != null && _headBone != null)
            {
                CombatVfxPool.Instance.SpawnClashLight(_headBone.position, new Color(1.0f, 0.12f, 0.10f), 12.5f, 7.2f, 0.32f);
                CombatVfxPool.Instance.SpawnShockwaveRing(_headBone.position, endRadius: 2.8f, duration: 0.24f, fieryInferno: true, heightScale: 0.85f);
            }
        }

        private void StartAttack(MinotaurState next, int animHash, int attackIdx, float duration, float crossfade)
        {
            _state = next;
            _stateTimer = 0f;
            _stateDuration = Mathf.Max(0.25f, duration);
            _desiredAnimBaseSpeed = 1f;
            _whooshPlayed = false;
            _hit1Done = false;
            _hit2Done = false;
            _currentWalkVel = 0f;
            _lastAttackIndex = attackIdx;
            if (axeHitbox != null) axeHitbox.BeginSwing();
            if (hornHitbox != null) hornHitbox.BeginSwing();
            if (animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(animHash, crossfade);
            }
        }

        // Boss attacks, axe sand-drag sparks, & 3-hit phase 2 combos
        private void TickOverheadSlam(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.34f) TurnTowardPlayer(dt, 155f * p2Mul);
            _desiredAnimBaseSpeed = EvaluateBossSwingSpeed(u, 0.34f, 0.46f, 0.58f, 2.38f, 0.44f) * p2Mul;

            if (axeSlashTrail != null)
                axeSlashTrail.SetEmitting(u >= 0.31f && u <= 0.47f, fieryEmber: _isPhase2, boostLevel: _isPhase2 ? 1.35f : 0.25f);

            if (!_hit1Done && u >= 0.43f)
            {
                _hit1Done = true;
                TriggerBossWeightSquat(1.75f);
                Vector3 impactCenter = transform.position + transform.forward * 3.85f;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(impactCenter);
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.75f);
                    CombatFeelDirector.Instance.SpawnGroundDust(impactCenter, 34, leaveCrater: true, craterSize: 4.8f, fieryMagma: _isPhase2);
                    if (_isPhase2) CombatFeelDirector.Instance.SpawnEmberBurst(impactCenter, 28);
                }
                if (_isPhase2 && CombatVfxPool.Instance != null)
                    CombatVfxPool.Instance.SpawnRedLightningBurst(impactCenter, boltCount: 4, spreadRadius: 2.8f, heightScale: 0.95f);

                ShatterPillarsNear(impactCenter, 4.2f);
                SmashNearbyProps(4.2f, transform.forward);
                CheckRadialHitPlayer(impactCenter, 3.85f, config != null ? config.overheadSlamDamage : 36f, 1.45f);
            }

            if (_isPhase2 && u >= 0.84f && targetPlayer != null && Vector3.Distance(transform.position, targetPlayer.transform.position) < 5.4f && UnityEngine.Random.value < 0.48f)
            {
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                StartAttack(MinotaurState.QuickSwipeFollowup, StateQuickSwipe, 7, duration: 1.36f / p2Mul, crossfade: 0.20f);
                return;
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.76f);
        }

        // Signature Elden Ring Demigod Move 1: 3-Lane Tectonic Earthshaker Eruption!
        private void TickTectonicEarthshaker(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.36f) TurnTowardPlayer(dt, 175f * p2Mul);
            _desiredAnimBaseSpeed = EvaluateBossSwingSpeed(u, 0.36f, 0.48f, 0.54f, 2.42f, 0.48f) * p2Mul;

            if (axeSlashTrail != null)
                axeSlashTrail.SetEmitting(u >= 0.32f && u <= 0.48f, fieryEmber: true, boostLevel: _isPhase2 ? 1.45f : 0.65f);

            if (!_hit1Done && u >= 0.44f)
            {
                _hit1Done = true;
                TriggerBossWeightSquat(2.1f);
                Vector3 slamOrigin = transform.position + transform.forward * 3.6f;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(slamOrigin);
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.88f);
                    CombatFeelDirector.Instance.TriggerRumble(0.82f, 0.65f, 0.28f);
                    CombatFeelDirector.Instance.SpawnGroundDust(slamOrigin, 34, leaveCrater: true, craterSize: 4.8f, fieryMagma: _isPhase2);
                }

                CheckRadialHitPlayer(slamOrigin, 3.6f, 38f, 1.45f);

                if (CombatVfxPool.Instance != null)
                {
                    CombatVfxPool.Instance.SpawnShockwaveRing(slamOrigin, endRadius: 7.2f, duration: 0.38f, fieryInferno: _isPhase2, heightScale: 1.35f);
                    float[] fanAngles = { -19f, 0f, 19f };
                    for (int lane = 0; lane < fanAngles.Length; lane++)
                    {
                        Vector3 laneDir = Quaternion.Euler(0f, fanAngles[lane], 0f) * transform.forward;
                        CombatVfxPool.Instance.SpawnTectonicSpikeLine(
                            slamOrigin,
                            laneDir,
                            spikeCount: 7,
                            spacing: 2.35f,
                            stepDelay: 0.068f,
                            scaleBase: _isPhase2 ? 1.28f : 1.12f,
                            fiery: _isPhase2,
                            onEachSpikeErupt: spikeWorld =>
                            {
                                if (targetPlayer != null && !targetPlayer.IsDead && !_hit2Done)
                                {
                                    Vector3 dp = targetPlayer.transform.position - spikeWorld;
                                    float dy = dp.y;
                                    dp.y = 0f;
                                    if (dp.magnitude <= 1.65f)
                                    {
                                        if (targetPlayer.IsJumpEvadingLowAttack || dy >= 0.52f)
                                        {
                                            targetPlayer.NotifyJumpEvadeSuccess(spikeWorld);
                                        }
                                        else
                                        {
                                            _hit2Done = true;
                                            targetPlayer.ReceiveBossAttack(32f, spikeWorld, 1.35f, false, targetPlayer.transform.position + Vector3.up * 0.9f);
                                        }
                                    }
                                }
                            });
                    }
                }
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.85f);
        }

        private void TickCleave1(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            // Physical Tell: Drag Executioner Greataxe through sand with stretched sparks before cleaving!
            if (u >= 0.08f && u <= 0.38f)
                EmitAxeGroundDragSparks(dt);

            // Read player panic-roll to arm delayed roll-catch timing on Cleave2!
            if (u >= 0.30f && u <= 0.65f && targetPlayer != null && targetPlayer.State == GladiatorState.Rolling)
                _rollCatchHold = true;

            if (u < 0.38f) TurnTowardPlayer(dt, 185f * p2Mul);
            if (u >= 0.36f && u <= 0.62f)
                MoveInsideArena(transform.forward * (4.8f * dt), avoidPillars: true);

            _desiredAnimBaseSpeed = EvaluateBossSwingSpeed(u, 0.40f, 0.66f, 0.66f, 2.05f, 0.72f) * p2Mul;

            if (!_whooshPlayed && u >= 0.44f)
            {
                _whooshPlayed = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwingAt(transform.position + Vector3.up * 2.2f);
                if (_isPhase2 && CombatVfxPool.Instance != null)
                {
                    CombatVfxPool.Instance.SpawnCrescentSlashWave(
                        transform.position + Vector3.up * 2.1f + transform.forward * 2.6f,
                        transform.forward,
                        speed: 22f,
                        duration: 0.55f,
                        widthScale: 1.35f,
                        rollAngleDeg: 18f,
                        goldenSacred: false,
                        targetToHit: targetPlayer != null ? targetPlayer.transform : null,
                        hitRadius: 2.1f,
                        onHitTarget: hp =>
                        {
                            if (!_hit1Done && targetPlayer != null && !targetPlayer.IsDead)
                            {
                                _hit1Done = true;
                                targetPlayer.ReceiveBossAttack(26f, hp, 1.05f, false, targetPlayer.transform.position + Vector3.up * 1.0f);
                            }
                        });
                }
            }

            if (axeSlashTrail != null)
                axeSlashTrail.SetEmitting(u >= 0.44f && u <= 0.68f, fieryEmber: _isPhase2, boostLevel: _isPhase2 ? 1.35f : 0.25f);

            if (!_hit1Done && u >= 0.46f && u <= 0.68f)
            {
                SmashNearbyProps(4.4f, transform.forward);
                if (CheckTrue3DBladeHitPlayer(axeHitbox, config != null ? config.cleaveDamage : 26f, 1.0f))
                    _hit1Done = true;
            }

            if (u >= 0.82f && targetPlayer != null)
            {
                float dist = Vector3.Distance(transform.position, targetPlayer.transform.position);
                if (dist <= 7.2f || _isPhase2)
                {
                    if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                    float cleave2Dur = (_rollCatchHold ? 1.38f : 1.18f) / p2Mul;
                    StartAttack(MinotaurState.Cleave2, StateCleave2, 1, duration: cleave2Dur, crossfade: 0.18f);
                    return;
                }
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.68f);
        }

        private void TickCleave2(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.32f) TurnTowardPlayer(dt, 195f * p2Mul);
            if (u >= 0.25f && u <= 0.52f)
                MoveInsideArena(transform.forward * (3.4f * dt), avoidPillars: true);

            float windupSpd = _rollCatchHold ? 0.82f : 1.12f;
            _desiredAnimBaseSpeed = (u < 0.32f ? windupSpd : (u <= 0.60f ? 1.72f : 1.12f)) * p2Mul;

            if (!_whooshPlayed && u >= 0.32f)
            {
                _whooshPlayed = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwingAt(transform.position + Vector3.up * 1.6f);
            }

            if (axeSlashTrail != null)
                axeSlashTrail.SetEmitting(u >= 0.32f && u <= 0.58f, fieryEmber: _isPhase2, boostLevel: _isPhase2 ? 1.35f : 0.25f);

            if (!_hit1Done && u >= 0.34f && u <= 0.58f)
            {
                if (CheckTrue3DBladeHitPlayer(axeHitbox, (config != null ? config.cleaveDamage : 26f) * 1.12f, 1.15f))
                    _hit1Done = true;
            }

            // Phase 2 3-Hit Combo Finisher: Cleave1 -> Cleave2 -> Delayed Overhead Slam!
            if (_isPhase2 && u >= 0.80f && targetPlayer != null)
            {
                float dist = Vector3.Distance(transform.position, targetPlayer.transform.position);
                if (dist <= 5.2f && Random.value < 0.60f)
                {
                    if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                    EmitSnortSteam(12);
                    StartAttack(MinotaurState.DelayedOverheadSlam, StateOverhead, 0, duration: 1.48f / p2Mul, crossfade: 0.18f);
                    return;
                }
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.72f);
        }

        private void TickQuickSwipeFollowup(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.34f) TurnTowardPlayer(dt, 210f * p2Mul);
            _desiredAnimBaseSpeed = (u < 0.36f ? 1.55f : (u <= 0.62f ? 2.15f : 1.65f)) * p2Mul;

            if (!_whooshPlayed && u >= 0.38f)
            {
                _whooshPlayed = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwingAt(transform.position + Vector3.up * 1.5f);
            }

            if (axeSlashTrail != null)
                axeSlashTrail.SetEmitting(u >= 0.38f && u <= 0.60f, fieryEmber: _isPhase2);

            if (!_hit1Done && u >= 0.40f && u <= 0.60f)
            {
                if (CheckTrue3DBladeHitPlayer(axeHitbox, (config != null ? config.cleaveDamage : 26f) * 0.92f, 0.95f))
                    _hit1Done = true;
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.72f);
        }

        private void TickPerilousHornGore(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.32f)
            {
                TurnTowardPlayer(dt, 220f * p2Mul);
                if (!_whooshPlayed && u >= 0.04f)
                {
                    _whooshPlayed = true;
                    Vector3 hornPos = hornHitbox != null && hornHitbox.BladeTip != null
                        ? hornHitbox.BladeTip.position
                        : (LockOnAnchor.position + Vector3.up * 1.05f + transform.forward * 0.45f);
                    if (CombatVfxPool.Instance != null)
                    {
                        CombatVfxPool.Instance.SpawnClashLight(hornPos, new Color(1.0f, 0.16f, 0.10f), 13.0f, 6.8f, 0.24f);
                        CombatVfxPool.Instance.SpawnShockwaveRing(hornPos, endRadius: 2.3f, duration: 0.22f, fieryInferno: true, heightScale: 0.55f);
                    }
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.SpawnBladeShedSparks(hornPos, (transform.forward + Vector3.up * 0.35f).normalized, bloodflame: true, intensity: 1.4f);
                        CombatFeelDirector.Instance.SpawnDeflectSparks(hornPos, 14, transform.forward);
                    }
                }
            }
            else if (u <= 0.56f)
            {
                MoveInsideArena(transform.forward * (10.2f * (1f - (u - 0.32f) * 2.2f) * dt), avoidPillars: true);
                SmashNearbyProps(2.4f, transform.forward);
            }

            _desiredAnimBaseSpeed = (u < 0.30f ? 1.35f : (u <= 0.56f ? 2.05f : 1.55f)) * p2Mul;

            if (!_hit1Done && u >= 0.32f && u <= 0.56f)
            {
                float dmg = config != null ? config.hornGoreDamage : 48f;
                if (CheckTrue3DBladeHitPlayer(hornHitbox, dmg, 1.65f, unblockable: true))
                {
                    _hit1Done = true;
                    if (CombatFeelDirector.Instance != null)
                        CombatFeelDirector.Instance.SpawnEmberBurst(targetPlayer.transform.position + Vector3.up * 1.2f, 26);
                }
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.82f);
        }

        private void TickBullChargePrep(float dt, float p2Mul)
        {
            float prevU = _stateTimer / _stateDuration;
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            TurnTowardPlayer(dt, 240f * p2Mul);

            _desiredAnimBaseSpeed = 1.85f * p2Mul;

            if (prevU < 0.68f && u >= 0.68f)
            {
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayStompAt(transform.position);
                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + transform.forward * 0.8f, 12);
                EmitSnortSteam(16);
            }

            if (_stateTimer >= _stateDuration)
            {
                _state = MinotaurState.BullCharging;
                _stateTimer = 0f;
                _stateDuration = 1.65f;
                _hit1Done = false;
                _hoofStepAccum = 0f;
                _chargeDir = transform.forward;
                _chargeDir.y = 0f;
                if (_chargeDir.sqrMagnitude < 0.01f) _chargeDir = Vector3.forward;
                _chargeDir.Normalize();
                if (hornHitbox != null) hornHitbox.BeginSwing();

                _desiredAnimBaseSpeed = 2.45f;
                if (animator != null)
                    animator.CrossFadeInFixedTime(StateChargeLoop, 0.14f);
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayRoarAt(transform.position);
            }
        }

        private void TickBullCharging(float dt)
        {
            _stateTimer += dt;
            _desiredAnimBaseSpeed = 2.45f;
            float spd = (config != null ? config.bullChargeSpeed : 15.6f) * (_isPhase2 ? 1.12f : 1f);

            if (targetPlayer != null && _stateTimer < 0.65f)
            {
                Vector3 toP = targetPlayer.transform.position - transform.position;
                toP.y = 0f;
                if (toP.sqrMagnitude > 1f)
                {
                    _chargeDir = Vector3.RotateTowards(_chargeDir, toP.normalized, 14f * Mathf.Deg2Rad * dt, 0f).normalized;
                    transform.rotation = Quaternion.LookRotation(_chargeDir, Vector3.up);
                }
            }

            Vector3 nextPos = transform.position + _chargeDir * (spd * dt);
            nextPos.y = 0f;
            SmashNearbyProps(2.4f, _chargeDir);

            _hoofStepAccum += spd * dt;
            if (_hoofStepAccum >= 4.2f)
            {
                _hoofStepAccum -= 4.2f;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayStompAt(transform.position);
                if (CombatFeelDirector.Instance != null) CombatFeelDirector.Instance.SpawnFootstepDust(transform.position, 9);
            }

            if (arenaPillars != null)
            {
                for (int i = 0; i < arenaPillars.Length; i++)
                {
                    DestructiblePillar pil = arenaPillars[i];
                    if (pil == null || pil.IsBroken) continue;
                    Vector3 diff = nextPos - pil.transform.position;
                    diff.y = 0f;
                    if (diff.magnitude <= 2.25f)
                    {
                        pil.Shatter(_chargeDir);
                        EnterWallStun();
                        return;
                    }
                }
            }

            if (!_hit1Done && targetPlayer != null && !targetPlayer.IsDead)
            {
                Vector3 pt = targetPlayer.transform.position + Vector3.up * 1.1f;
                bool hornHit = hornHitbox != null && hornHitbox.CheckSweptHurtbox(targetPlayer.CharacterAnimator, targetPlayer.transform.position, 1.82f, 0.62f, out pt, out _);
                if (!hornHit) pt = targetPlayer.transform.position + Vector3.up * 1.1f;
                Vector3 toP = targetPlayer.transform.position - nextPos;
                toP.y = 0f;
                if (hornHit || toP.magnitude <= 1.85f)
                {
                    _hit1Done = true;
                    targetPlayer.ReceiveBossAttack(config != null ? config.bullChargeDamage : 40f, transform.position, 1.55f, false, pt);
                    if (CombatFeelDirector.Instance != null)
                        CombatFeelDirector.Instance.SpawnGroundDust(nextPos, 16);
                }
            }

            if (ResolveBossArenaBoundsAndObstacles(ref nextPos))
            {
                MoveBossPosition(new Vector3(nextPos.x, 0f, nextPos.z));
                if (fogGateObstacleCollider != null && _lastHitObstacle == fogGateObstacleCollider && CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.SpawnDeflectSparks(transform.position + _chargeDir * 1.4f + Vector3.up * 2.2f, 22, -_chargeDir);
                }
                if (!_hit1Done)
                {
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(transform.position);
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(0.68f);
                        CombatFeelDirector.Instance.SpawnGroundDust(transform.position + _chargeDir * 1.4f, 28, leaveCrater: true, craterSize: 3.4f, fieryMagma: _isPhase2);
                    }
                    EnterWallStun();
                    return;
                }
                EnterBullChargeBraking();
                return;
            }

            MoveBossPosition(nextPos);

            if (_stateTimer >= _stateDuration)
                EnterBullChargeBraking();
        }

        private void EnterBullChargeBraking()
        {
            _state = MinotaurState.BullChargeBraking;
            _stateTimer = 0f;
            _stateDuration = 0.52f;
            _skidDustTimer = 0f;
            _desiredAnimBaseSpeed = 1.15f;
            if (animator != null)
                animator.CrossFadeInFixedTime(StateStomp, 0.16f);
        }

        private void TickBullChargeBraking(float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            float skidSpeed = Mathf.Lerp(11.5f, 0f, Ease.OutCubic(u));
            MoveInsideArena(_chargeDir * (skidSpeed * dt), avoidPillars: true);

            _skidDustTimer -= dt;
            if (_skidDustTimer <= 0f && u < 0.85f)
            {
                _skidDustTimer = 0.08f;
                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + _chargeDir * 0.8f, 10);
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.62f);
        }

        private void EnterWallStun()
        {
            _state = MinotaurState.WallStunned;
            _stateTimer = 0f;
            _stateDuration = 2.45f;
            _desiredAnimBaseSpeed = 1f;
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
            if (animator != null)
                animator.CrossFadeInFixedTime(StateWallStun, 0.12f);
        }

        private void TickWallStunned(float dt)
        {
            _stateTimer += dt;
            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.45f, startStalk: false);
        }

        private void TickCloseStomp(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.45f) TurnTowardPlayer(dt, 165f * p2Mul);
            _desiredAnimBaseSpeed = (u < 0.55f ? 1.35f : (u <= 0.82f ? 1.95f : 1.25f)) * p2Mul;

            if (!_hit1Done && u >= 0.74f)
            {
                _hit1Done = true;
                Vector3 stompPos = transform.position + transform.forward * 1.25f;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayStompAt(stompPos);
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.50f);
                    CombatFeelDirector.Instance.SpawnGroundDust(stompPos, 24, leaveCrater: true, craterSize: 2.9f, fieryMagma: _isPhase2);
                }
                CheckRadialHitPlayer(stompPos, 3.25f, config != null ? config.closeStompDamage : 22f, 1.1f);
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.55f);
        }

        private void EnterPhase2Transition()
        {
            _isPhase2 = true;
            _state = MinotaurState.Phase2Transition;
            _stateTimer = 0f;
            _stateDuration = 2.08f;
            _desiredAnimBaseSpeed = 1.02f;
            _hit1Done = false;
            _hit2Done = false;
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);

            if (animator != null)
                animator.CrossFadeInFixedTime(StatePhase2Roar, 0.16f);
        }

        private void TickPhase2Transition(float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            _desiredAnimBaseSpeed = 1.02f;

            if (!_hit1Done && u >= 0.24f)
            {
                _hit1Done = true;
                ApplyPhase2Visuals(true);
                EmitSnortSteam(20);
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.PlayRoar();
                    AudioDirector.Instance.PlayBossPhase2();
                }
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.68f);
                    CombatFeelDirector.Instance.TriggerRumble(0.65f, 0.45f, 0.4f);
                }
            }

            if (!_hit2Done && u >= 0.66f)
            {
                _hit2Done = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlam();
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.92f);
                    CombatFeelDirector.Instance.TriggerRumble(0.88f, 0.72f, 0.35f);
                    CombatFeelDirector.Instance.SpawnEmberBurst(transform.position + Vector3.up * 0.6f, 44);
                    CombatFeelDirector.Instance.SpawnGroundDust(transform.position, 36, leaveCrater: true, craterSize: 5.2f, fieryMagma: true);
                }
                // Massive 3D Inferno Shockwave Dome!
                if (CombatVfxPool.Instance != null)
                    CombatVfxPool.Instance.SpawnShockwaveRing(transform.position, endRadius: 11.5f, duration: 0.48f, fieryInferno: true, heightScale: 2.35f);

                ShatterPillarsNear(transform.position, 4.5f);
                SmashNearbyProps(5.5f, transform.forward);
                CheckRadialHitPlayer(transform.position, 5.4f, config != null ? config.phase2RoarDamage : 24f, 1.5f);
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.45f);
        }

        private void TickLeapCraterSlam(float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            _desiredAnimBaseSpeed = u < 0.17f ? 1.25f : (u <= 0.58f ? 1.52f : 1.38f);

            if (u < 0.17f)
            {
                TurnTowardPlayer(dt, 240f);
                if (targetPlayer != null)
                {
                    Vector3 flatTarget = targetPlayer.transform.position;
                    flatTarget.y = 0f;
                    ResolveBossArenaBoundsAndObstacles(ref flatTarget);
                    _leapTargetPos = new Vector3(flatTarget.x, 0f, flatTarget.z);
                }
            }
            else if (u <= 0.56f)
            {
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(u >= 0.40f, fieryEmber: true);
                float airU = Mathf.Clamp01((u - 0.17f) / 0.39f);
                Vector3 horiz = Vector3.Lerp(_leapStartPos, _leapTargetPos, airU);
                float extraArc = Mathf.Sin(airU * Mathf.PI) * 3.85f;
                MoveBossPosition(new Vector3(horiz.x, extraArc, horiz.z));

                Vector3 lookDir = _leapTargetPos - _leapStartPos;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.05f)
                    transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
            else
            {
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                Vector3 landed = transform.position;
                landed.y = 0f;
                ResolveBossArenaBoundsAndObstacles(ref landed);
                MoveBossPosition(landed);

                if (!_hit1Done)
                {
                    _hit1Done = true;
                    TriggerBossWeightSquat(2.2f);
                    Vector3 crater = transform.position + transform.forward * 2.6f;
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(crater);
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(0.95f);
                        CombatFeelDirector.Instance.TriggerRumble(0.88f, 0.65f, 0.32f);
                        CombatFeelDirector.Instance.SpawnEmberBurst(crater + Vector3.up * 0.4f, 44);
                        CombatFeelDirector.Instance.SpawnGroundDust(crater, 38, leaveCrater: true, craterSize: 5.8f, fieryMagma: true);
                    }
                    if (CombatVfxPool.Instance != null)
                        CombatVfxPool.Instance.SpawnRedLightningBurst(crater, boltCount: 5, spreadRadius: 3.6f, heightScale: 1.15f);
                    ShatterPillarsNear(crater, 4.8f);
                    SmashNearbyProps(5.5f, transform.forward);
                    CheckRadialHitPlayer(crater, 4.8f, config != null ? config.leapCraterDamage : 44f, 1.6f);
                }
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.75f);
        }

        // Signature Elden Ring Demigod Move 2: Phase 2 Ultimate Cataclysmic Bloodflame Meteor!
        private void TickBloodflameMeteor(float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.22f)
            {
                _desiredAnimBaseSpeed = 0.72f;
                TurnTowardPlayer(dt, 260f);
                if (targetPlayer != null)
                {
                    Vector3 flatTarget = targetPlayer.transform.position;
                    flatTarget.y = 0f;
                    ResolveBossArenaBoundsAndObstacles(ref flatTarget);
                    _leapTargetPos = new Vector3(flatTarget.x, 0f, flatTarget.z);
                }
            }
            else if (u <= 0.60f)
            {
                float airU = Mathf.Clamp01((u - 0.22f) / 0.38f);
                _desiredAnimBaseSpeed = airU < 0.65f ? 1.15f : 2.35f;
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(airU >= 0.55f, fieryEmber: true, boostLevel: 1.50f);

                Vector3 horiz = Vector3.Lerp(_leapStartPos, _leapTargetPos, Ease.InOutSine(airU));
                float meteorHeight = Mathf.Sin(airU * Mathf.PI) * 10.6f;
                MoveBossPosition(new Vector3(horiz.x, meteorHeight, horiz.z));

                Vector3 lookDir = _leapTargetPos - _leapStartPos;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.05f)
                    transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
            else
            {
                _desiredAnimBaseSpeed = 0.75f;
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                Vector3 landed = transform.position;
                landed.y = 0f;
                ResolveBossArenaBoundsAndObstacles(ref landed);
                MoveBossPosition(landed);

                if (!_hit1Done)
                {
                    _hit1Done = true;
                    TriggerBossWeightSquat(2.8f);
                    Vector3 cataclysmPos = transform.position + transform.forward * 2.2f;
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(cataclysmPos);
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(1.25f);
                        CombatFeelDirector.Instance.TriggerRumble(1.0f, 0.92f, 0.45f);
                        CombatFeelDirector.Instance.SpawnEmberBurst(cataclysmPos + Vector3.up * 0.6f, 60);
                        CombatFeelDirector.Instance.SpawnGroundDust(cataclysmPos, 46, leaveCrater: true, craterSize: 7.5f, fieryMagma: true);
                    }
                    if (CombatVfxPool.Instance != null)
                    {
                        CombatVfxPool.Instance.SpawnShockwaveRing(cataclysmPos, endRadius: 14.5f, duration: 0.52f, fieryInferno: true, heightScale: 2.2f);
                        CombatVfxPool.Instance.SpawnShockwaveRing(cataclysmPos, endRadius: 8.5f, duration: 0.34f, fieryInferno: true, heightScale: 1.4f);
                        CombatVfxPool.Instance.SpawnRedLightningBurst(cataclysmPos, boltCount: 8, spreadRadius: 6.2f, heightScale: 1.45f);
                        CombatVfxPool.Instance.SpawnTectonicSpikeRing(cataclysmPos, radius: 6.6f, count: 12, delay: 0.06f, scaleBase: 1.35f, fiery: true,
                            onEachSpikeErupt: _ => CheckRadialHitPlayer(cataclysmPos, 7.2f, 38f, 1.5f));
                    }
                    ShatterPillarsNear(cataclysmPos, 6.5f);
                    SmashNearbyProps(7.5f, transform.forward);
                    CheckRadialHitPlayer(cataclysmPos, 5.4f, 54f, 1.8f);
                }
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(1.05f);
        }

        private void TickSpinSweep(float dt, float p2Mul)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            // Physical Tell: Scrape Greataxe in a sparking sand arc right before the 360 whirlwind!
            if (u >= 0.05f && u <= 0.27f)
                EmitAxeGroundDragSparks(dt);

            if (u >= 0.22f && u <= 0.58f)
                MoveInsideArena(transform.forward * (3.8f * dt), avoidPillars: false);

            _desiredAnimBaseSpeed = (u < 0.26f ? 1.42f : (u <= 0.54f ? 2.15f : 1.55f)) * p2Mul;

            if (!_whooshPlayed && u >= 0.28f)
            {
                _whooshPlayed = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwingAt(transform.position + Vector3.up * 1.5f);
            }

            if (axeSlashTrail != null)
                axeSlashTrail.SetEmitting(u >= 0.28f && u <= 0.54f, fieryEmber: true);

            if (!_hit1Done && u >= 0.29f && u <= 0.54f)
            {
                ShatterPillarsNear(transform.position, 4.2f);
                SmashNearbyProps(4.6f, transform.forward);
                if (targetPlayer != null && !targetPlayer.IsDead && targetPlayer.IsJumpEvadingLowAttack)
                {
                    Vector3 toP = targetPlayer.transform.position - transform.position;
                    toP.y = 0f;
                    if (toP.magnitude <= 6.2f)
                        targetPlayer.NotifyJumpEvadeSuccess(transform.position);
                }
                else if (CheckTrue3DBladeHitPlayer(axeHitbox, config != null ? config.spinSweepDamage : 30f, 1.35f))
                {
                    _hit1Done = true;
                    if (CombatFeelDirector.Instance != null)
                        CombatFeelDirector.Instance.SpawnEmberBurst(transform.position + Vector3.up * 1.2f, 24);
                }
            }

            if (_stateTimer >= _stateDuration)
                FinishAttackToChase(0.75f);
        }

        private void TickPoiseKneel(float dt)
        {
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
            _desiredAnimBaseSpeed = 1f;
            _stateTimer += dt;
            float dur = config != null ? config.kneelDuration : 3.6f;
            if (_stateTimer >= dur)
            {
                _poiseDamage = 0f;
                FinishAttackToChase(0.45f, startStalk: false);
            }
        }

        private void FinishAttackToChase(float cooldown, bool startStalk = true)
        {
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
            Vector3 p = transform.position;
            p.y = 0f;
            MoveBossPosition(p);

            _state = MinotaurState.Chase;
            _stateTimer = 0f;
            _desiredAnimBaseSpeed = 1f;
            _attackCooldown = _isPhase2 ? cooldown * 0.78f : cooldown;

            // After finishing an attack combo, 65% chance to pace laterally around the Knight for 0.8..1.5s!
            if (startStalk && Random.value < 0.65f)
            {
                _stalkTimer = Random.Range(0.85f, 1.55f);
                _stalkDirectionSign = Random.value < 0.5f ? -1f : 1f;
            }
            else
            {
                _stalkTimer = 0f;
            }

            if (animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(StateWalk, 0.24f);
            }
        }

        private void HandlePillarCollapsed(Vector3 pillarPos, Vector3 fallDir)
        {
            if (IsDead || _state == MinotaurState.Dormant || _state == MinotaurState.CutsceneScripted) return;
            Vector3 toBoss = transform.position - pillarPos;
            toBoss.y = 0f;
            float dist = toBoss.magnitude;
            bool inFallCone = dist <= 9.6f && dist > 0.1f && Vector3.Dot(toBoss.normalized, fallDir) > 0.25f;
            if (dist <= 5.2f || inFallCone)
            {
                _hp = Mathf.Max(0f, _hp - 150f);
                _bossHitFlash = 1.0f;
                _bossHitFlashColor = new Color(5.2f, 3.8f, 1.4f, 1f);
                ApplyHitFlashMpb(_bossHitFlash);
                _flinchVelocity = 290f;
                _staggerSkidVel = (toBoss.sqrMagnitude > 0.05f ? toBoss.normalized : fallDir) * 5.2f;

                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.SpawnHitSparks(transform.position + Vector3.up * 2.4f, 34, spawnBlood: true, directionalSpray: fallDir);
                    CombatFeelDirector.Instance.SpawnWorldPopup(transform.position + Vector3.up * 3.8f, "PILLAR CRUSH!  150", new Color(1.0f, 0.88f, 0.35f), 1.38f);
                }

                if (_hp <= 0.01f)
                {
                    EnterDeath();
                    return;
                }

                AddPoiseDamage(55f);
                if (_state != MinotaurState.PoiseKneel)
                    EnterWallStun();
            }
        }

        private void HandleVolatileOilExplosion(Vector3 center, float blastRadius)
        {
            if (IsDead || _state == MinotaurState.Dormant || _state == MinotaurState.CutsceneScripted) return;
            Vector3 toBoss = transform.position - center;
            toBoss.y = 0f;
            if (toBoss.magnitude <= blastRadius + 0.9f)
            {
                _hp = Mathf.Max(0f, _hp - 95f);
                _bossHitFlash = 1.0f;
                _bossHitFlashColor = new Color(5.4f, 1.6f, 0.25f, 1f);
                ApplyHitFlashMpb(_bossHitFlash);
                _flinchVelocity = 260f;
                _staggerSkidVel = (toBoss.sqrMagnitude > 0.05f ? toBoss.normalized : -transform.forward) * 4.8f;

                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnWorldPopup(transform.position + Vector3.up * 3.5f, "OIL BLAST!  95", new Color(1.0f, 0.45f, 0.16f), 1.28f);

                if (_hp <= 0.01f)
                {
                    EnterDeath();
                    return;
                }

                AddPoiseDamage(38f);
                if (_state != MinotaurState.PoiseKneel && _state != MinotaurState.Phase2Transition)
                    EnterHeavyFlinch();
            }
        }

        public void ReceiveWeaponClash(float poiseDamage, Vector3 clashPoint)
        {
            if (IsDead) return;
            _bossHitFlash = 1.0f;
            _bossHitFlashColor = new Color(5.2f, 4.1f, 1.35f, 1f);
            ApplyHitFlashMpb(_bossHitFlash);
            _flinchVelocity = 270f;
            _flinchLocalAxis = Vector3.right;
            _microShakeTimer = 0.12f;
            _microShakeAmp = 0.045f;
            _staggerSkidVel = -transform.forward * 5.2f;

            AddPoiseDamage(poiseDamage);
            if (_state != MinotaurState.PoiseKneel && _state != MinotaurState.Dead)
            {
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                _state = MinotaurState.DeflectRecoil;
                _stateTimer = 0f;
                _stateDuration = 0.62f;
                _desiredAnimBaseSpeed = 1.15f;
                if (animator != null)
                    animator.CrossFadeInFixedTime(StateWallStun, 0.10f);
            }
        }

        public void ReceiveDamage(float hpDamage, float poiseDamage, Vector3 hitWorldPos, Vector3 cutDir, bool heavyHit, HurtboxZone hitZone = HurtboxZone.Torso, bool isCounterHit = false, float bleedBuildUp = 0f)
        {
            if (IsDead || _state == MinotaurState.Dormant) return;

            float mult = _state == MinotaurState.WallStunned ? 1.25f : 1.0f;
            float dealtHp = hpDamage * mult;
            _hp = Mathf.Max(0f, _hp - dealtHp);

            _consecutiveHitsTaken++;
            _lastPlayerHitTime = Time.time;

            bool isWeakSpot = hitZone == HurtboxZone.HeadWeakSpot;
            _bossHitFlash = 1.0f;
            _bossHitFlashColor = isWeakSpot
                ? new Color(3.2f, 2.35f, 0.85f, 1f)
                : (heavyHit ? new Color(2.6f, 1.45f, 0.55f, 1f) : new Color(2.1f, 1.35f, 0.65f, 1f));
            ApplyHitFlashMpb(_bossHitFlash);

            _flinchVelocity = (heavyHit || isWeakSpot) ? 265f : 175f;
            Vector3 localCut = transform.InverseTransformDirection(cutDir.sqrMagnitude > 0.01f ? cutDir.normalized : Vector3.forward);
            _flinchLocalAxis = new Vector3(1f, 0f, Mathf.Clamp(-localCut.x, -0.75f, 0.75f)).normalized;

            _microShakeTimer = 0.11f;
            _microShakeAmp = (heavyHit || isWeakSpot) ? 0.045f : 0.028f;

            if (heavyHit || isWeakSpot)
            {
                Vector3 pushDir = targetPlayer != null ? (transform.position - targetPlayer.transform.position) : -transform.forward;
                pushDir.y = 0f;
                _staggerSkidVel = (pushDir.sqrMagnitude > 0.05f ? pushDir.normalized : -transform.forward) * (isWeakSpot ? 4.8f : 3.8f);
            }

            if (AudioDirector.Instance != null)
            {
                if (heavyHit || isWeakSpot) AudioDirector.Instance.PlayHeavySlamAt(hitWorldPos);
                else AudioDirector.Instance.PlayHitAt(hitWorldPos);
            }

            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.TriggerHitstop((heavyHit || isWeakSpot) ? 0.088f : 0.056f, 0.03f);
                CombatFeelDirector.Instance.ShakeCamera((heavyHit || isWeakSpot) ? 0.50f : 0.25f);
                CombatFeelDirector.Instance.TriggerRumble((heavyHit || isWeakSpot) ? 0.60f : 0.30f, (heavyHit || isWeakSpot) ? 0.48f : 0.24f, 0.14f);
                CombatFeelDirector.Instance.SpawnHitSparks(hitWorldPos, (heavyHit || isWeakSpot) ? 30 : 18, spawnBlood: true, directionalSpray: cutDir);
                if (isWeakSpot)
                    CombatFeelDirector.Instance.SpawnDeflectSparks(hitWorldPos, 22, cutDir);

                int dmgNum = Mathf.Max(1, Mathf.RoundToInt(dealtHp));
                if (isWeakSpot)
                    CombatFeelDirector.Instance.SpawnWorldPopup(hitWorldPos + Vector3.up * 0.35f, $"{dmgNum}  WEAK SPOT!", new Color(1.0f, 0.88f, 0.32f), 1.30f);
                else if (isCounterHit)
                    CombatFeelDirector.Instance.SpawnWorldPopup(hitWorldPos + Vector3.up * 0.30f, $"{dmgNum}  COUNTER!", new Color(1.0f, 0.78f, 0.34f), 1.18f);
                else if (hitZone == HurtboxZone.LegsAnkles)
                    CombatFeelDirector.Instance.SpawnWorldPopup(hitWorldPos + Vector3.up * 0.25f, $"{dmgNum}  +POISE", new Color(0.98f, 0.82f, 0.48f), 1.04f);
                else
                    CombatFeelDirector.Instance.SpawnWorldPopup(hitWorldPos + Vector3.up * 0.25f, dmgNum.ToString(), heavyHit ? new Color(1.0f, 0.86f, 0.48f) : new Color(0.95f, 0.92f, 0.86f), heavyHit ? 1.14f : 0.95f);
            }

            if (_hp <= 0.01f)
            {
                EnterDeath();
                return;
            }

            AddPoiseDamage(poiseDamage);

            // Heavy Micro-Stagger when landing a Heavy/Weak-Spot blow during Chase or Early Windup!
            if ((heavyHit || isWeakSpot) && _state != MinotaurState.PoiseKneel && _state != MinotaurState.Phase2Transition && _state != MinotaurState.BloodflameMeteor)
            {
                if (_state == MinotaurState.Chase || IsInAttackWindup)
                {
                    EnterHeavyFlinch();
                    if (CombatFeelDirector.Instance != null && !isWeakSpot)
                        CombatFeelDirector.Instance.SpawnWorldPopup(transform.position + Vector3.up * 3.4f, "STAGGERED!", new Color(1.0f, 0.76f, 0.35f), 1.15f);
                }
            }

            if (bleedBuildUp > 0.01f && !IsDead)
                AddBleedBuildUp(bleedBuildUp, hitWorldPos, cutDir);
        }

        public void AddBleedBuildUp(float amount, Vector3 hitWorldPos, Vector3 cutDir)
        {
            if (IsDead || _state == MinotaurState.Dormant || amount <= 0.01f) return;

            _bleedBuildUp += amount;
            _lastBleedTime = Time.time;

            int idx = Mathf.Clamp(_bleedProcCount, 0, BleedThresholds.Length - 1);
            float threshold = BleedThresholds[idx];
            if (_bleedBuildUp < threshold) return;

            _bleedBuildUp = 0f;
            _bleedProcCount++;

            float burstDamage = _effectiveMaxHp * 0.11f;
            _hp = Mathf.Max(0f, _hp - burstDamage);

            Vector3 burstPos = hitWorldPos.sqrMagnitude > 0.01f
                ? hitWorldPos
                : (transform.position + Vector3.up * 2.4f);

            _bossHitFlash = 1.25f;
            _bossHitFlashColor = new Color(5.2f, 0.22f, 0.16f, 1f);
            ApplyHitFlashMpb(_bossHitFlash);

            _flinchVelocity = 310f;
            _flinchLocalAxis = Vector3.right;
            _microShakeTimer = 0.16f;
            _microShakeAmp = 0.058f;
            TriggerBossWeightSquat(1.25f);

            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayHemorrhageBurstAt(burstPos);
            }
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.TriggerHitstop(0.085f, 0.02f);
                CombatFeelDirector.Instance.ShakeCamera(0.72f);
                CombatFeelDirector.Instance.TriggerRumble(0.76f, 0.62f, 0.22f);
                Vector3 spray = cutDir.sqrMagnitude > 0.01f ? (cutDir.normalized + Vector3.up * 0.45f).normalized : Vector3.up;
                CombatFeelDirector.Instance.SpawnHitSparks(burstPos, 48, spawnBlood: true, directionalSpray: spray);
                for (int r = 0; r < 6; r++)
                {
                    float ang = r * (Mathf.PI * 2f / 6f);
                    Vector3 radDir = new Vector3(Mathf.Cos(ang), 0.38f, Mathf.Sin(ang)).normalized;
                    CombatFeelDirector.Instance.SpawnBladeShedSparks(burstPos, radDir, bloodflame: true, intensity: 1.45f);
                }
                CombatFeelDirector.Instance.SpawnWorldPopup(
                    burstPos + Vector3.up * 0.85f,
                    $"HEMORRHAGE!  -{Mathf.RoundToInt(burstDamage)}",
                    new Color(1.0f, 0.16f, 0.14f),
                    1.48f);
            }
            if (CombatVfxPool.Instance != null)
            {
                CombatVfxPool.Instance.SpawnShockwaveRing(burstPos, endRadius: 5.2f, duration: 0.34f, fieryInferno: true, heightScale: 1.25f);
                CombatVfxPool.Instance.SpawnShockwaveRing(burstPos, endRadius: 2.9f, duration: 0.22f, fieryInferno: true, heightScale: 0.70f);
                CombatVfxPool.Instance.SpawnClashLight(burstPos, new Color(1.0f, 0.06f, 0.08f), 11.0f, 7.5f, 0.20f);
            }

            if (_hp <= 0.01f)
            {
                EnterDeath();
                return;
            }

            AddPoiseDamage(24f);

            if (_state != MinotaurState.PoiseKneel
                && _state != MinotaurState.Phase2Transition
                && _state != MinotaurState.BloodflameMeteor
                && (_state == MinotaurState.Chase || IsInAttackWindup || _state == MinotaurState.Cleave1 || _state == MinotaurState.Cleave2))
            {
                EnterHeavyFlinch();
            }
        }

        public void ReceiveDeflectPostureDamage(float poiseDamage, bool interruptAttack = true)
        {
            if (IsDead) return;
            _flinchVelocity = 240f;
            _flinchLocalAxis = Vector3.right;
            _microShakeTimer = 0.11f;
            _microShakeAmp = 0.038f;

            AddPoiseDamage(poiseDamage);
            if (_state == MinotaurState.PoiseKneel || _state == MinotaurState.Dead)
                return;

            // Deflect Clash Recoil: interrupt regular Boss swings when Player nails a Timed Steel Deflect!
            bool interruptible = _state == MinotaurState.Cleave1
                                 || _state == MinotaurState.Cleave2
                                 || _state == MinotaurState.QuickSwipeFollowup
                                 || _state == MinotaurState.SpinSweep;
            if (interruptAttack && interruptible)
            {
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                _state = MinotaurState.DeflectRecoil;
                _stateTimer = 0f;
                _stateDuration = 0.56f;
                _desiredAnimBaseSpeed = 1.15f;
                if (animator != null)
                    animator.CrossFadeInFixedTime(StateWallStun, 0.10f);
            }
        }

        public void ReceiveRiposteStrike(float damage, Vector3 hitWorldPos, Vector3 cutDir)
        {
            if (IsDead) return;
            _hp = Mathf.Max(0f, _hp - damage);
            _poiseDamage = 0f;
            _flinchVelocity = 285f;
            _microShakeTimer = 0.14f;
            _microShakeAmp = 0.052f;

            _bossHitFlash = 1.0f;
            _bossHitFlashColor = new Color(5.8f, 4.4f, 1.4f, 1f);
            ApplyHitFlashMpb(_bossHitFlash);

            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(hitWorldPos);
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.TriggerHitstop(0.115f, 0.02f);
                CombatFeelDirector.Instance.ShakeCamera(0.88f);
                CombatFeelDirector.Instance.TriggerRumble(0.92f, 0.78f, 0.30f);
                CombatFeelDirector.Instance.SpawnHitSparks(hitWorldPos, 32, spawnBlood: true, directionalSpray: cutDir);
                CombatFeelDirector.Instance.SpawnDeflectSparks(hitWorldPos, 28, cutDir);
                CombatFeelDirector.Instance.SpawnWorldPopup(hitWorldPos + Vector3.up * 0.45f, $"CRITICAL  {Mathf.RoundToInt(damage)}!", new Color(1.0f, 0.86f, 0.28f), 1.42f);
            }

            if (_hp <= 0.01f)
            {
                EnterDeath();
                return;
            }

            FinishAttackToChase(0.75f, startStalk: false);
        }

        private void AddPoiseDamage(float amount)
        {
            if (amount <= 0.01f || _state == MinotaurState.PoiseKneel || _state == MinotaurState.Phase2Transition || _state == MinotaurState.IntroRoar)
                return;

            _poiseDamage += amount;
            _lastPoiseHitTime = Time.time;
            float maxP = config != null ? config.maxPoise : 100f;
            if (_poiseDamage >= maxP)
            {
                _poiseDamage = maxP;
                if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
                Vector3 groundPos = transform.position;
                groundPos.y = 0f;
                MoveBossPosition(groundPos);

                _state = MinotaurState.PoiseKneel;
                _stateTimer = 0f;
                _desiredAnimBaseSpeed = 1f;
                if (animator != null)
                {
                    animator.speed = 1f;
                    animator.CrossFadeInFixedTime(StatePoiseKneelName, 0.16f);
                }
                if (AudioDirector.Instance != null)
                    AudioDirector.Instance.PlayPoiseBreak();
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.62f);
                    CombatFeelDirector.Instance.TriggerRumble(0.70f, 0.60f, 0.25f);
                    CombatFeelDirector.Instance.SpawnDeflectSparks(transform.position + Vector3.up * 1.8f, 28, Vector3.up);
                    CombatFeelDirector.Instance.SpawnWorldPopup(transform.position + Vector3.up * 3.6f, "STANCE BROKEN!", new Color(1.0f, 0.88f, 0.30f), 1.40f);
                }
            }
        }

        private void EnterDeath()
        {
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.CancelHitstopImmediate();
            _hp = 0f;
            if (axeSlashTrail != null) axeSlashTrail.SetEmitting(false);
            Vector3 p = transform.position;
            p.y = 0f;
            MoveBossPosition(p);

            _state = MinotaurState.Dead;
            _stateTimer = 0f;
            _desiredAnimBaseSpeed = 1f;
            _axeDetached = false;
            _axePlanted = false;
            _axePlantElapsed = 0f;
            _axeCoolElapsed = 0f;
            _axeDeathStartEmberColor = _isPhase2
                ? new Color(1.0f, 0.08f, 0.05f) * 6.2f
                : new Color(0.22f, 0.03f, 0.02f);
            if (phase2AxeFlameParticles != null && phase2AxeFlameParticles.isPlaying)
                phase2AxeFlameParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (phase2MoltenDripParticles != null && phase2MoltenDripParticles.isPlaying)
                phase2MoltenDripParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            _dissolveProgress = 0f;
            _bossHitFlash = 0f;
            ApplyHitFlashMpb(0f);
            ApplyPhase2Visuals(false);

            if (animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(StateDeath, 0.16f);
            }
            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlayRoar();
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.TriggerKillSlowMo(0.88f, 0.22f);
                CombatFeelDirector.Instance.ShakeCamera(0.82f);
                CombatFeelDirector.Instance.TriggerRumble(0.95f, 0.80f, 0.45f);
                CombatFeelDirector.Instance.SpawnEmberBurst(transform.position + Vector3.up * 1.5f, 45);
            }
        }

        private void ApplyHitFlashMpb(float flashAmount)
        {
            if (minotaurBodyRenderer == null || _mpb == null) return;
            minotaurBodyRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(HitFlashProp, flashAmount);
            _mpb.SetColor(HitFlashColorProp, _bossHitFlashColor);
            minotaurBodyRenderer.SetPropertyBlock(_mpb);
        }

        private void ApplyDissolve(float amount)
        {
            if (allDissolveRenderers == null || _mpb == null) return;
            for (int i = 0; i < allDissolveRenderers.Length; i++)
            {
                Renderer r = allDissolveRenderers[i];
                // Keep Asterion's colossal greataxe solid and planted in the sand as a post-victory monument!
                if (r == null || r == greataxeRenderer) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(DissolveAmountProp, amount);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void CacheGreataxeBaseLocalPose()
        {
            if (_greataxeBasePoseCached || greataxeModelTransform == null) return;
            _greataxeBaseLocalPos = greataxeModelTransform.localPosition;
            _greataxeBaseLocalRot = greataxeModelTransform.localRotation;
            _greataxeBaseLocalScale = greataxeModelTransform.localScale;
            _greataxeBasePoseCached = true;
        }

        private void RestoreGreataxeToHandImmediate()
        {
            CacheGreataxeBaseLocalPose();
            _axeDetached = false;
            _axePlanted = false;
            _axePlantElapsed = 0f;
            _axeCoolElapsed = 0f;
            if (plantedAxeCollider != null)
                plantedAxeCollider.enabled = false;
            if (plantedAxeSmokeParticles != null)
                plantedAxeSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (greataxeModelTransform != null && greataxeHandSocket != null)
            {
                greataxeModelTransform.SetParent(greataxeHandSocket, false);
                greataxeModelTransform.localPosition = _greataxeBaseLocalPos;
                greataxeModelTransform.localRotation = _greataxeBaseLocalRot;
                greataxeModelTransform.localScale = _greataxeBaseLocalScale;
            }
        }

        public void ComputePlantedAxeMonumentPose(out Vector3 targetPos, out Quaternion targetRot, out Vector3 groundImpactPt)
        {
            // Compute exact blade-down heroic planted pose (~18 deg lean) directly from the greataxe mesh shaft & head bounds
            Transform axeTr = greataxeModelTransform != null ? greataxeModelTransform : (greataxeRenderer != null ? greataxeRenderer.transform : null);
            if (axeTr == null)
            {
                targetPos = transform.position + transform.right * 1.4f;
                targetRot = Quaternion.identity;
                groundImpactPt = new Vector3(targetPos.x, 0.04f, targetPos.z);
                return;
            }

            Vector3 curPos = axeTr.position;
            Quaternion curRot = axeTr.rotation;
            Vector3 curHeadDir;
            Vector3 tipLocal;
            MeshFilter axeMf = axeTr.GetComponentInChildren<MeshFilter>(true);
            if (axeMf != null && axeMf.sharedMesh != null)
            {
                Bounds mb = axeMf.sharedMesh.bounds;
                Vector3 localTipMesh;
                Vector3 localBaseMesh;
                if (mb.size.z >= mb.size.y && mb.size.z >= mb.size.x)
                {
                    bool negIsHead = Mathf.Abs(mb.min.z) >= Mathf.Abs(mb.max.z);
                    localTipMesh = new Vector3(0f, 0f, negIsHead ? mb.min.z : mb.max.z);
                    localBaseMesh = new Vector3(0f, 0f, negIsHead ? mb.max.z : mb.min.z);
                }
                else
                {
                    bool posIsHead = Mathf.Abs(mb.max.y) >= Mathf.Abs(mb.min.y);
                    localTipMesh = new Vector3(0f, posIsHead ? mb.max.y : mb.min.y, 0f);
                    localBaseMesh = new Vector3(0f, posIsHead ? mb.min.y : mb.max.y, 0f);
                }
                Vector3 worldTip = axeMf.transform.TransformPoint(localTipMesh);
                Vector3 worldBase = axeMf.transform.TransformPoint(localBaseMesh);
                curHeadDir = (worldTip - worldBase).normalized;
                tipLocal = axeTr.InverseTransformPoint(worldTip);
            }
            else
            {
                curHeadDir = (axeHitbox != null && axeHitbox.BladeBase != null && axeHitbox.BladeTip != null)
                    ? (axeHitbox.BladeTip.position - axeHitbox.BladeBase.position).normalized
                    : axeTr.up;
                tipLocal = axeTr.InverseTransformPoint(
                    axeHitbox != null && axeHitbox.BladeTip != null
                        ? axeHitbox.BladeTip.position
                        : (curPos + curHeadDir * 3.8f));
            }

            // Pick flat ground point near the falling axe, safely inside arena and >= 3.0m clear of Site of Grace (0, 0, 4.5)
            Vector3 groundPt = new Vector3(curPos.x, 0f, curPos.z);
            Vector2 horiz = new Vector2(groundPt.x, groundPt.z);
            if (horiz.magnitude > 24.5f)
            {
                horiz = horiz.normalized * 24.5f;
                groundPt = new Vector3(horiz.x, 0f, horiz.y);
            }
            Vector3 gracePos = new Vector3(0f, 0f, 4.5f);
            Vector3 fromGrace = groundPt - gracePos;
            fromGrace.y = 0f;
            if (fromGrace.magnitude < 3.1f)
            {
                Vector3 pushDir = fromGrace.sqrMagnitude > 0.01f ? fromGrace.normalized : new Vector3(0.85f, 0f, 0.52f).normalized;
                groundPt = gracePos + pushDir * 3.25f;
            }

            // Lean handle ~18 deg slightly outward/toward arena center so silhouette reads dramatically from any angle
            Vector3 leanDir = new Vector3(-groundPt.x, 0f, -groundPt.z + 2.5f);
            leanDir = leanDir.sqrMagnitude > 0.05f ? leanDir.normalized : Vector3.forward;
            Vector3 desiredHeadDown = (Vector3.down + leanDir * 0.32f).normalized;

            Quaternion alignHead = Quaternion.FromToRotation(curHeadDir, desiredHeadDown);
            targetRot = alignHead * curRot;

            // Embed axe blade tip 0.32m beneath y=0 sand so the colossal double blade sits firmly buried (zero floating!)
            Vector3 scaledTip = Vector3.Scale(tipLocal, axeTr.lossyScale);
            Vector3 worldTipOffset = targetRot * scaledTip;
            targetPos = new Vector3(groundPt.x - worldTipOffset.x, -0.32f - worldTipOffset.y, groundPt.z - worldTipOffset.z);
            groundImpactPt = new Vector3(groundPt.x, 0.04f, groundPt.z);
        }

        private void TickPlantedDeathAxe(float dt)
        {
            if (greataxeModelTransform == null) return;

            // 1. Detach from Asterion's falling hand at 0.34s into BossDeath
            if (!_axeDetached && _stateTimer >= 0.34f)
            {
                _axeDetached = true;
                _axePlantElapsed = 0f;
                ComputePlantedAxeMonumentPose(out _axePlantTargetPos, out _axePlantTargetRot, out _axePlantGroundPt);
                greataxeModelTransform.SetParent(null, true);
                _axeDetachStartPos = greataxeModelTransform.position;
                _axeDetachStartRot = greataxeModelTransform.rotation;
            }

            // 2. Heavy 0.28s downward plunge until the giant iron blade drives into the Colosseum sand
            if (_axeDetached && !_axePlanted)
            {
                _axePlantElapsed += dt;
                float u = Mathf.Clamp01(_axePlantElapsed / 0.28f);
                float accel = u * u;
                greataxeModelTransform.SetPositionAndRotation(
                    Vector3.Lerp(_axeDetachStartPos, _axePlantTargetPos, accel),
                    Quaternion.Slerp(_axeDetachStartRot, _axePlantTargetRot, accel));

                if (u >= 1f)
                {
                    _axePlanted = true;
                    Vector3 impactPt = _axePlantGroundPt;
                    if (plantedAxeCollider != null)
                    {
                        plantedAxeCollider.transform.position = new Vector3(impactPt.x, 1.05f, impactPt.z);
                        plantedAxeCollider.enabled = true;
                    }
                    if (plantedAxeSmokeParticles != null)
                    {
                        plantedAxeSmokeParticles.transform.position = new Vector3(impactPt.x, 0.35f, impactPt.z);
                        plantedAxeSmokeParticles.Play();
                    }
                    if (AudioDirector.Instance != null)
                    {
                        AudioDirector.Instance.PlayHeavySlamAt(impactPt);
                        AudioDirector.Instance.PlayDeflect();
                    }
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(0.36f);
                        CombatFeelDirector.Instance.SpawnGroundDust(impactPt, 24, leaveCrater: true, craterSize: 2.3f, fieryMagma: false);
                        CombatFeelDirector.Instance.SpawnDeflectSparks(impactPt + Vector3.up * 0.25f, 16, Vector3.up);
                    }
                }
            }

            // 3. Gently cool axe rune embers down to dying cinder & fade Phase 2 axe light over 3.5s
            if (_axeCoolElapsed < 3.5f)
            {
                _axeCoolElapsed = Mathf.Min(3.5f, _axeCoolElapsed + dt);
                float coolT = Mathf.Clamp01(_axeCoolElapsed / 3.5f);
                if (greataxeRenderer != null && _mpb != null && axeEmberMaterialIndex >= 0 && axeEmberMaterialIndex < greataxeRenderer.sharedMaterials.Length)
                {
                    greataxeRenderer.GetPropertyBlock(_mpb, axeEmberMaterialIndex);
                    Color dyingCinder = Color.Lerp(_axeDeathStartEmberColor, new Color(0.14f, 0.018f, 0.014f), coolT);
                    _mpb.SetColor(EmissionColorProp, dyingCinder);
                    greataxeRenderer.SetPropertyBlock(_mpb, axeEmberMaterialIndex);
                }
                if (phase2AxePointLight != null && phase2AxePointLight.enabled)
                {
                    phase2AxePointLight.intensity = Mathf.Lerp(5.8f, 0f, coolT);
                    if (coolT >= 0.99f) phase2AxePointLight.enabled = false;
                }
            }
        }

        private void ApplyPhase2Visuals(bool phase2Active)
        {
            if (minotaurBodyRenderer != null && _mpb != null)
            {
                minotaurBodyRenderer.GetPropertyBlock(_mpb);
                Color bodyEmis = phase2Active ? new Color(1.0f, 0.34f, 0.08f) * 3.8f : new Color(0.95f, 0.26f, 0.06f) * 1.25f;
                _mpb.SetColor(EmissionColorProp, bodyEmis);
                minotaurBodyRenderer.SetPropertyBlock(_mpb);
            }

            if (greataxeRenderer != null && _mpb != null && axeEmberMaterialIndex >= 0 && axeEmberMaterialIndex < greataxeRenderer.sharedMaterials.Length)
            {
                greataxeRenderer.GetPropertyBlock(_mpb, axeEmberMaterialIndex);
                Color ember = phase2Active
                    ? new Color(1.0f, 0.08f, 0.05f) * 6.2f
                    : new Color(0.22f, 0.03f, 0.02f);
                _mpb.SetColor(EmissionColorProp, ember);
                greataxeRenderer.SetPropertyBlock(_mpb, axeEmberMaterialIndex);
            }

            ApplyBossAxeTrailMode(phase2Active);

            bool isPerf = GraphicsSettingsManager.Instance != null && GraphicsSettingsManager.Instance.IsPerformanceTier;
            if (phase2AxeFlameParticles != null)
            {
                var afe = phase2AxeFlameParticles.emission;
                afe.rateOverTime = isPerf ? 16f : 34f;
                if (phase2Active && !phase2AxeFlameParticles.isPlaying)
                    phase2AxeFlameParticles.Play();
                else if (!phase2Active && phase2AxeFlameParticles.isPlaying)
                    phase2AxeFlameParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (phase2MoltenDripParticles != null)
            {
                var mde = phase2MoltenDripParticles.emission;
                mde.rateOverTime = isPerf ? 6f : 18f;
                var mdCol = phase2MoltenDripParticles.collision;
                mdCol.enabled = !isPerf; // Skip per-particle 3D world raycasts on 60FPS Performance
                if (phase2Active && !phase2MoltenDripParticles.isPlaying)
                    phase2MoltenDripParticles.Play();
                else if (!phase2Active && phase2MoltenDripParticles.isPlaying)
                    phase2MoltenDripParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (arenaAshParticles != null)
            {
                var am = arenaAshParticles.main;
                am.maxParticles = isPerf ? 48 : 180;
                var ae = arenaAshParticles.emission;
                ae.rateOverTime = isPerf ? 10f : 30f;
                if (phase2Active && !arenaAshParticles.isPlaying)
                    arenaAshParticles.Play();
                else if (!phase2Active && arenaAshParticles.isPlaying)
                    arenaAshParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            // One cheap arterial Bloodflame point light on Asterion's burning greataxe in Phase 2
            if (phase2AxePointLight != null)
            {
                phase2AxePointLight.enabled = phase2Active;
                phase2AxePointLight.color = new Color(1.0f, 0.14f, 0.08f);
                phase2AxePointLight.intensity = phase2Active ? 5.8f : 0f;
            }

            // Subtle rising heat-shimmer aura around Asterion in Phase 2 (Balanced & Ultra tiers only)
            if (phase2HeatShimmerVisual != null)
            {
                bool allowShimmer = phase2Active && (GraphicsSettingsManager.Instance == null || GraphicsSettingsManager.Instance.IsBalancedOrUltra);
                phase2HeatShimmerVisual.SetActive(allowShimmer);
            }

            SetArenaBraziersPhase2(phase2Active);
        }

        private void ApplyBossAxeTrailMode(bool bloodflamePhase2)
        {
            if (axeSlashTrail == null) return;
            if (bloodflamePhase2)
            {
                axeSlashTrail.ConfigureAnchors(
                    axeSlashTrail.BladeBase,
                    axeSlashTrail.BladeTip,
                    new Color(2.45f, 0.035f, 0.045f, 0.98f),
                    new Color(4.10f, 0.060f, 0.050f, 1.00f));
                axeSlashTrail.ConfigureStyle(
                    bloodflameStyle: true,
                    darkCore: new Color(0.015f, 0.001f, 0.003f, 1.0f),
                    edgeNormal: new Color(5.80f, 0.080f, 0.055f, 1.0f),
                    edgeBoosted: new Color(8.00f, 0.115f, 0.068f, 1.0f),
                    dynamicTipExt: 0.34f);
            }
            else
            {
                axeSlashTrail.ConfigureAnchors(
                    axeSlashTrail.BladeBase,
                    axeSlashTrail.BladeTip,
                    new Color(1.38f, 1.28f, 1.12f, 0.88f),
                    new Color(2.10f, 1.85f, 1.48f, 0.95f));
                axeSlashTrail.ConfigureStyle(
                    bloodflameStyle: false,
                    darkCore: new Color(0.14f, 0.13f, 0.11f, 1.0f),
                    edgeNormal: new Color(2.75f, 2.58f, 2.28f, 1.0f),
                    edgeBoosted: new Color(3.60f, 3.25f, 2.70f, 1.0f),
                    dynamicTipExt: 0.22f);
            }
        }

        private void UpdateRiposteWeakSpotVisual()
        {
            if (riposteWeakSpotVisual == null) return;
            bool show = _state == MinotaurState.PoiseKneel && !IsDead;
            if (riposteWeakSpotVisual.activeSelf != show)
                riposteWeakSpotVisual.SetActive(show);
            if (!show) return;

            float pulse = 0.90f + 0.22f * (0.5f + 0.5f * Mathf.Sin(Time.time * 8.5f));
            riposteWeakSpotVisual.transform.localScale = Vector3.one * pulse;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - riposteWeakSpotVisual.transform.position;
                if (toCam.sqrMagnitude > 0.001f)
                    riposteWeakSpotVisual.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, Time.time * 42f);
            }
        }

        public void SetArenaBraziersPhase2(bool phase2Active)
        {
            if (arenaBraziers == null) return;
            for (int i = 0; i < arenaBraziers.Length; i++)
                if (arenaBraziers[i] != null) arenaBraziers[i].SetPhase2Inferno(phase2Active);
        }

        private void TurnTowardPlayer(float dt, float maxDegPerSec)
        {
            if (targetPlayer == null) return;
            Vector3 toP = targetPlayer.transform.position - transform.position;
            toP.y = 0f;
            if (toP.sqrMagnitude < 0.01f) return;
            Quaternion goal = Quaternion.LookRotation(toP.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, maxDegPerSec * dt);
        }

        private void MoveInsideArena(Vector3 worldDelta, bool avoidPillars)
        {
            Vector3 next = transform.position + worldDelta;
            next.y = 0f;

            ResolveBossArenaBoundsAndObstacles(ref next);

            if (avoidPillars && arenaPillars != null)
            {
                for (int i = 0; i < arenaPillars.Length; i++)
                {
                    DestructiblePillar pil = arenaPillars[i];
                    if (pil == null || pil.IsBroken) continue;
                    Vector3 diff = next - pil.transform.position;
                    diff.y = 0f;
                    float minR = 2.65f;
                    if (diff.sqrMagnitude < minR * minR && diff.sqrMagnitude > 0.0001f)
                    {
                        Vector3 pushed = pil.transform.position + diff.normalized * minR;
                        next.x = pushed.x;
                        next.z = pushed.z;
                    }
                }
            }

            // Solid body-to-body capsule separation from Gladiator Knight so Giant Boss never walks inside Player!
            if (targetPlayer != null && !targetPlayer.IsDead)
            {
                Vector3 toBoss = next - targetPlayer.transform.position;
                toBoss.y = 0f;
                float minSep = _state == MinotaurState.PoiseKneel ? 1.48f : 1.92f;
                if (toBoss.sqrMagnitude < minSep * minSep && toBoss.sqrMagnitude > 0.0001f)
                {
                    Vector3 sep = targetPlayer.transform.position + toBoss.normalized * minSep;
                    next.x = sep.x;
                    next.z = sep.z;
                }
            }

            ResolveBossArenaBoundsAndObstacles(ref next);
            MoveBossPosition(next);
        }

        private Rigidbody _bossRb;

        private void MoveBossPosition(Vector3 targetPos)
        {
            transform.position = targetPos;
            if (_bossRb != null)
            {
                _bossRb.MovePosition(targetPos);
                _bossRb.MoveRotation(transform.rotation);
            }
        }

        private bool ResolveBossArenaBoundsAndObstacles(ref Vector3 pos)
        {
            bool hit = false;
            _lastHitObstacle = null;
            // North Demon Throne front barrier (steps advance to Z=+17.6m)
            if (pos.z > 16.0f && Mathf.Abs(pos.x) < 15.8f)
            {
                pos.z = 16.0f;
                hit = true;
            }

            Vector2 flat = new Vector2(pos.x, pos.z);
            if (flat.magnitude > 25.2f)
            {
                flat = flat.normalized * 25.2f;
                pos.x = flat.x;
                pos.z = flat.y;
                hit = true;
            }

            if (_bossPhysicsCapsule != null && arenaObstacleColliders != null)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    Vector3 capPos = new Vector3(pos.x, 0f, pos.z);
                    bool pushedThisPass = false;
                    for (int i = 0; i < arenaObstacleColliders.Length; i++)
                    {
                        Collider obsCol = arenaObstacleColliders[i];
                        if (obsCol == null || !obsCol.enabled || !obsCol.gameObject.activeInHierarchy) continue;
                        if (Physics.ComputePenetration(
                            _bossPhysicsCapsule, capPos, Quaternion.identity,
                            obsCol, obsCol.transform.position, obsCol.transform.rotation,
                            out Vector3 dir, out float dist))
                        {
                            Vector2 flatDir = new Vector2(dir.x, dir.z);
                            if (flatDir.sqrMagnitude > 0.0001f)
                            {
                                flatDir.Normalize();
                                float pushDist = dist + 0.02f;
                                pos.x += flatDir.x * pushDist;
                                pos.z += flatDir.y * pushDist;
                                capPos = new Vector3(pos.x, 0f, pos.z);
                                pushedThisPass = true;
                                hit = true;
                                _lastHitObstacle = obsCol;
                            }
                        }
                    }
                    if (!pushedThisPass) break;
                }
            }

            return hit;
        }

        private void ShatterPillarsNear(Vector3 center, float radius)
        {
            if (arenaPillars == null) return;
            for (int i = 0; i < arenaPillars.Length; i++)
            {
                DestructiblePillar pil = arenaPillars[i];
                if (pil == null || pil.IsBroken) continue;
                Vector3 diff = pil.transform.position - center;
                diff.y = 0f;
                if (diff.magnitude <= radius)
                {
                    // Collapse along boss forward momentum (or toward boss if boss swung past!) so luring boss pays off
                    Vector3 fallDir = _state == MinotaurState.BullCharging && _chargeDir.sqrMagnitude > 0.01f
                        ? _chargeDir.normalized
                        : (transform.forward.sqrMagnitude > 0.01f ? transform.forward.normalized : diff.normalized);
                    pil.Shatter(fallDir);
                }
            }
        }

        // True 3D Swept Blade/Horn vs Player Multi-Capsule Hurtbox (ZERO fake 180-deg cone hits)
        private bool CheckTrue3DBladeHitPlayer(SweptBladeHitbox sweptBox, float damage, float knockbackPoise, bool unblockable = false)
        {
            if (targetPlayer == null || targetPlayer.IsDead || sweptBox == null) return false;

            if (!sweptBox.CheckSweptHurtbox(targetPlayer.CharacterAnimator, targetPlayer.transform.position, 1.82f, 0.46f, out Vector3 contactPt, out _))
                return false;

            return targetPlayer.ReceiveBossAttack(damage, transform.position, knockbackPoise, unblockable, contactPt);
        }

        private void CheckRadialHitPlayer(Vector3 center, float radius, float damage, float knockbackPoise, bool jumpableGroundWave = true)
        {
            if (targetPlayer == null || targetPlayer.IsDead) return;
            Vector3 diff = targetPlayer.transform.position - center;
            float dy = diff.y;
            diff.y = 0f;
            if (diff.magnitude <= radius)
            {
                if (jumpableGroundWave && (targetPlayer.IsJumpEvadingLowAttack || dy >= 0.52f))
                {
                    targetPlayer.NotifyJumpEvadeSuccess(center);
                    return;
                }
                targetPlayer.ReceiveBossAttack(damage, center, knockbackPoise, false, targetPlayer.transform.position + Vector3.up * 0.9f);
            }
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Colosseum.Core
{
    public class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }

        public event Action<string, string, float> OnSubtitleTriggered;

        [Header("Mixer (Optional)")]
        [SerializeField] private AudioMixer audioMixer;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;

        [Header("Orchestral Music Clips")]
        [SerializeField] private AudioClip bgmMenuWind;
        [SerializeField] private AudioClip bgmBossPhase1;
        [SerializeField] private AudioClip bgmBossPhase2;

        [Header("Demigod Boss Voice Lines (Elden Ring)")]
        [SerializeField] private AudioClip voBossIntro;
        [SerializeField] private AudioClip voBossPhase2;
        [SerializeField] private AudioClip voBossKneel;
        [SerializeField] private AudioClip voBossBurn;
        [SerializeField] private AudioClip voBossKillTaunt;
        [SerializeField] private AudioClip voBossDeath;

        [Header("Knight Effort & New Spectacle SFX")]
        [SerializeField] private AudioClip sfxKnightEffortHeavy;
        [SerializeField] private AudioClip sfxKnightHurt;
        [SerializeField] private AudioClip sfxKnightAshWar;
        [SerializeField] private AudioClip sfxFogGateEnter;
        [SerializeField] private AudioClip sfxEarthEruption;
        [SerializeField] private AudioClip sfxRedLightning;

        [Header("Core Combat SFX Clips")]
        [SerializeField] private AudioClip sfxSwordSwing;
        [SerializeField] private AudioClip sfxSwordHit;
        [SerializeField] private AudioClip sfxHeavySlam;
        [SerializeField] private AudioClip sfxDeflectClang;
        [SerializeField] private AudioClip sfxGuardBlock;
        [SerializeField] private AudioClip sfxGuardBreak;
        [SerializeField] private AudioClip sfxDodgeRoll;
        [SerializeField] private AudioClip sfxFootstepPlateSand;
        [SerializeField] private AudioClip sfxVialDrink;
        [SerializeField] private AudioClip sfxVialEmpty;
        [SerializeField] private AudioClip sfxBossRoar;
        [SerializeField] private AudioClip sfxBossStomp;
        [SerializeField] private AudioClip sfxHornWarning;
        [SerializeField] private AudioClip sfxPillarShatter;
        [SerializeField] private AudioClip sfxPotBreak;
        [SerializeField] private AudioClip sfxPoiseBreak;
        [SerializeField] private AudioClip sfxHeartbeatLow;
        [SerializeField] private AudioClip sfxVictorySting;
        [SerializeField] private AudioClip sfxDeathSting;
        [SerializeField] private AudioClip sfxUiClick;

        private AudioSource _musicDeckA;
        private AudioSource _musicDeckB;
        private AudioLowPassFilter _lpfDeckA;
        private AudioLowPassFilter _lpfDeckB;
        private bool _activeIsDeckA = true;
        private float _crossfadeBlend = 1f;
        private float _crossfadeSpeed = 0.68f;

        private AudioSource _voiceSource;
        private AudioSource _sfxSource2D;
        private AudioSource _windAmbienceSource;
        private AudioClip _proceduralWindGustClip;
        private AudioClip _proceduralStoneStepClip;
        private AudioClip _proceduralGateRumbleClip;
        private AudioClip _proceduralKatanaDrawClip;
        private AudioClip _proceduralKatanaSheatheClip;
        private AudioClip _proceduralKatanaSlideInClip;
        private AudioClip _proceduralKatanaSlideOutClip;
        private AudioClip _proceduralKatanaTsubaClickClip;
        private AudioClip _proceduralChiburiFlickClip;
        private AudioClip _proceduralArmorStepClip;
        private AudioClip _proceduralArmorClankClip;
        private AudioClip _proceduralStoneGrazeClip;
        private AudioClip _proceduralVialCrushClip;
        private AudioClip _proceduralFireCrackleLoop;
        private AudioClip _proceduralCrowCawClip;
        private AudioClip _proceduralHemorrhageClip;
        private AudioClip _proceduralGraceHumLoop;
        private AudioClip _proceduralGraceRestClip;
        private AudioClip _proceduralJumpLandClip;
        private AudioClip _proceduralUiHoverClip;
        private AudioClip _proceduralBladeIgniteClip;
        private AudioClip _proceduralBladeFlameHumClip;
        private float _lastUiHoverTime;
        private float _windAmbienceLevel;
        private AudioSource[] _spatialPool;
        private int _spatialCursor;

        private float _musicVolume = 0.78f;
        private float _sfxVolume = 0.88f;
        private float _duckFactor = 1f;
        private float _voiceDuckTimer;
        private bool _isPausedFilter;

        public float MusicVolume => _musicVolume;
        public float SfxVolume => _sfxVolume;
        public AudioClip FireCrackleLoopClip => _proceduralFireCrackleLoop;
        public AudioClip GraceHumLoopClip => _proceduralGraceHumLoop;
        public AudioClip BladeFlameHumLoopClip => _proceduralBladeFlameHumClip;
        public bool IsPausedAudio => _isPausedFilter;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Dedicated child GameObjects per AudioSource so FMOD DSP filters never collide!
            _musicDeckA = CreateMusicDeck("MusicDeck_A", out _lpfDeckA);
            _musicDeckB = CreateMusicDeck("MusicDeck_B", out _lpfDeckB);

            GameObject voGo = new GameObject("VoiceLineDeck");
            voGo.transform.SetParent(transform, false);
            _voiceSource = voGo.AddComponent<AudioSource>();
            _voiceSource.playOnAwake = false;
            _voiceSource.loop = false;
            _voiceSource.spatialBlend = 0f;
            _voiceSource.priority = 16;

            GameObject sfx2dGo = new GameObject("SfxDeck2D");
            sfx2dGo.transform.SetParent(transform, false);
            _sfxSource2D = sfx2dGo.AddComponent<AudioSource>();
            _sfxSource2D.playOnAwake = false;
            _sfxSource2D.loop = false;
            _sfxSource2D.spatialBlend = 0f;
            if (sfxGroup != null) _sfxSource2D.outputAudioMixerGroup = sfxGroup;

            GameObject windGo = new GameObject("WindAmbienceDeck");
            windGo.transform.SetParent(transform, false);
            _windAmbienceSource = windGo.AddComponent<AudioSource>();
            _windAmbienceSource.playOnAwake = false;
            _windAmbienceSource.loop = true;
            _windAmbienceSource.spatialBlend = 0f;
            _windAmbienceSource.clip = bgmMenuWind;
            if (sfxGroup != null) _windAmbienceSource.outputAudioMixerGroup = sfxGroup;
            _proceduralWindGustClip = CreateProceduralWindGustClip();
            _proceduralStoneStepClip = CreateProceduralStoneFootstepClip();
            _proceduralGateRumbleClip = CreateProceduralGateRumbleClip();
            _proceduralKatanaDrawClip = CreateProceduralKatanaDrawClip();
            _proceduralKatanaSheatheClip = CreateProceduralKatanaSheatheClip();
            _proceduralKatanaSlideOutClip = CreateProceduralKatanaSlideClip(isDraw: true);
            _proceduralKatanaSlideInClip = CreateProceduralKatanaSlideClip(isDraw: false);
            _proceduralKatanaTsubaClickClip = CreateProceduralKatanaTsubaClickClip();
            _proceduralChiburiFlickClip = CreateProceduralChiburiFlickClip();
            _proceduralArmorStepClip = CreateProceduralArmorStepClip();
            _proceduralArmorClankClip = CreateProceduralArmorClankClip();
            _proceduralStoneGrazeClip = CreateProceduralStoneWallGrazeClip();
            _proceduralVialCrushClip = CreateProceduralVialCrushClip();
            _proceduralFireCrackleLoop = CreateProceduralFireCrackleLoopClip();
            _proceduralCrowCawClip = CreateProceduralCrowCawClip();
            _proceduralHemorrhageClip = CreateProceduralHemorrhageClip();
            _proceduralGraceHumLoop = CreateProceduralGraceHumLoopClip();
            _proceduralGraceRestClip = CreateProceduralGraceRestClip();
            _proceduralJumpLandClip = CreateProceduralJumpLandClip();
            _proceduralUiHoverClip = CreateProceduralUiHoverClip();
            _proceduralBladeIgniteClip = CreateProceduralBladeIgniteClip();
            _proceduralBladeFlameHumClip = CreateProceduralBladeFlameHumLoopClip();

            _spatialPool = new AudioSource[10];
            for (int i = 0; i < _spatialPool.Length; i++)
            {
                GameObject emitter = new GameObject($"SpatialSfx_{i:00}");
                emitter.transform.SetParent(transform, false);
                AudioSource src = emitter.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0.78f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 4.5f;
                src.maxDistance = 58f;
                src.dopplerLevel = 0f;
                if (sfxGroup != null) src.outputAudioMixerGroup = sfxGroup;
                _spatialPool[i] = src;
            }

            _musicVolume = PlayerPrefs.GetFloat("Colosseum_MusicVol", 0.78f);
            _sfxVolume = PlayerPrefs.GetFloat("Colosseum_SfxVol", 0.88f);
            ApplyVolumes();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            AudioClip[] proceduralClips =
            {
                _proceduralWindGustClip, _proceduralStoneStepClip, _proceduralGateRumbleClip,
                _proceduralKatanaDrawClip, _proceduralKatanaSheatheClip, _proceduralKatanaSlideOutClip,
                _proceduralKatanaSlideInClip, _proceduralKatanaTsubaClickClip, _proceduralChiburiFlickClip, _proceduralArmorStepClip,
                _proceduralArmorClankClip, _proceduralStoneGrazeClip, _proceduralVialCrushClip, _proceduralFireCrackleLoop,
                _proceduralCrowCawClip, _proceduralHemorrhageClip, _proceduralGraceHumLoop,
                _proceduralGraceRestClip, _proceduralJumpLandClip, _proceduralUiHoverClip,
                _proceduralBladeIgniteClip, _proceduralBladeFlameHumClip
            };
            for (int i = 0; i < proceduralClips.Length; i++)
                if (proceduralClips[i] != null) Destroy(proceduralClips[i]);
        }

        private AudioSource CreateMusicDeck(string childName, out AudioLowPassFilter lpf)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = 0f;
            if (musicGroup != null) s.outputAudioMixerGroup = musicGroup;

            lpf = go.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency = 22000f;
            lpf.lowpassResonanceQ = 1.0f;
            return s;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_voiceDuckTimer > 0f)
            {
                _voiceDuckTimer -= dt;
                ApplyVolumes();
            }
            else if (_crossfadeBlend < 1f)
            {
                _crossfadeBlend = Mathf.MoveTowards(_crossfadeBlend, 1f, _crossfadeSpeed * dt);
                ApplyVolumes();
                AudioSource inactive = _activeIsDeckA ? _musicDeckB : _musicDeckA;
                if (_crossfadeBlend >= 0.999f && inactive != null && inactive.isPlaying)
                    inactive.Stop();
            }

            float targetCutoff = _isPausedFilter ? 720f : 22000f;
            float lerpT = 1f - Mathf.Exp(-10f * dt);
            if (_lpfDeckA != null) _lpfDeckA.cutoffFrequency = Mathf.Lerp(_lpfDeckA.cutoffFrequency, targetCutoff, lerpT);
            if (_lpfDeckB != null) _lpfDeckB.cutoffFrequency = Mathf.Lerp(_lpfDeckB.cutoffFrequency, targetCutoff, lerpT);
        }

        public void SetMusicVolume(float normalized)
        {
            _musicVolume = Mathf.Clamp01(normalized);
            PlayerPrefs.SetFloat("Colosseum_MusicVol", _musicVolume);
            ApplyVolumes();
        }

        public void SetSfxVolume(float normalized)
        {
            _sfxVolume = Mathf.Clamp01(normalized);
            PlayerPrefs.SetFloat("Colosseum_SfxVol", _sfxVolume);
            ApplyVolumes();
        }

        public void SetPausedDuck(bool paused)
        {
            _isPausedFilter = paused;
            _duckFactor = paused ? 0.50f : 1f;
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            float voDuck = _voiceDuckTimer > 0f ? 0.54f : 1.0f;
            float baseMusic = _musicVolume * 0.72f * _duckFactor * voDuck;
            AudioSource active = _activeIsDeckA ? _musicDeckA : _musicDeckB;
            AudioSource inactive = _activeIsDeckA ? _musicDeckB : _musicDeckA;

            if (active != null) active.volume = baseMusic * _crossfadeBlend;
            if (inactive != null) inactive.volume = baseMusic * (1f - _crossfadeBlend);
            if (_sfxSource2D != null) _sfxSource2D.volume = _sfxVolume;
            if (_windAmbienceSource != null) _windAmbienceSource.volume = _windAmbienceLevel * _sfxVolume * 0.65f * _duckFactor;
            if (_voiceSource != null) _voiceSource.volume = Mathf.Clamp01(_sfxVolume * 1.12f);

            if (audioMixer != null)
            {
                float mDb = _musicVolume > 0.001f ? Mathf.Log10(_musicVolume) * 20f : -80f;
                float sDb = _sfxVolume > 0.001f ? Mathf.Log10(_sfxVolume) * 20f : -80f;
                audioMixer.SetFloat("MusicVol", mDb);
                audioMixer.SetFloat("SFXVol", sDb);
            }
        }

        public void PlayMenuAmbience() => CrossfadeToMusic(bgmMenuWind);
        public void PlayBossPhase1() => CrossfadeToMusic(bgmBossPhase1);
        public void PlayBossPhase2() => CrossfadeToMusic(bgmBossPhase2);

        public void StopMusic()
        {
            if (_musicDeckA != null) _musicDeckA.Stop();
            if (_musicDeckB != null) _musicDeckB.Stop();
        }

        public void StopVoiceLine()
        {
            if (_voiceSource != null && _voiceSource.isPlaying)
                _voiceSource.Stop();
            _voiceDuckTimer = 0f;
            ApplyVolumes();
            OnSubtitleTriggered?.Invoke("", "", 0f);
        }

        private void PlayVoiceWithSubtitle(AudioClip clip, string speaker, string subtitleText)
        {
            if (!isActiveAndEnabled) return;
            float dur = clip != null ? Mathf.Max(2.2f, clip.length) : 4.0f;
            if (clip != null && _voiceSource != null && _voiceSource.isActiveAndEnabled)
            {
                _voiceSource.Stop();
                _voiceSource.clip = clip;
                _voiceSource.volume = Mathf.Clamp01(_sfxVolume * 1.12f);
                _voiceSource.Play();
                _voiceDuckTimer = dur + 0.25f;
                ApplyVolumes();
            }
            OnSubtitleTriggered?.Invoke(speaker, subtitleText, dur + 0.45f);
        }

        // 5 voiced elden ring demigod moments
        public void PlayVoiceBossIntro()
        {
            PlayVoiceWithSubtitle(
                voBossIntro,
                "ASTERION",
                "\"Another Tarnished warrior steps through the golden mist... Kneel before this throne of ash, or be cloven into dust!\"");
        }

        public void PlayVoiceBossPhase2()
        {
            PlayVoiceWithSubtitle(
                voBossPhase2,
                "ASTERION, LORD OF BLOODFLAME",
                "\"O Cursed Bloodflame, slumbering beneath these stones... Sear my flesh, and burn this Colosseum to cinder!\"");
        }

        public void PlayVoiceBossKneel()
        {
            PlayVoiceWithSubtitle(
                voBossKneel,
                "ASTERION",
                "\"Kneel! Beneath the iron!\"");
        }

        public void PlayVoiceBossBurn()
        {
            PlayVoiceWithSubtitle(
                voBossBurn,
                "ASTERION, LORD OF BLOODFLAME",
                "\"Burn in ash!\"");
        }

        public void PlayVoiceBossKillTaunt()
        {
            PlayVoiceWithSubtitle(
                voBossKillTaunt,
                "ASTERION",
                "\"Rest among the nameless bones, little warrior...\"");
        }

        public void PlayVoiceBossDeath()
        {
            PlayVoiceWithSubtitle(
                voBossDeath,
                "ASTERION",
                "\"At last... the roaring iron... falls silent...\"");
        }

        private void CrossfadeToMusic(AudioClip clip)
        {
            if (clip == null || !isActiveAndEnabled) return;
            AudioSource current = _activeIsDeckA ? _musicDeckA : _musicDeckB;
            if (current != null && current.clip == clip && current.isPlaying) return;

            _activeIsDeckA = !_activeIsDeckA;
            AudioSource next = _activeIsDeckA ? _musicDeckA : _musicDeckB;
            if (next == null || !next.isActiveAndEnabled) return;

            next.clip = clip;
            next.time = 0f;
            next.Play();
            _crossfadeBlend = (current != null && current.isPlaying) ? 0f : 1f;
            ApplyVolumes();
        }

        private void PlayOneShot2D(AudioClip clip, float volumeScale = 1f, float pitchJitter = 0.06f)
        {
            if (_sfxSource2D == null || !_sfxSource2D.isActiveAndEnabled || clip == null) return;
            _sfxSource2D.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            _sfxSource2D.PlayOneShot(clip, Mathf.Clamp01(_sfxVolume * volumeScale));
        }

        public void Play3DAt(AudioClip clip, Vector3 worldPos, float volumeScale = 1f, float pitchJitter = 0.06f)
        {
            if (clip == null || !isActiveAndEnabled) return;
            if (_spatialPool == null || _spatialPool.Length == 0)
            {
                PlayOneShot2D(clip, volumeScale, pitchJitter);
                return;
            }
            AudioSource src = _spatialPool[_spatialCursor % _spatialPool.Length];
            _spatialCursor++;
            if (src == null || !src.isActiveAndEnabled) return;
            src.transform.position = worldPos;
            src.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            src.volume = Mathf.Clamp01(_sfxVolume * volumeScale);
            src.PlayOneShot(clip);
        }

        public void PlayKnightHeavyEffort() => PlayOneShot2D(sfxKnightEffortHeavy, 0.86f, 0.05f);
        public void PlayKnightHurt() => PlayOneShot2D(sfxKnightHurt, 0.90f, 0.05f);
        public void PlayKnightAshOfWar() => PlayOneShot2D(sfxKnightAshWar, 0.96f, 0.03f);
        public void PlayBladeIgniteAt(Vector3 worldPos) => Play3DAt(_proceduralBladeIgniteClip, worldPos, 0.88f, 0.04f);
        public void PlayFogGateTraverse() => PlayOneShot2D(sfxFogGateEnter != null ? sfxFogGateEnter : sfxUiClick, 0.95f, 0.02f);
        public void PlayFogGateCrossRumble() => PlayOneShot2D(_proceduralGateRumbleClip, 0.88f, 0.03f);
        public void PlayFogGateDissipate()
        {
            AudioClip clip = sfxFogGateEnter != null ? sfxFogGateEnter : sfxUiClick;
            if (_sfxSource2D == null || !_sfxSource2D.isActiveAndEnabled || clip == null) return;
            _sfxSource2D.pitch = 1.28f;
            _sfxSource2D.PlayOneShot(clip, Mathf.Clamp01(_sfxVolume * 0.85f));
        }

        public void SetWindAmbienceLevel(float level01)
        {
            _windAmbienceLevel = Mathf.Clamp01(level01);
            if (_windAmbienceSource == null || _windAmbienceSource.clip == null) return;
            _windAmbienceSource.volume = _windAmbienceLevel * _sfxVolume * 0.65f * _duckFactor;
            _windAmbienceSource.pitch = 0.85f + _windAmbienceLevel * 0.35f;
            if (_windAmbienceLevel > 0.01f && _windAmbienceSource.isActiveAndEnabled && !_windAmbienceSource.isPlaying)
                _windAmbienceSource.Play();
            else if (_windAmbienceLevel <= 0.01f && _windAmbienceSource.isPlaying)
                _windAmbienceSource.Stop();
        }

        public void PlayWindGust() => PlayOneShot2D(_proceduralWindGustClip, 0.55f, 0.12f);

        private static AudioClip CreateProceduralWindGustClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 1.8f);
            float[] data = new float[len];
            System.Random rng = new System.Random(4242);
            float lp = 0f;
            float lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float env = Mathf.Sin(u * Mathf.PI);
                env *= env;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.045f;
                lp2 += (lp - lp2) * 0.030f;
                data[i] = Mathf.Clamp((lp2 * 4.2f) * env, -0.8f, 0.8f);
            }
            AudioClip clip = AudioClip.Create("ProceduralWindGust", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralStoneFootstepClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.16f);
            float[] data = new float[len];
            System.Random rng = new System.Random(9137);
            float bp1 = 0f, bp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float envClick = Mathf.Exp(-t * 58f);
                float envClack = Mathf.Exp(-t * 26f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Crisp stone heel impact + armored greave resonance
                bp1 += (noise - bp1) * 0.34f;
                bp2 += (bp1 - bp2) * 0.18f;
                float hp = noise - bp1;
                float stoneBody = Mathf.Sin(t * 2f * Mathf.PI * 195f) * Mathf.Exp(-t * 44f) * 0.35f;
                float armorPing = Mathf.Sin(t * 2f * Mathf.PI * 1420f) * Mathf.Exp(-t * 85f) * 0.14f;
                float sample = (hp * 0.52f * envClick) + (bp2 * 1.15f * envClack) + stoneBody + armorPing;
                data[i] = Mathf.Clamp(sample * 1.15f, -0.85f, 0.85f);
            }
            AudioClip clip = AudioClip.Create("ProceduralStoneFootstep", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralVialCrushClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.72f);
            float[] data = new float[len];
            System.Random rng = new System.Random(51424);
            float lpSplash = 0f, lpSplash2 = 0f, lpCrack = 0f;
            float[] shardFreqs = { 2680f, 3420f, 4180f, 5290f, 6410f, 7650f };
            float[] shardDelays = { 0.000f, 0.012f, 0.026f, 0.044f, 0.068f, 0.095f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);

                // 1. Crisp brittle glass crunch & cascading crystal shard tinks (0.00..0.22s)
                lpCrack += (noise - lpCrack) * 0.42f;
                float hpCrack = (noise - lpCrack) * Mathf.Exp(-t * 34f) * 0.85f;
                float shards = 0f;
                for (int s = 0; s < shardFreqs.Length; s++)
                {
                    float dtS = t - shardDelays[s];
                    if (dtS > 0f)
                        shards += Mathf.Sin(dtS * 2f * Mathf.PI * shardFreqs[s]) * Mathf.Exp(-dtS * (32f + s * 6f)) * (0.20f / (1f + s * 0.16f));
                }

                // 2. Wet crimson liquid burst & downward armor wash (0.03..0.52s)
                float splashEnv = t > 0.025f
                    ? Mathf.Sin(Mathf.Min(1f, (t - 0.025f) / 0.08f) * Mathf.PI * 0.5f) * Mathf.Exp(-(t - 0.025f) * 5.2f)
                    : 0f;
                float cutoff = Mathf.Lerp(0.32f, 0.07f, Mathf.Clamp01((t - 0.025f) / 0.45f));
                lpSplash += (noise - lpSplash) * cutoff;
                lpSplash2 += (lpSplash - lpSplash2) * (cutoff * 0.65f);
                float liquid = (lpSplash - lpSplash2 * 0.55f) * 2.15f * splashEnv;

                // 3. Subtle deep crimson vitality swell (0.08..0.72s)
                float humEnv = t > 0.06f ? Mathf.Sin(Mathf.Min(1f, (t - 0.06f) / 0.14f) * Mathf.PI * 0.5f) * Mathf.Exp(-(t - 0.06f) * 3.8f) : 0f;
                float hum = (Mathf.Sin(t * 2f * Mathf.PI * 196f) * 0.24f + Mathf.Sin(t * 2f * Mathf.PI * 294f) * 0.14f) * humEnv;

                data[i] = Mathf.Clamp((hpCrack + shards + liquid + hum) * 1.05f, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create("ProceduralCrimsonVialCrush", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void PlayVialCrushHeal()
        {
            PlayOneShot2D(_proceduralVialCrushClip, 0.98f, 0.04f);
            if (sfxVialDrink != null)
                PlayOneShot2D(sfxVialDrink, 0.32f, 0.03f);
        }

        private static AudioClip CreateProceduralGateRumbleClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 1.45f);
            float[] data = new float[len];
            System.Random rng = new System.Random(6201);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float env = Mathf.Sin(Mathf.Min(1f, u * 3.2f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 2.1f);
                float sub = Mathf.Sin(t * 2f * Mathf.PI * 54f) * 0.52f + Mathf.Sin(t * 2f * Mathf.PI * 108f) * 0.24f;
                float shimmer = Mathf.Sin(t * 2f * Mathf.PI * 324f) * Mathf.Exp(-t * 3.8f) * 0.14f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.035f;
                data[i] = Mathf.Clamp((sub + shimmer + lp * 2.4f) * env, -0.88f, 0.88f);
            }
            AudioClip clip = AudioClip.Create("ProceduralGateCrossRumble", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
        public void PlayEarthEruptionAt(Vector3 pos) => Play3DAt(sfxEarthEruption != null ? sfxEarthEruption : sfxHeavySlam, pos, 1.0f, 0.06f);
        public void PlayRedLightningAt(Vector3 pos) => Play3DAt(sfxRedLightning != null ? sfxRedLightning : sfxHeavySlam, pos, 1.0f, 0.05f);
        public void PlayKatanaDraw() => PlayOneShot2D(_proceduralKatanaDrawClip, 0.92f, 0.05f);
        public void PlayKatanaSheathe() => PlayOneShot2D(_proceduralKatanaSheatheClip, 0.88f, 0.04f);

        public void PlayKatanaSlide(bool isDraw, float pitchOffset = 0f)
        {
            AudioClip clip = isDraw ? _proceduralKatanaSlideOutClip : _proceduralKatanaSlideInClip;
            if (clip == null || _sfxSource2D == null || !_sfxSource2D.isActiveAndEnabled) return;
            _sfxSource2D.pitch = Mathf.Clamp(1f + pitchOffset + UnityEngine.Random.Range(-0.025f, 0.025f), 0.78f, 1.28f);
            _sfxSource2D.PlayOneShot(clip, Mathf.Clamp01((isDraw ? 0.82f : 0.74f) * _sfxVolume));
        }

        public void PlayKatanaTsubaClick(float pitchOffset = 0f)
        {
            if (_proceduralKatanaTsubaClickClip == null || _sfxSource2D == null || !_sfxSource2D.isActiveAndEnabled) return;
            _sfxSource2D.pitch = Mathf.Clamp(1f + pitchOffset + UnityEngine.Random.Range(-0.02f, 0.02f), 0.82f, 1.24f);
            _sfxSource2D.PlayOneShot(_proceduralKatanaTsubaClickClip, Mathf.Clamp01(0.96f * _sfxVolume));
        }

        public void PlayChiburiFlick()
        {
            if (_proceduralChiburiFlickClip == null) return;
            PlayOneShot2D(_proceduralChiburiFlickClip, 0.78f, 0.06f);
        }

        public void PlayArmorStepFoley(Vector3 pos, float intensity01, bool isSheathed)
        {
            if (_proceduralArmorStepClip == null || intensity01 <= 0.04f) return;
            float vol = Mathf.Clamp01(intensity01) * (isSheathed ? 0.34f : 0.44f);
            Play3DAt(_proceduralArmorStepClip, pos + Vector3.up * 0.95f, vol, 0.14f);
        }

        public void PlayArmorClankAt(Vector3 pos, float volScale = 0.68f)
        {
            if (_proceduralArmorClankClip == null) return;
            Play3DAt(_proceduralArmorClankClip, pos + Vector3.up * 0.95f, Mathf.Clamp01(volScale), 0.09f);
        }

        public void PlayStoneWallGraze(Vector3 pos, float intensity01 = 0.65f)
        {
            if (_proceduralStoneGrazeClip == null || intensity01 <= 0.05f) return;
            Play3DAt(_proceduralStoneGrazeClip, pos, Mathf.Clamp01(intensity01) * 0.52f, 0.14f);
        }

        private static AudioClip CreateProceduralStoneWallGrazeClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.34f);
            float[] data = new float[len];
            System.Random rng = new System.Random(22841);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float env = Mathf.Sin(u * Mathf.PI);
                env = Mathf.Pow(env, 1.35f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Soft stone-grit scrape + subtle gauntlet leather/steel brush
                lp1 += (noise - lp1) * 0.34f;
                lp2 += (lp1 - lp2) * 0.10f;
                float grit = (lp1 - lp2) * 0.82f;
                float grain = (noise - lp1) * 0.22f * (0.65f + 0.35f * Mathf.Sin(t * 2f * Mathf.PI * 24f));
                float metalBrush = Mathf.Sin(t * 2f * Mathf.PI * 1920f) * 0.055f * Mathf.Exp(-Mathf.Abs(u - 0.42f) * 7f);
                data[i] = Mathf.Clamp((grit + grain + metalBrush) * env * 1.12f, -0.78f, 0.78f);
            }
            AudioClip clip = AudioClip.Create("ProceduralStoneWallGraze", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralArmorStepClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.17f);
            float[] data = new float[len];
            System.Random rng = new System.Random(51424);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Band-passed fine chainmail link swish with subtle 3-tap micro-rattle cadence
                lp1 += (noise - lp1) * 0.46f;
                lp2 += (lp1 - lp2) * 0.18f;
                float mailBand = lp1 - lp2;
                float tap1 = Mathf.Exp(-Mathf.Abs(t - 0.016f) * 90f);
                float tap2 = Mathf.Exp(-Mathf.Abs(t - 0.056f) * 75f) * 0.72f;
                float tap3 = Mathf.Exp(-Mathf.Abs(t - 0.104f) * 62f) * 0.48f;
                float mailRattle = mailBand * (tap1 + tap2 + tap3) * 0.62f;

                // Subtle slim-plate steel chink (non-piercing damped harmonics)
                float chinkEnv = Mathf.Exp(-t * 48f);
                float plateChink = (Mathf.Sin(t * 2f * Mathf.PI * 1640f) * 0.24f
                                    + Mathf.Sin(t * 2f * Mathf.PI * 2780f) * 0.15f
                                    + Mathf.Sin(t * 2f * Mathf.PI * 4120f) * 0.07f) * chinkEnv;

                float leatherShift = lp2 * Mathf.Exp(-t * 24f) * 0.32f;
                data[i] = Mathf.Clamp((mailRattle + plateChink + leatherShift) * 1.15f, -0.82f, 0.82f);
            }
            AudioClip clip = AudioClip.Create("ProceduralArmorStepFoley", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralArmorClankClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.26f);
            float[] data = new float[len];
            System.Random rng = new System.Random(50424);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 += (noise - lp1) * 0.52f;
                lp2 += (lp1 - lp2) * 0.15f;
                float bp = lp1 - lp2;

                // Crisp steel cuirass & pauldron impact clank + chainmail settle
                float bodyThud = (Mathf.Sin(t * 2f * Mathf.PI * 315f) * 0.36f
                                  + Mathf.Sin(t * 2f * Mathf.PI * 565f) * 0.22f) * Mathf.Exp(-t * 28f);
                float steelRing = (Mathf.Sin(t * 2f * Mathf.PI * 1310f) * 0.30f
                                   + Mathf.Sin(t * 2f * Mathf.PI * 2140f) * 0.22f
                                   + Mathf.Sin(t * 2f * Mathf.PI * 3310f) * 0.11f) * Mathf.Exp(-t * 22f);
                float settle = bp * (Mathf.Exp(-t * 42f) * 0.65f + Mathf.Exp(-Mathf.Abs(t - 0.11f) * 45f) * 0.42f);
                data[i] = Mathf.Clamp((bodyThud + steelRing + settle) * 1.18f, -0.88f, 0.88f);
            }
            AudioClip clip = AudioClip.Create("ProceduralArmorClank", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralKatanaDrawClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.38f);
            float[] data = new float[len];
            System.Random rng = new System.Random(7731);
            float bp = 0f;
            float phase1 = 0f;
            float phase2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                // Rising steel-on-koiguchi draw sweep + crystalline katana shimmer
                float freq1 = Mathf.Lerp(1750f, 4450f, u * u);
                float freq2 = Mathf.Lerp(2950f, 6100f, u);
                phase1 += freq1 / sr;
                phase2 += freq2 / sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                bp += (noise - bp) * Mathf.Lerp(0.18f, 0.55f, u);
                float scrape = (noise - bp) * Mathf.Sin(Mathf.Min(1f, u * 1.4f) * Mathf.PI) * 0.42f;
                float steelRing = (Mathf.Sin(phase1 * Mathf.PI * 2f) * 0.30f + Mathf.Sin(phase2 * Mathf.PI * 2f) * 0.16f)
                                  * Mathf.SmoothStep(0f, 0.22f, u) * Mathf.Exp(-t * 6.5f);
                float releasePing = Mathf.Sin(t * 2f * Mathf.PI * 3680f) * Mathf.Exp(-Mathf.Max(0f, t - 0.12f) * 18f) * (t > 0.12f ? 0.28f : 0f);
                data[i] = Mathf.Clamp((scrape + steelRing + releasePing) * 1.25f, -0.88f, 0.88f);
            }
            AudioClip clip = AudioClip.Create("ProceduralKatanaDraw", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralKatanaSheatheClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.34f);
            float[] data = new float[len];
            System.Random rng = new System.Random(8849);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.32f;
                float hp = noise - lp;
                // Smooth sliding whisper followed by crisp tsuba/koiguchi wooden-brass lock clack at t = 0.18s
                float slideEnv = t < 0.19f ? Mathf.Sin((t / 0.19f) * Mathf.PI) * 0.24f : 0f;
                float slide = hp * slideEnv;
                float lockClack = 0f;
                if (t >= 0.175f)
                {
                    float lt = t - 0.175f;
                    float woodBody = Mathf.Sin(lt * 2f * Mathf.PI * 760f) * Mathf.Exp(-lt * 65f) * 0.62f;
                    float brassClick = Mathf.Sin(lt * 2f * Mathf.PI * 2480f) * Mathf.Exp(-lt * 95f) * 0.34f;
                    float snap = hp * Mathf.Exp(-lt * 110f) * 0.55f;
                    lockClack = woodBody + brassClick + snap;
                }
                data[i] = Mathf.Clamp((slide + lockClack) * 1.18f, -0.88f, 0.88f);
            }
            AudioClip clip = AudioClip.Create("ProceduralKatanaSheathe", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralKatanaSlideClip(bool isDraw)
        {
            const int sr = 22050;
            int len = (int)(sr * (isDraw ? 0.28f : 0.26f));
            float[] data = new float[len];
            System.Random rng = new System.Random(isDraw ? 9127 : 9413);
            float lp = 0f;
            float phase1 = 0f;
            float phase2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float f1 = isDraw ? Mathf.Lerp(1680f, 4300f, u * u) : Mathf.Lerp(3200f, 1450f, u);
                float f2 = isDraw ? Mathf.Lerp(2850f, 5950f, u) : Mathf.Lerp(4700f, 2250f, u);
                phase1 += f1 / sr;
                phase2 += f2 / sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * (isDraw ? Mathf.Lerp(0.18f, 0.50f, u) : Mathf.Lerp(0.42f, 0.22f, u));
                float hp = noise - lp;
                float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                float scrape = hp * env * (isDraw ? 0.44f : 0.34f);
                float steel = (Mathf.Sin(phase1 * Mathf.PI * 2f) * 0.26f + Mathf.Sin(phase2 * Mathf.PI * 2f) * 0.13f) * env * (isDraw ? 0.72f : 0.42f);
                float tipRing = (isDraw && t > 0.19f)
                    ? Mathf.Sin((t - 0.19f) * 2f * Mathf.PI * 3920f) * Mathf.Exp(-(t - 0.19f) * 24f) * 0.24f
                    : 0f;
                data[i] = Mathf.Clamp((scrape + steel + tipRing) * 1.18f, -0.88f, 0.88f);
            }
            AudioClip clip = AudioClip.Create(isDraw ? "ProceduralKatanaSlideOut" : "ProceduralKatanaSlideIn", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralKatanaTsubaClickClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.14f);
            float[] data = new float[len];
            System.Random rng = new System.Random(9773);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.28f;
                float hp = noise - lp;
                float woodBody = Mathf.Sin(t * 2f * Mathf.PI * 790f) * Mathf.Exp(-t * 62f) * 0.68f;
                float brassClick = Mathf.Sin(t * 2f * Mathf.PI * 2680f) * Mathf.Exp(-t * 92f) * 0.42f;
                float metalPin = Mathf.Sin(t * 2f * Mathf.PI * 4850f) * Mathf.Exp(-t * 135f) * 0.22f;
                float snap = hp * Mathf.Exp(-t * 125f) * 0.60f;
                data[i] = Mathf.Clamp((woodBody + brassClick + metalPin + snap) * 1.24f, -0.90f, 0.90f);
            }
            AudioClip clip = AudioClip.Create("ProceduralKatanaTsubaClick", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralChiburiFlickClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.16f);
            float[] data = new float[len];
            System.Random rng = new System.Random(9941);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * Mathf.Lerp(0.14f, 0.46f, u);
                float whip = (noise - lp) * Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.6f) * 0.72f;
                float airTone = Mathf.Sin(u * 2f * Mathf.PI * Mathf.Lerp(520f, 1180f, u) * 0.16f) * Mathf.Sin(u * Mathf.PI) * 0.18f;
                data[i] = Mathf.Clamp((whip + airTone) * 1.15f, -0.85f, 0.85f);
            }
            AudioClip clip = AudioClip.Create("ProceduralChiburiFlick", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void PlaySwing() => PlayOneShot2D(sfxSwordSwing, 0.85f, 0.08f);
        public void PlaySwingAt(Vector3 pos) => Play3DAt(sfxSwordSwing, pos, 0.90f, 0.08f);
        public void PlayHit() => PlayOneShot2D(sfxSwordHit, 1.0f, 0.07f);
        public void PlayHitAt(Vector3 pos) => Play3DAt(sfxSwordHit, pos, 1.0f, 0.07f);
        public void PlayHeavySlam() => PlayOneShot2D(sfxHeavySlam, 1.0f, 0.05f);
        public void PlayHeavySlamAt(Vector3 pos) => Play3DAt(sfxHeavySlam, pos, 1.0f, 0.05f);
        public void PlayDeflect() => PlayOneShot2D(sfxDeflectClang, 1.0f, 0.04f);
        public void PlayGuard() => PlayOneShot2D(sfxGuardBlock, 0.9f, 0.05f);
        public void PlayGuardBreak() => PlayOneShot2D(sfxGuardBreak != null ? sfxGuardBreak : sfxPoiseBreak, 1.0f, 0.03f);
        public void PlayRoll() => PlayOneShot2D(sfxDodgeRoll, 0.82f, 0.06f);
        public void PlayFootstep(Vector3 pos, float volScale = 0.52f)
        {
            // Surface-aware footsteps (stone on Cloud Stairway & Gate flagstones Z < -27.5m, sand/ash inside arena)
            if (pos.z < -27.5f && _proceduralStoneStepClip != null)
            {
                Play3DAt(_proceduralStoneStepClip, pos, volScale * 1.08f, 0.10f);
                if (sfxFootstepPlateSand != null)
                    Play3DAt(sfxFootstepPlateSand, pos, volScale * 0.35f, 0.08f);
                return;
            }
            Play3DAt(sfxFootstepPlateSand, pos, volScale, 0.09f);
        }
        public void PlayHeal() => PlayOneShot2D(sfxVialDrink, 0.95f, 0.02f);
        public void PlayVialEmpty() => PlayOneShot2D(sfxVialEmpty != null ? sfxVialEmpty : sfxUiClick, 0.95f, 0.04f);
        public void PlayRoar() => PlayOneShot2D(sfxBossRoar, 1.0f, 0.04f);
        public void PlayRoarAt(Vector3 pos) => Play3DAt(sfxBossRoar, pos, 1.0f, 0.04f);
        public void PlayStomp() => PlayOneShot2D(sfxBossStomp, 0.88f, 0.06f);
        public void PlayStompAt(Vector3 pos) => Play3DAt(sfxBossStomp, pos, 0.92f, 0.06f);
        public void PlayHornWarning(Vector3 pos) => Play3DAt(sfxHornWarning != null ? sfxHornWarning : sfxBossRoar, pos, 1.0f, 0.02f);
        public void PlayPillarShatter() => PlayOneShot2D(sfxPillarShatter, 1.0f, 0.04f);
        public void PlayPotBreak() => PlayOneShot2D(sfxPotBreak != null ? sfxPotBreak : sfxPillarShatter, 0.85f, 0.08f);
        public void PlayPoiseBreak() => PlayOneShot2D(sfxPoiseBreak, 1.0f, 0.02f);
        public void PlayHeartbeat() => PlayOneShot2D(sfxHeartbeatLow, 0.70f, 0.02f);
        public void PlayVictory() => PlayOneShot2D(sfxVictorySting, 1.0f, 0f);
        public void PlayDeath() => PlayOneShot2D(sfxDeathSting, 1.0f, 0f);
        public void PlayUiClick() => PlayOneShot2D(sfxUiClick, 0.78f, 0.03f);

        public void PlayUiHover()
        {
            if (_proceduralUiHoverClip == null) return;
            if (Time.unscaledTime - _lastUiHoverTime < 0.055f) return;
            _lastUiHoverTime = Time.unscaledTime;
            PlayOneShot2D(_proceduralUiHoverClip, 0.42f, 0.04f);
        }

        public void PlayDistantCrowAt(Vector3 pos, float volScale = 0.28f)
        {
            if (_proceduralCrowCawClip == null) return;
            Play3DAt(_proceduralCrowCawClip, pos, Mathf.Clamp01(volScale), 0.14f);
        }

        public void PlayHemorrhageBurstAt(Vector3 pos)
        {
            if (_proceduralHemorrhageClip != null)
                Play3DAt(_proceduralHemorrhageClip, pos, 1.0f, 0.04f);
            if (sfxSwordHit != null)
                Play3DAt(sfxSwordHit, pos, 0.75f, 0.05f);
        }

        public void PlayGraceRestChime()
        {
            if (_proceduralGraceRestClip != null)
                PlayOneShot2D(_proceduralGraceRestClip, 0.88f, 0.015f);
        }

        public void PlayJumpLand(Vector3 pos)
        {
            if (_proceduralJumpLandClip != null)
                Play3DAt(_proceduralJumpLandClip, pos, 0.76f, 0.08f);
            PlayFootstep(pos, 0.56f);
        }

        private static AudioClip CreateProceduralFireCrackleLoopClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 3.2f);
            float[] data = new float[len];
            System.Random rng = new System.Random(31415);
            float lpLow = 0f, lpMid = 0f, lpPrev = 0f;

            // Pre-place subtle organic ember crackle pops wrapped cleanly around loop boundaries
            int popCount = 26;
            int[] popIdx = new int[popCount];
            float[] popAmp = new float[popCount];
            float[] popDecay = new float[popCount];
            for (int p = 0; p < popCount; p++)
            {
                popIdx[p] = rng.Next(0, len);
                popAmp[p] = 0.16f + (float)rng.NextDouble() * 0.34f;
                popDecay[p] = 95f + (float)rng.NextDouble() * 140f;
            }

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Warm low torch flame rumble bed modulated smoothly over full 2*pi loop
                lpLow += (noise - lpLow) * 0.022f;
                lpMid += (noise - lpMid) * 0.18f;
                float swell = 0.78f + 0.22f * Mathf.Sin(u * Mathf.PI * 2f * 3f) + 0.12f * Mathf.Cos(u * Mathf.PI * 2f * 5f);
                float hearth = lpLow * 2.4f * swell;
                float hiss = (lpMid - lpLow) * 0.24f * (0.7f + 0.3f * Mathf.Sin(u * Mathf.PI * 2f * 7f));
                float hpSnap = (noise - lpPrev) * 0.5f;
                lpPrev = lpMid;

                float pops = 0f;
                for (int p = 0; p < popCount; p++)
                {
                    int d = i - popIdx[p];
                    if (d < 0) d += len;
                    if (d < 420)
                    {
                        float dtP = d / (float)sr;
                        pops += hpSnap * Mathf.Exp(-dtP * popDecay[p]) * popAmp[p];
                    }
                }
                data[i] = Mathf.Clamp((hearth + hiss + pops) * 0.82f, -0.85f, 0.85f);
            }

            // Short crossfade across seam so loop is click-free
            int seam = 600;
            for (int i = 0; i < seam; i++)
            {
                float a = i / (float)seam;
                data[i] = Mathf.Lerp(data[len - seam + i], data[i], a);
            }

            AudioClip clip = AudioClip.Create("ProceduralFireCrackleLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralCrowCawClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.74f);
            float[] data = new float[len];
            System.Random rng = new System.Random(6623);
            float ph1 = 0f, ph2 = 0f, ph3 = 0f;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Two raspy distant crow syllables ("caw... caw") with natural throat rasp & echo tail
                float env1 = t < 0.26f ? Mathf.Sin((t / 0.26f) * Mathf.PI) : 0f;
                float env2 = (t >= 0.34f && t < 0.64f) ? Mathf.Sin(((t - 0.34f) / 0.30f) * Mathf.PI) * 0.82f : 0f;
                float env = env1 + env2;
                float localU = t < 0.30f ? Mathf.Clamp01(t / 0.26f) : Mathf.Clamp01((t - 0.34f) / 0.30f);

                float f0 = Mathf.Lerp(610f, 455f, localU) + Mathf.Sin(t * 2f * Mathf.PI * 38f) * 28f;
                ph1 += f0 / sr;
                ph2 += (f0 * 2.12f) / sr;
                ph3 += (f0 * 3.38f) / sr;

                float rasp = Mathf.Sin(ph1 * Mathf.PI * 2f) * 0.34f
                           + Mathf.Sin(ph2 * Mathf.PI * 2f) * 0.36f
                           + Mathf.Sin(ph3 * Mathf.PI * 2f) * 0.20f;
                // Harsh glottal distortion clipped softly like a real corvid throat
                rasp = (float)Math.Tanh(rasp * 2.3f);

                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.28f;
                float breath = (noise - lp) * 0.28f;

                float dry = (rasp * 0.72f + breath) * env;
                // Soft sky-distance canyon echo at +95ms
                int echoIdx = i - (int)(sr * 0.095f);
                float echo = echoIdx >= 0 ? data[echoIdx] * 0.30f : 0f;
                data[i] = Mathf.Clamp((dry + echo) * 0.78f, -0.82f, 0.82f);
            }
            AudioClip clip = AudioClip.Create("ProceduralDistantCrowCaw", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralHemorrhageClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.92f);
            float[] data = new float[len];
            System.Random rng = new System.Random(9091);
            float lpWet = 0f, lpWet2 = 0f, subPh = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);

                // 1. Deep crimson blood-pressure boom sweeping downward (110Hz -> 38Hz)
                float subF = Mathf.Lerp(118f, 36f, Mathf.Clamp01(t / 0.36f));
                subPh += subF / sr;
                float boom = Mathf.Sin(subPh * Mathf.PI * 2f) * Mathf.Exp(-t * 5.2f) * 0.78f;

                // 2. Wet arterial crimson burst splash (band-passed noise sweep)
                float wetCut = Mathf.Lerp(0.45f, 0.09f, Mathf.Clamp01(t / 0.42f));
                lpWet += (noise - lpWet) * wetCut;
                lpWet2 += (lpWet - lpWet2) * (wetCut * 0.55f);
                float wetEnv = Mathf.Sin(Mathf.Min(1f, t / 0.025f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 6.8f);
                float wetSplash = (lpWet - lpWet2 * 0.6f) * 2.65f * wetEnv;

                // 3. Sharp cursed crimson-steel chime overtones (signature Elden Ring bleed proc sting)
                float stingEnv = Mathf.Exp(-t * 4.4f);
                float sting = (Mathf.Sin(t * 2f * Mathf.PI * 415f) * 0.24f
                             + Mathf.Sin(t * 2f * Mathf.PI * 622f) * 0.18f
                             + Mathf.Sin(t * 2f * Mathf.PI * 1244f) * 0.14f
                             + Mathf.Sin(t * 2f * Mathf.PI * 2190f) * Mathf.Exp(-t * 14f) * 0.16f) * stingEnv;

                data[i] = Mathf.Clamp((boom + wetSplash + sting) * 1.12f, -0.94f, 0.94f);
            }
            AudioClip clip = AudioClip.Create("ProceduralHemorrhageBurst", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralGraceHumLoopClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 3.6f);
            float[] data = new float[len];
            // Seamless integer-cycle golden harmonic chord (D4, A4, E5, F#5) shimmering gently
            float baseDur = len / (float)sr;
            float[] freqs = { 293.66f, 440.0f, 659.25f, 739.99f, 1174.66f };
            float[] amps  = { 0.26f,   0.22f,  0.15f,   0.10f,   0.055f };
            for (int f = 0; f < freqs.Length; f++)
                freqs[f] = Mathf.Round(freqs[f] * baseDur) / baseDur;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float lfoA = 0.80f + 0.20f * Mathf.Sin(u * Mathf.PI * 2f * 2f);
                float lfoB = 0.84f + 0.16f * Mathf.Cos(u * Mathf.PI * 2f * 3f);
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float mod = (k % 2 == 0) ? lfoA : lfoB;
                    s += Mathf.Sin(t * 2f * Mathf.PI * freqs[k]) * amps[k] * mod;
                }
                data[i] = Mathf.Clamp(s * 0.58f, -0.75f, 0.75f);
            }
            AudioClip clip = AudioClip.Create("ProceduralGraceHumLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralGraceRestClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 2.15f);
            float[] data = new float[len];
            float[] notes = { 293.66f, 440.0f, 587.33f, 739.99f, 880.0f, 1174.66f };
            float[] starts = { 0.00f, 0.06f, 0.14f, 0.24f, 0.34f, 0.45f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float dt = t - starts[n];
                    if (dt < 0f) continue;
                    float attack = Mathf.Min(1f, dt / 0.035f);
                    float env = attack * Mathf.Exp(-dt * (1.85f + n * 0.22f));
                    sum += (Mathf.Sin(dt * 2f * Mathf.PI * notes[n]) * 0.28f
                          + Mathf.Sin(dt * 2f * Mathf.PI * notes[n] * 2f) * 0.09f) * env;
                }
                data[i] = Mathf.Clamp(sum * 0.92f, -0.88f, 0.88f);
            }
            AudioClip clip = AudioClip.Create("ProceduralGraceRestChime", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralJumpLandClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.24f);
            float[] data = new float[len];
            System.Random rng = new System.Random(41908);
            float lp = 0f, ph = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float f = Mathf.Lerp(132f, 54f, Mathf.Clamp01(t / 0.14f));
                ph += f / sr;
                float thud = Mathf.Sin(ph * Mathf.PI * 2f) * Mathf.Exp(-t * 19f) * 0.62f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.26f;
                float grit = (noise - lp * 0.45f) * Mathf.Exp(-t * 28f) * 0.56f;
                float plate = (Mathf.Sin(t * 2f * Mathf.PI * 1180f) * 0.16f
                             + Mathf.Sin(t * 2f * Mathf.PI * 2040f) * 0.10f) * Mathf.Exp(-t * 36f);
                data[i] = Mathf.Clamp((thud + grit + plate) * 1.15f, -0.88f, 0.88f);
            }
            AudioClip clip = AudioClip.Create("ProceduralJumpLand", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralUiHoverClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.062f);
            float[] data = new float[len];
            System.Random rng = new System.Random(202613);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.24f;
                // Muted antique-parchment brush + ultra-soft warm bronze harmonic tick
                float brush = (noise - lp * 0.65f) * Mathf.Exp(-t * 82f) * 0.28f;
                float tick = (Mathf.Sin(t * 2f * Mathf.PI * 520f) * 0.22f
                            + Mathf.Sin(t * 2f * Mathf.PI * 1040f) * 0.11f) * Mathf.Exp(-t * 95f);
                data[i] = Mathf.Clamp((brush + tick) * 0.95f, -0.65f, 0.65f);
            }
            AudioClip clip = AudioClip.Create("ProceduralUiHover", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralBladeIgniteClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 0.54f);
            float[] data = new float[len];
            System.Random rng = new System.Random(51424419);
            float lp = 0f, bp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Sweeping flame ignition whoosh + crisp metallic blade sing + dark crimson sub-flare
                float cutoff = Mathf.Lerp(0.06f, 0.42f, Mathf.Sin(u * Mathf.PI));
                lp += (noise - lp) * cutoff;
                bp += (lp - bp) * 0.14f;
                float whoosh = (lp - bp * 0.55f) * Mathf.Sin(Mathf.Pow(u, 0.55f) * Mathf.PI) * 1.35f;
                float steelRing = (Mathf.Sin(t * 2f * Mathf.PI * 1480f) * 0.14f
                                 + Mathf.Sin(t * 2f * Mathf.PI * 2240f) * 0.08f) * Mathf.Exp(-t * 14f);
                float subFlare = Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(150f, 68f, u)) * Mathf.Exp(-t * 9.5f) * 0.34f;
                float crackle = (rng.NextDouble() > 0.988) ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.32f * Mathf.Exp(-t * 4.5f) : 0f;
                data[i] = Mathf.Clamp((whoosh + steelRing + subFlare + crackle) * 0.95f, -0.88f, 0.88f);
            }
            AudioClip clip = AudioClip.Create("ProceduralBladeIgnite", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralBladeFlameHumLoopClip()
        {
            const int sr = 22050;
            const int len = (int)(sr * 2.0f);
            float[] data = new float[len];
            System.Random rng = new System.Random(14082026);
            float lp = 0f, bp = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.16f;
                bp += (lp - bp) * 0.045f;
                float sizzle = (lp - bp) * 0.58f;
                float thrum = Mathf.Sin(t * 2f * Mathf.PI * 74f) * (0.09f + 0.04f * Mathf.Sin(u * Mathf.PI * 4f));
                float emberPop = (rng.NextDouble() > 0.994) ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.36f : 0f;
                // Smooth loop cross-envelope at ends
                float seam = Mathf.Min(1f, Mathf.Min(u / 0.04f, (1f - u) / 0.04f));
                data[i] = Mathf.Clamp((sizzle + thrum + emberPop) * 0.72f * (0.85f + 0.15f * seam), -0.75f, 0.75f);
            }
            AudioClip clip = AudioClip.Create("ProceduralBladeFlameHumLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

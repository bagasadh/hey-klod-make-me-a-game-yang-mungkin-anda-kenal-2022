using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Environment
{
    [RequireComponent(typeof(Light))]
    public class FlickeringBrazierLight : MonoBehaviour
    {
        [SerializeField] private float baseIntensity = 4.6f;
        [SerializeField] private float phase2Intensity = 8.4f;
        [SerializeField] private Color phase1Color = new Color(1.0f, 0.54f, 0.20f);
        [SerializeField] private Color phase2Color = new Color(1.0f, 0.28f, 0.10f);
        [SerializeField] private float flickerSpeed = 6.8f;
        [SerializeField] private bool alwaysKeepRealtimeLight;
        [SerializeField] private int brazierIndex;

        private Light _light;
        private AudioSource _fireAudio;
        private Vector3 _baseLocalPos;
        private float _seed;
        private bool _phase2;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _baseLocalPos = transform.localPosition;
            _seed = Mathf.Abs(transform.position.x * 13.7f + transform.position.z * 7.3f) + 1.5f;
        }

        private void Start()
        {
            SetupSpatialFireAudio();
        }

        private void SetupSpatialFireAudio()
        {
            if (_fireAudio != null || AudioDirector.Instance == null || AudioDirector.Instance.FireCrackleLoopClip == null)
                return;
            _fireAudio = GetComponent<AudioSource>();
            if (_fireAudio == null)
                _fireAudio = gameObject.AddComponent<AudioSource>();
            _fireAudio.clip = AudioDirector.Instance.FireCrackleLoopClip;
            _fireAudio.loop = true;
            _fireAudio.playOnAwake = false;
            _fireAudio.spatialBlend = 1.0f;
            _fireAudio.rolloffMode = AudioRolloffMode.Linear;
            _fireAudio.minDistance = 2.2f;
            _fireAudio.maxDistance = 15.5f;
            _fireAudio.dopplerLevel = 0f;
            _fireAudio.priority = 192;
            _fireAudio.pitch = 0.90f + ((_seed % 1.0f) * 0.22f);
            _fireAudio.time = (_seed * 0.73f) % Mathf.Max(0.2f, _fireAudio.clip.length);
            _fireAudio.volume = 0f;
            if (isActiveAndEnabled) _fireAudio.Play();
        }

        public void ConfigureLightBudget(int index, bool alwaysRealtime)
        {
            brazierIndex = index;
            alwaysKeepRealtimeLight = alwaysRealtime;
        }

        public void SetPhase2Inferno(bool active)
        {
            _phase2 = active;
        }

        private void Update()
        {
            if (_fireAudio == null && AudioDirector.Instance != null && AudioDirector.Instance.FireCrackleLoopClip != null)
                SetupSpatialFireAudio();

            if (_fireAudio != null)
            {
                bool paused = Time.timeScale < 0.05f || (AudioDirector.Instance != null && AudioDirector.Instance.IsPausedAudio);
                float sfxVol = AudioDirector.Instance != null ? AudioDirector.Instance.SfxVolume : 0.85f;
                float targetVol = paused ? 0f : sfxVol * (_phase2 ? 0.34f : 0.20f);
                _fireAudio.volume = Mathf.MoveTowards(_fireAudio.volume, targetVol, 1.4f * Time.unscaledDeltaTime);
                _fireAudio.pitch = Mathf.Lerp(_fireAudio.pitch, (_phase2 ? 1.08f : 0.96f) + ((_seed % 1.0f) * 0.14f), 2.5f * Time.unscaledDeltaTime);
                if (!paused && !_fireAudio.isPlaying && isActiveAndEnabled)
                    _fireAudio.Play();
            }

            if (_light == null) return;

            int preset = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.PresetIndex : 0;
            bool allowLight = preset >= 2 || alwaysKeepRealtimeLight || (preset == 1 && (brazierIndex % 2 == 0));
            if (_light.enabled != allowLight)
                _light.enabled = allowLight;
            if (!allowLight)
                return;

            float t = Time.time * (_phase2 ? flickerSpeed * 1.45f : flickerSpeed);
            float n1 = Mathf.PerlinNoise(_seed, t);
            float n2 = Mathf.PerlinNoise(_seed + 31.4f, t * 1.9f);
            float wave = 0.78f + 0.38f * n1 + 0.14f * (n2 - 0.5f);

            float targetBase = _phase2 ? phase2Intensity : baseIntensity;
            _light.intensity = targetBase * wave;
            _light.color = Color.Lerp(_light.color, _phase2 ? phase2Color : phase1Color, 1f - Mathf.Exp(-4f * Time.deltaTime));
            transform.localPosition = _baseLocalPos + new Vector3((n1 - 0.5f) * 0.09f, (n2 - 0.5f) * 0.07f, (n2 - 0.5f) * 0.09f);
        }
    }
}


using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Environment
{
    /// <summary>
    /// Applies spherical per-layer camera distance culling for small and medium arena props
    /// so Intel UHD 620 skips tiny distant scatter beyond 35m on 60FPS Performance.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ArenaDistanceCulling : MonoBehaviour
    {
        public const int SmallPropsLayer = 8;
        public const int MediumPropsLayer = 9;

        private Camera _cam;
        private bool _subscribed;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
        }

        private void OnEnable()
        {
            TrySubscribe();
            ApplyCullDistances();
        }

        private void Start()
        {
            TrySubscribe();
            ApplyCullDistances();
        }

        private void OnDestroy()
        {
            if (_subscribed && GraphicsSettingsManager.Instance != null)
                GraphicsSettingsManager.Instance.OnSettingsChanged -= ApplyCullDistances;
        }

        private void TrySubscribe()
        {
            if (!_subscribed && GraphicsSettingsManager.Instance != null)
            {
                GraphicsSettingsManager.Instance.OnSettingsChanged += ApplyCullDistances;
                _subscribed = true;
            }
        }

        public void ApplyCullDistances()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam == null) return;

            int preset = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.PresetIndex : 0;
            float[] distances = new float[32];
            if (preset == 0)
            {
                distances[SmallPropsLayer] = 35f;
                distances[MediumPropsLayer] = 52f;
            }
            else if (preset == 1)
            {
                distances[SmallPropsLayer] = 55f;
                distances[MediumPropsLayer] = 85f;
            }
            else
            {
                distances[SmallPropsLayer] = 95f;
                distances[MediumPropsLayer] = 155f;
            }

            _cam.layerCullDistances = distances;
            _cam.layerCullSpherical = true;
        }
    }
}


using System;
using System.Collections;
using System.IO;
using Colosseum.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Combat
{
    /// <summary>
    /// 3D Free Inspect & Photo Mode camera controller.
    /// Supports WASD+Q/E fly-cam, [H] HUD toggle, [F12]/[P] PNG screenshot capture,
    /// and [C] live Sun/Fog/FOV sliders with full original state restore on exit.
    /// </summary>
    public class FreeInspectCameraController : MonoBehaviour
    {
        private static readonly int DetailNormalMapId = Shader.PropertyToID("_DetailNormalMap");
        private static readonly int DetailNormalScaleId = Shader.PropertyToID("_DetailNormalMapScale");
        private static readonly int DetailAlbedoScaleId = Shader.PropertyToID("_DetailAlbedoMap");

        [SerializeField] private Camera mainUnityCamera;
        [SerializeField] private CinemachineBrain cinemachineBrain;
        [SerializeField] private Light directionalSunLight;
        [SerializeField] private float flySpeed = 14.0f;
        [SerializeField] private float fastMultiplier = 2.2f;

        [Header("Free View High-Detail Layer (Inactive in Gameplay)")]
        [SerializeField] private GameObject freeViewDetailRoot;
        [SerializeField] private GameObject[] freeViewDetailGroups;
        [SerializeField] private Material[] arenaMicroDetailMaterials;
        [SerializeField] private Texture2D microDetailNormalMap;

        private float _inspectFpsSmooth = 60f;
        private bool _subscribedGfx;

        private bool _active;
        private Vector3 _savedPos;
        private Quaternion _savedRot;
        private float _savedFov = 60f;
        private float _yaw;
        private float _pitch;
        private float _fov = 56f;

        // Photo Mode state
        private bool _hidePhotoUi;
        private bool _showSlidersPanel;
        private bool _capturingScreenshot;
        private string _toastMessage = "";
        private float _toastTimer;

        private Quaternion _savedSunRot;
        private bool _hasSavedSun;
        private float _photoSunPitch = 24f;
        private float _photoSunYaw = -38f;
        private bool _savedFogEnabled;
        private FogMode _savedFogMode;
        private float _savedFogStart;
        private float _savedFogEnd;
        private float _savedFogDensity;
        private float _photoFogScale = 1.0f;

        private GUIStyle _hintStyle;
        private GUIStyle _panelTitleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _toastStyle;

        public bool IsInspecting => _active;

        private void OnEnable()
        {
            TrySubscribeGfx();
            RefreshFreeViewDetailLayer();
        }

        private void Start()
        {
            TrySubscribeGfx();
            RefreshFreeViewDetailLayer();
        }

        private void TrySubscribeGfx()
        {
            if (!_subscribedGfx && GraphicsSettingsManager.Instance != null)
            {
                GraphicsSettingsManager.Instance.OnSettingsChanged += RefreshFreeViewDetailLayer;
                _subscribedGfx = true;
            }
        }

        public void RefreshFreeViewDetailLayer()
        {
            bool presetAllows = GraphicsSettingsManager.Instance != null && GraphicsSettingsManager.Instance.IsBalancedOrUltra;
            SetFreeViewDetailState(_active || presetAllows);
        }

        public void EnterInspectMode()
        {
            if (mainUnityCamera == null) mainUnityCamera = Camera.main;
            if (mainUnityCamera == null) return;
            if (cinemachineBrain == null) cinemachineBrain = mainUnityCamera.GetComponent<CinemachineBrain>();
            if (directionalSunLight == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional) { directionalSunLight = lights[i]; break; }
                }
            }

            _savedPos = mainUnityCamera.transform.position;
            _savedRot = mainUnityCamera.transform.rotation;
            _savedFov = mainUnityCamera.fieldOfView;

            Vector3 eul = mainUnityCamera.transform.eulerAngles;
            _yaw = eul.y;
            _pitch = eul.x > 180f ? eul.x - 360f : eul.x;
            _fov = _savedFov;

            // Snapshot lighting & fog so Photo Mode sliders restore 100% cleanly on exit
            _hasSavedSun = directionalSunLight != null;
            if (_hasSavedSun)
            {
                _savedSunRot = directionalSunLight.transform.rotation;
                Vector3 se = _savedSunRot.eulerAngles;
                _photoSunPitch = se.x > 180f ? se.x - 360f : se.x;
                _photoSunYaw = se.y;
            }
            _savedFogEnabled = RenderSettings.fog;
            _savedFogMode = RenderSettings.fogMode;
            _savedFogStart = RenderSettings.fogStartDistance;
            _savedFogEnd = RenderSettings.fogEndDistance;
            _savedFogDensity = RenderSettings.fogDensity;
            _photoFogScale = 1.0f;

            _hidePhotoUi = false;
            _showSlidersPanel = false;
            _toastTimer = 0f;

            if (cinemachineBrain != null) cinemachineBrain.enabled = false;
            _active = true;
            _inspectFpsSmooth = 60f;
            SetFreeViewDetailState(true);
            GraphicsSettingsManager.EnsureInstance().SetInspectQualityOverride(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void ExitInspectMode()
        {
            if (!_active) return;
            _active = false;
            RestorePhotoLightingAndFog();
            GraphicsSettingsManager.EnsureInstance().SetInspectQualityOverride(false);
            RefreshFreeViewDetailLayer();
            if (mainUnityCamera != null)
            {
                mainUnityCamera.transform.SetPositionAndRotation(_savedPos, _savedRot);
                mainUnityCamera.fieldOfView = _savedFov;
            }
            if (cinemachineBrain != null) cinemachineBrain.enabled = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            if (_subscribedGfx && GraphicsSettingsManager.Instance != null)
                GraphicsSettingsManager.Instance.OnSettingsChanged -= RefreshFreeViewDetailLayer;
            RestorePhotoLightingAndFog();
            SetFreeViewDetailState(false);
        }

        private void RestorePhotoLightingAndFog()
        {
            if (_hasSavedSun && directionalSunLight != null)
                directionalSunLight.transform.rotation = _savedSunRot;
            if (_savedFogStart > 0f || _savedFogEnd > 0f || _savedFogDensity > 0f)
            {
                RenderSettings.fog = _savedFogEnabled;
                RenderSettings.fogMode = _savedFogMode;
                RenderSettings.fogStartDistance = _savedFogStart;
                RenderSettings.fogEndDistance = _savedFogEnd;
                RenderSettings.fogDensity = _savedFogDensity;
            }
        }

        private void ApplyPhotoLightingAndFog()
        {
            if (_hasSavedSun && directionalSunLight != null)
                directionalSunLight.transform.rotation = Quaternion.Euler(_photoSunPitch, _photoSunYaw, 0f);

            RenderSettings.fog = _photoFogScale > 0.02f;
            if (_savedFogMode == FogMode.Linear)
            {
                float inv = 1f / Mathf.Max(0.15f, _photoFogScale);
                RenderSettings.fogStartDistance = _savedFogStart * inv;
                RenderSettings.fogEndDistance = Mathf.Max(RenderSettings.fogStartDistance + 20f, _savedFogEnd * inv);
            }
            else
            {
                RenderSettings.fogDensity = _savedFogDensity * _photoFogScale;
            }
        }

        private void SetFreeViewDetailState(bool active)
        {
            if (freeViewDetailRoot != null)
                freeViewDetailRoot.SetActive(active);

            if (freeViewDetailGroups != null)
            {
                for (int i = 0; i < freeViewDetailGroups.Length; i++)
                {
                    if (freeViewDetailGroups[i] != null)
                        freeViewDetailGroups[i].SetActive(active);
                }
            }

            if (arenaMicroDetailMaterials != null)
            {
                for (int i = 0; i < arenaMicroDetailMaterials.Length; i++)
                {
                    Material mat = arenaMicroDetailMaterials[i];
                    if (mat == null) continue;
                    if (active && microDetailNormalMap != null)
                    {
                        mat.EnableKeyword("_DETAIL_MULX2");
                        mat.SetTexture(DetailNormalMapId, microDetailNormalMap);
                        mat.SetFloat(DetailNormalScaleId, 0.24f);
                        mat.SetTextureScale(DetailAlbedoScaleId, new Vector2(8f, 8f));
                    }
                    else
                    {
                        mat.SetFloat(DetailNormalScaleId, 0f);
                        mat.DisableKeyword("_DETAIL_MULX2");
                    }
                }
            }
        }

        private void TriggerPhotoCapture()
        {
            if (_capturingScreenshot) return;
            StartCoroutine(CapturePhotoRoutine());
        }

        private IEnumerator CapturePhotoRoutine()
        {
            _capturingScreenshot = true;
            yield return new WaitForEndOfFrame();

            string projectParent = Directory.GetParent(Application.dataPath)?.FullName ?? Application.persistentDataPath;
            string shotDir = Path.Combine(projectParent, "Screenshots");
            Directory.CreateDirectory(shotDir);
            string fileName = $"ColosseumPhoto_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string fullPath = Path.Combine(shotDir, fileName);

            ScreenCapture.CaptureScreenshot(fullPath);
            yield return null;

            _capturingScreenshot = false;
            _toastMessage = $"SAVED SCREENSHOT :  Screenshots/{fileName}";
            _toastTimer = 2.8f;
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
        }

        private void Update()
        {
            if (!_active || mainUnityCamera == null) return;

            float dt = Time.unscaledDeltaTime;
            if (_toastTimer > 0f) _toastTimer = Mathf.Max(0f, _toastTimer - dt);

            if (Keyboard.current != null)
            {
                if (Keyboard.current.hKey.wasPressedThisFrame)
                {
                    _hidePhotoUi = !_hidePhotoUi;
                    if (_hidePhotoUi && _showSlidersPanel)
                    {
                        _showSlidersPanel = false;
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                }
                if (Keyboard.current.cKey.wasPressedThisFrame)
                {
                    _showSlidersPanel = !_showSlidersPanel;
                    if (_showSlidersPanel) _hidePhotoUi = false;
                    Cursor.lockState = _showSlidersPanel ? CursorLockMode.None : CursorLockMode.Locked;
                    Cursor.visible = _showSlidersPanel;
                }
                if (Keyboard.current.f12Key.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame)
                {
                    TriggerPhotoCapture();
                }
            }

            if (!_showSlidersPanel && Mouse.current != null)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                _yaw += delta.x * 0.14f;
                _pitch = Mathf.Clamp(_pitch - delta.y * 0.14f, -84f, 84f);

                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    _fov = Mathf.Clamp(_fov - Mathf.Sign(scroll) * 3.5f, 22f, 82f);
            }
            if (Gamepad.current != null)
            {
                Vector2 rs = Gamepad.current.rightStick.ReadValue();
                _yaw += rs.x * 120f * dt;
                _pitch = Mathf.Clamp(_pitch - rs.y * 95f * dt, -84f, 84f);
            }

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 move = Vector3.zero;
            bool boost = false;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed) move += rot * Vector3.forward;
                if (Keyboard.current.sKey.isPressed) move += rot * Vector3.back;
                if (Keyboard.current.dKey.isPressed) move += rot * Vector3.right;
                if (Keyboard.current.aKey.isPressed) move += rot * Vector3.left;
                if (Keyboard.current.eKey.isPressed) move += Vector3.up;
                if (Keyboard.current.qKey.isPressed) move += Vector3.down;
                boost = Keyboard.current.leftShiftKey.isPressed;
            }
            if (Gamepad.current != null)
            {
                Vector2 ls = Gamepad.current.leftStick.ReadValue();
                move += (rot * Vector3.forward) * ls.y + (rot * Vector3.right) * ls.x;
            }

            if (move.sqrMagnitude > 1f) move.Normalize();
            float spd = flySpeed * (boost ? fastMultiplier : 1f);
            Vector3 nextPos = mainUnityCamera.transform.position + move * (spd * dt);
            nextPos.y = Mathf.Clamp(nextPos.y, -45f, 140f);
            Vector2 flat = new Vector2(nextPos.x, nextPos.z);
            if (flat.magnitude > 210f)
            {
                flat = flat.normalized * 210f;
                nextPos.x = flat.x;
                nextPos.z = flat.y;
            }

            mainUnityCamera.transform.SetPositionAndRotation(nextPos, rot);
            mainUnityCamera.fieldOfView = Mathf.Lerp(mainUnityCamera.fieldOfView, _fov, 1f - Mathf.Exp(-14f * dt));

            // Simple LOD guard if inspect FPS dips under 30 FPS
            if (dt > 0.0005f && freeViewDetailGroups != null)
            {
                float instFps = 1f / dt;
                _inspectFpsSmooth = Mathf.Lerp(_inspectFpsSmooth, instFps, 0.1f);
                bool cullFar = _inspectFpsSmooth < 30f;
                bool showAll = _inspectFpsSmooth >= 36f;
                if (cullFar || showAll)
                {
                    for (int i = 0; i < freeViewDetailGroups.Length; i++)
                    {
                        GameObject grp = freeViewDetailGroups[i];
                        if (grp == null) continue;
                        if (showAll)
                        {
                            if (!grp.activeSelf) grp.SetActive(true);
                        }
                        else
                        {
                            Renderer r = grp.GetComponent<Renderer>();
                            float d = r != null ? Vector3.Distance(nextPos, r.bounds.ClosestPoint(nextPos)) : Vector3.Distance(nextPos, grp.transform.position);
                            bool want = d <= 44f;
                            if (grp.activeSelf != want) grp.SetActive(want);
                        }
                    }
                }
            }
        }

        private void OnGUI()
        {
            if (!_active || _capturingScreenshot) return;

            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerCenter };
                _hintStyle.normal.textColor = new Color(0.95f, 0.88f, 0.72f, 0.90f);
                _panelTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _panelTitleStyle.normal.textColor = new Color(1.0f, 0.88f, 0.56f, 0.96f);
                _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
                _labelStyle.normal.textColor = new Color(0.92f, 0.88f, 0.80f, 0.94f);
                _toastStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
                _toastStyle.normal.textColor = new Color(1.0f, 0.90f, 0.54f, 0.96f);
            }

            if (_toastTimer > 0f)
            {
                Rect tr = new Rect(0f, 26f, Screen.width, 30f);
                GUI.color = new Color(0f, 0f, 0f, 0.72f);
                GUI.Label(new Rect(tr.x + 1f, tr.y + 1f, tr.width, tr.height), _toastMessage, _toastStyle);
                GUI.color = Color.white;
                GUI.Label(tr, _toastMessage, _toastStyle);
            }

            if (_hidePhotoUi) return;

            if (_showSlidersPanel)
            {
                Rect box = new Rect(22f, 24f, 296f, 276f);
                GUI.color = new Color(0.08f, 0.075f, 0.058f, 0.88f);
                GUI.DrawTexture(box, Texture2D.whiteTexture);
                GUI.color = new Color(0.68f, 0.58f, 0.34f, 0.80f);
                GUI.DrawTexture(new Rect(box.x, box.y, box.width, 1.5f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(box.x, box.yMax - 1.5f, box.width, 1.5f), Texture2D.whiteTexture);
                GUI.color = Color.white;

                float y = 34f;
                GUI.Label(new Rect(34f, y, 272f, 24f), "PHOTO MODE  |  SYSTEM", _panelTitleStyle);
                y += 28f;
                GUI.color = new Color(0.62f, 0.52f, 0.32f, 0.55f);
                GUI.DrawTexture(new Rect(36f, y, 268f, 1f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                y += 8f;

                GUI.Label(new Rect(36f, y, 264f, 20f), $"Sun Pitch :  {_photoSunPitch:0.0} deg", _labelStyle);
                y += 20f;
                float nextPitch = GUI.HorizontalSlider(new Rect(36f, y, 264f, 18f), _photoSunPitch, 8f, 75f);
                y += 24f;

                GUI.Label(new Rect(36f, y, 264f, 20f), $"Sun Yaw :  {_photoSunYaw:0.0} deg", _labelStyle);
                y += 20f;
                float nextYaw = GUI.HorizontalSlider(new Rect(36f, y, 264f, 18f), _photoSunYaw, -180f, 180f);
                y += 24f;

                GUI.Label(new Rect(36f, y, 264f, 20f), $"Fog Density :  {_photoFogScale:0.00}x", _labelStyle);
                y += 20f;
                float nextFog = GUI.HorizontalSlider(new Rect(36f, y, 264f, 18f), _photoFogScale, 0f, 2.5f);
                y += 24f;

                GUI.Label(new Rect(36f, y, 264f, 20f), $"Camera FOV :  {_fov:0.0}", _labelStyle);
                y += 20f;
                _fov = GUI.HorizontalSlider(new Rect(36f, y, 264f, 18f), _fov, 22f, 82f);
                y += 28f;

                if (Mathf.Abs(nextPitch - _photoSunPitch) > 0.01f || Mathf.Abs(nextYaw - _photoSunYaw) > 0.01f || Mathf.Abs(nextFog - _photoFogScale) > 0.005f)
                {
                    _photoSunPitch = nextPitch;
                    _photoSunYaw = nextYaw;
                    _photoFogScale = nextFog;
                    ApplyPhotoLightingAndFog();
                }

                GUI.backgroundColor = new Color(0.18f, 0.16f, 0.12f, 0.92f);
                if (GUI.Button(new Rect(36f, y, 126f, 28f), "Capture [F12]"))
                    TriggerPhotoCapture();
                if (GUI.Button(new Rect(174f, y, 126f, 28f), "Reset Look"))
                {
                    RestorePhotoLightingAndFog();
                    if (_hasSavedSun)
                    {
                        Vector3 se = _savedSunRot.eulerAngles;
                        _photoSunPitch = se.x > 180f ? se.x - 360f : se.x;
                        _photoSunYaw = se.y;
                    }
                    _photoFogScale = 1.0f;
                    _fov = _savedFov;
                }
                GUI.backgroundColor = Color.white;
            }

            string hint = "PHOTO & FREE VIEW   |   WASD + Q/E : Fly   |   Shift : Fast   |   Scroll : FOV   |   [C] Sliders   |   [H] Hide UI   |   [F12/P] Capture   |   ESC : Exit";
            Rect bar = new Rect(0f, Screen.height - 40f, Screen.width, 32f);
            GUI.color = new Color(0.06f, 0.055f, 0.042f, 0.74f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.62f, 0.52f, 0.32f, 0.62f);
            GUI.DrawTexture(new Rect(0f, bar.y, Screen.width, 1f), Texture2D.whiteTexture);
            Rect r = new Rect(0f, Screen.height - 36f, Screen.width, 24f);
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), hint, _hintStyle);
            GUI.color = Color.white;
            GUI.Label(r, hint, _hintStyle);
        }
    }
}

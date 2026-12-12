using Colosseum.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Borderless Elden Ring menu row interaction: fades a soft tapered golden highlight bar,
    /// brightens serif text (plus &lt; &gt; chevrons), syncs EventSystem selection on pointer hover
    /// (preventing double-highlight), plays subtle hover SFX, and supports Left/Right cycling on settings rows.
    /// </summary>
    public class EldenUiRowHighlight : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IMoveHandler
    {
        [SerializeField] private Image highlightImage;
        [SerializeField] private TextMeshProUGUI primaryLabel;
        [SerializeField] private TextMeshProUGUI valueLabel;
        [SerializeField] private TextMeshProUGUI leftChevron;
        [SerializeField] private TextMeshProUGUI rightChevron;
        [SerializeField] private Color normalTextColor = new Color(0.78f, 0.74f, 0.64f, 0.94f);
        [SerializeField] private Color focusedTextColor = new Color(0.98f, 0.94f, 0.84f, 1.0f);
        [SerializeField] private float focusedHighlightAlpha = 0.86f;
        [SerializeField] private bool startHighlighted;

        private bool _hovered;
        private bool _selected;
        private float _blend;
        private float _enabledTime;
        private Button _button;

        public void Configure(
            Image highlight,
            TextMeshProUGUI primary,
            TextMeshProUGUI value = null,
            TextMeshProUGUI leftChev = null,
            TextMeshProUGUI rightChev = null,
            bool startActive = false)
        {
            highlightImage = highlight;
            primaryLabel = primary;
            valueLabel = value;
            leftChevron = leftChev;
            rightChevron = rightChev;
            startHighlighted = startActive;
            _blend = startActive ? 1f : 0f;
            ApplyVisuals(_blend);
        }

        private void Awake()
        {
            _button = GetComponent<Button>();
        }

        private void OnEnable()
        {
            if (_button == null) _button = GetComponent<Button>();
            _hovered = false;
            _enabledTime = Time.unscaledTime;
            bool isCurrentEs = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            _selected = isCurrentEs || (startHighlighted && (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null));
            _blend = _selected ? 1f : 0f;
            ApplyVisuals(_blend);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
            {
                EventSystem.current.SetSelectedGameObject(gameObject);
            }
            else
            {
                TryPlayHoverAudio();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
        }

        public void OnSelect(BaseEventData eventData)
        {
            bool wasFocused = _selected || _hovered;
            _selected = true;
            if (!wasFocused)
                TryPlayHoverAudio();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _selected = false;
        }

        public void OnMove(AxisEventData eventData)
        {
            bool isValueCycleRow = leftChevron != null && rightChevron != null;
            if (!isValueCycleRow) return;

            if (eventData.moveDir == MoveDirection.Left || eventData.moveDir == MoveDirection.Right)
            {
                if (_button != null && _button.interactable)
                    _button.onClick.Invoke();
                eventData.Use();
            }
        }

        public void ForceFocusVisual(bool active)
        {
            _selected = active;
            _blend = active ? 1f : 0f;
            ApplyVisuals(_blend);
        }

        private void TryPlayHoverAudio()
        {
            if (Time.unscaledTime - _enabledTime < 0.08f) return;
            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlayUiHover();
        }

        private void Update()
        {
            if (_selected && EventSystem.current != null)
            {
                GameObject cur = EventSystem.current.currentSelectedGameObject;
                if (cur != null && cur != gameObject)
                    _selected = false;
            }

            float target = (_hovered || _selected) ? 1f : 0f;
            if (Mathf.Abs(_blend - target) > 0.002f)
            {
                _blend = Mathf.MoveTowards(_blend, target, 9.5f * Time.unscaledDeltaTime);
                ApplyVisuals(_blend);
            }
        }

        private void ApplyVisuals(float u)
        {
            if (highlightImage != null)
            {
                Color hc = highlightImage.color;
                hc.a = focusedHighlightAlpha * u;
                highlightImage.color = hc;
            }
            Color tc = Color.Lerp(normalTextColor, focusedTextColor, u);
            if (primaryLabel != null) primaryLabel.color = tc;
            if (valueLabel != null) valueLabel.color = tc;
            if (leftChevron != null)
            {
                Color cc = focusedTextColor;
                cc.a = u * 0.92f;
                leftChevron.color = cc;
            }
            if (rightChevron != null)
            {
                Color cc = focusedTextColor;
                cc.a = u * 0.92f;
                rightChevron.color = cc;
            }
        }
    }
}

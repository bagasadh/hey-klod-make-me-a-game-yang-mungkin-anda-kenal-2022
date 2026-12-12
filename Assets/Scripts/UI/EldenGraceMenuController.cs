using Colosseum.Combat;
using Colosseum.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Feathered left-sidebar Site of Grace menu (Elden Ring Ref #2).
    /// Offers real post-victory actions while keeping the live golden Site of Grace visible on the right.
    /// </summary>
    public class EldenGraceMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Selectable defaultSelection;
        [SerializeField] private TextMeshProUGUI locationTitleText;
        [SerializeField] private TextMeshProUGUI statusHintText;

        private ColosseumMatchManager _matchManager;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        public void Configure(
            GameObject root,
            Selectable firstBtn,
            TextMeshProUGUI titleText,
            TextMeshProUGUI hintText)
        {
            panelRoot = root;
            defaultSelection = firstBtn;
            locationTitleText = titleText;
            statusHintText = hintText;
        }

        private void Awake()
        {
            _matchManager = FindFirstObjectByType<ColosseumMatchManager>();
            if (panelRoot != null) panelRoot.SetActive(false);
            _isOpen = false;
        }

        public void OpenMenu(ColosseumMatchManager manager)
        {
            _matchManager = manager != null ? manager : _matchManager;
            _isOpen = true;
            if (panelRoot != null) panelRoot.SetActive(true);
            if (locationTitleText != null) locationTitleText.text = "Enir-Ilim Colosseum";
            if (statusHintText != null) statusHintText.text = "Rest at the Site of Grace, rechallenge Asterion, or inspect the arena.";
            if (defaultSelection != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(defaultSelection.gameObject);
        }

        public void CloseMenu()
        {
            _isOpen = false;
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public void OnRestAndRestoreClicked()
        {
            if (_matchManager != null)
                _matchManager.PerformGraceRestAction();
            if (statusHintText != null)
                statusHintText.text = "Vitality, stamina, and Flasks of Crimson Tears fully restored.";
        }

        public void OnRechallengeClicked()
        {
            CloseMenu();
            if (_matchManager != null)
                _matchManager.RechallengeFromGrace();
        }

        public void OnPhotoModeClicked()
        {
            CloseMenu();
            if (_matchManager != null)
                _matchManager.EnterFreeInspectFromGrace();
        }

        public void OnReturnToTitleClicked()
        {
            CloseMenu();
            if (_matchManager != null)
                _matchManager.ReturnToMainMenu();
        }

        public void OnLeaveClicked()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            CloseMenu();
            if (_matchManager != null)
                _matchManager.CloseGraceMenuToRoam();
        }
    }
}


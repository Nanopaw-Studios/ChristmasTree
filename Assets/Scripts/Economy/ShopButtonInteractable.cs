using System;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Economy
{
    public class ShopButtonInteractable : MonoBehaviour, IClickInteractable
    {
        [SerializeField] private string promptText = "[LMB / E] Select";
        [SerializeField] private Button uiButton;
        [SerializeField] private BoxCollider boxCollider;

        private Action _onClickAction;

        public string PromptText => promptText;
        public bool CanInteract => isActiveAndEnabled && gameObject.activeInHierarchy && (uiButton == null || uiButton.interactable);

        public void Configure(string prompt, Action onClick)
        {
            promptText = prompt;
            _onClickAction = onClick;

            if (uiButton == null)
                uiButton = GetComponent<Button>();

            if (uiButton != null)
            {
                uiButton.onClick.RemoveAllListeners();
                uiButton.onClick.AddListener(InvokeClick);
            }

            SyncColliderSize();
        }

        public void SetPrompt(string prompt)
        {
            promptText = prompt;
        }

        public void SetInteractable(bool interactable)
        {
            if (uiButton != null)
                uiButton.interactable = interactable;
            if (boxCollider != null)
                boxCollider.enabled = interactable;
        }

        public void OnInteract()
        {
            if (!CanInteract)
                return;
            InvokeClick();
        }

        private void InvokeClick()
        {
            _onClickAction?.Invoke();
        }

        public void SyncColliderSize()
        {
            if (boxCollider == null)
                boxCollider = GetComponent<BoxCollider>();
            if (boxCollider == null)
                boxCollider = gameObject.AddComponent<BoxCollider>();

            if (transform is RectTransform rt)
            {
                Vector2 size = rt.rect.size;
                if (size.x < 10f) size.x = 200f;
                if (size.y < 10f) size.y = 60f;
                Vector2 center = rt.rect.center;
                boxCollider.size = new Vector3(size.x, size.y, 4f);
                boxCollider.center = new Vector3(center.x, center.y, -2f);
                boxCollider.isTrigger = true;
            }
        }
    }
}

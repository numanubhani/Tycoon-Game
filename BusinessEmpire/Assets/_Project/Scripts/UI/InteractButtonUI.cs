using BusinessEmpire.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BusinessEmpire.UI
{
    /// <summary>
    /// On-screen Interact button. Only visible when there is something to do,
    /// and its label says what ("Pick up", "Drop"...).
    /// </summary>
    public class InteractButtonUI : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] Text label;

        PlayerInteractor interactor;

        void Start()
        {
            interactor = FindAnyObjectByType<PlayerInteractor>();
            if (button != null) button.onClick.AddListener(OnClicked);
            if (interactor != null) interactor.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (interactor != null) interactor.Changed -= Refresh;
        }

        void Update()
        {
            // Hidden while the interactor is switched off (e.g. while driving).
            if (interactor != null && button != null && !interactor.isActiveAndEnabled)
            {
                if (button.gameObject.activeSelf) button.gameObject.SetActive(false);
                return;
            }
            if (interactor != null && button != null && !button.gameObject.activeSelf && interactor.CanAct) Refresh();

            // Keep the label live (e.g. "Restock Milk 1L (+8)" changes as the shelf fills).
            if (interactor != null && label != null && button != null && button.gameObject.activeSelf)
                label.text = interactor.ActionLabel;
        }

        void OnClicked()
        {
            if (interactor != null) interactor.TryInteract();
        }

        void Refresh()
        {
            bool show = interactor != null && interactor.isActiveAndEnabled && interactor.CanAct;
            if (button != null) button.gameObject.SetActive(show);
            if (label != null && show) label.text = interactor.ActionLabel;
        }
    }
}

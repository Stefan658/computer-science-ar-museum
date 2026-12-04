using Iara.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Iara.Presentation
{
    public sealed class NavigationPanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text status;
        [SerializeField] private Button museumButton;
        [SerializeField] private bool bootstrap;
        private SceneNavigationCoordinator navigation;
        public Button MuseumButton => museumButton;
        public void Configure(TMP_Text label, Button button, bool entry) { status = label; museumButton = button; bootstrap = entry; }
        private void Start()
        {
            UiGestureGuard.Attach(museumButton);
            navigation = SceneNavigationCoordinator.Instance;
            museumButton.onClick.AddListener(ReturnToMuseum);
            if (navigation != null) navigation.Changed += Refresh;
            Refresh();
        }
        private void ReturnToMuseum() { navigation?.OpenMuseum(); }
        private void Refresh()
        {
            status.text = navigation != null ? navigation.Status : "Open Bootstrap to use museum navigation. Diagnostic inspection remains available.";
            museumButton.interactable = navigation != null && (bootstrap
                ? navigation.State == NavigationState.Error && !navigation.IsBusy : navigation.CanReturn);
        }
        private void OnDestroy()
        {
            museumButton.onClick.RemoveListener(ReturnToMuseum);
            if (navigation != null) navigation.Changed -= Refresh;
        }
    }
}

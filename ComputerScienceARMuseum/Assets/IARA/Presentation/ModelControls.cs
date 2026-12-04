using Iara.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Iara.Presentation
{
    public sealed class ModelControls : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour interactionSource;
        [SerializeField] private Button reset;
        [SerializeField] private TMP_Text modelLabel;
        private IExhibitInteraction source;
        public Button ResetButton => reset;
        public TMP_Text ModelLabel => modelLabel;
        public void Configure(MonoBehaviour value, Button button, TMP_Text label) { interactionSource = value; reset = button; modelLabel = label; }
        private void OnEnable()
        {
            UiGestureGuard.Attach(reset);
            source = interactionSource as IExhibitInteraction;
            if (source != null) source.StatusChanged += Refresh;
            if (reset != null) reset.onClick.AddListener(ResetModel);
            Refresh();
        }
        private void ResetModel() { if (source != null && source.CanReset) source.ResetTransform(); }
        private void Refresh()
        {
            if (reset != null) reset.interactable = source != null && source.CanReset;
            if (modelLabel != null) modelLabel.text = (source?.ModelLabel ?? "Model unavailable") + "\nSwipe to rotate / pinch to zoom / Reset restores the initial view.";
        }
        private void OnDisable()
        {
            if (source != null) source.StatusChanged -= Refresh;
            if (reset != null) reset.onClick.RemoveListener(ResetModel);
            source = null;
        }
    }
}

using System.Collections.Generic;
using Iara.Application;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Iara.Presentation
{
    public sealed class ModelGestureInput : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour interactionSource;
        [SerializeField, Min(1)] private float degreesPerScreen = 180;
        private IExhibitInteraction source;
        private readonly ModelGestureState gesture = new ModelGestureState();
        private readonly List<RaycastResult> hits = new List<RaycastResult>(16);
        private EventSystem uiSystem;
        private PointerEventData pointer;
        private int revision = -1;
        public void Configure(MonoBehaviour value) { interactionSource = value; }
        private void OnEnable() { source = interactionSource as IExhibitInteraction; revision = -1; gesture.Cancel(); }
        private void OnDisable() { gesture.Cancel(); source = null; hits.Clear(); }
        private void Update()
        {
            if (source == null) return;
            if (revision != source.InputRevision) { revision = source.InputRevision; gesture.Cancel(); }
            var touchscreen = Touchscreen.current;
            var first = default(GestureContact); var second = default(GestureContact); var count = 0;
            if (touchscreen != null)
                foreach (var touch in touchscreen.touches)
                {
                    if (!touch.press.isPressed) continue;
                    var position = touch.position.ReadValue();
                    if (count < 2)
                    {
                        var contact = new GestureContact(touch.touchId.ReadValue(), position, OverUi(position));
                        if (count == 0) first = contact; else second = contact;
                    }
                    count++;
                }
            var delta = gesture.Process(count, first, second, Screen.width, source.CanManipulate, degreesPerScreen);
            if (delta.Yaw != 0) source.Rotate(delta.Yaw);
            if (delta.ScaleRatio != 1) source.ScaleBy(delta.ScaleRatio);
        }
        public bool OverUi(Vector2 position)
        {
            var current = EventSystem.current;
            if (current == null) return true; // Missing UI arbitration fails closed.
            if (uiSystem != current) { uiSystem = current; pointer = new PointerEventData(current); }
            pointer.Reset(); pointer.position = position; hits.Clear();
            current.RaycastAll(pointer, hits);
            return hits.Count > 0;
        }
        private void OnApplicationFocus(bool focused) { if (!focused) gesture.Cancel(); }
        private void OnApplicationPause(bool paused) { if (paused) gesture.Cancel(); }
    }
}

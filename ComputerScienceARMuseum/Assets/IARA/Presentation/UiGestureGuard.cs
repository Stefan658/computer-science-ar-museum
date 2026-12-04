using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Iara.Presentation
{
    // Cancel a UI click if it becomes a drag or joins a multi-touch sequence.
    public sealed class UiGestureGuard : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler
    {
        private readonly List<PointerEventData> presses = new List<PointerEventData>(2);
        public static void Attach(Button button)
        { if (button != null && button.GetComponent<UiGestureGuard>() == null) button.gameObject.AddComponent<UiGestureGuard>(); }
        public void OnPointerDown(PointerEventData data)
        { if (!presses.Contains(data)) presses.Add(data); if (TouchCount() > 1) Cancel(data); }
        public void OnPointerUp(PointerEventData data) { presses.Remove(data); }
        public void OnBeginDrag(PointerEventData data) { Cancel(data); }
        public void OnDrag(PointerEventData data) { Cancel(data); }
        private void Update() { if (presses.Count > 0 && TouchCount() > 1) foreach (var press in presses) Cancel(press); }
        private void OnDisable() { foreach (var press in presses) Cancel(press); presses.Clear(); }
        private static void Cancel(PointerEventData data) { data.eligibleForClick = false; data.pointerClick = null; }
        private static int TouchCount()
        {
            var screen = Touchscreen.current; var count = 0;
            if (screen != null) foreach (var touch in screen.touches) if (touch.press.isPressed) count++;
            return count;
        }
    }
}

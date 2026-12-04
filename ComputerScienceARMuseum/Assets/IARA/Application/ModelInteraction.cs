using System;
using UnityEngine;

namespace Iara.Application
{
    public interface IExhibitInteraction : IArStatusSource
    {
        bool CanManipulate { get; }
        bool CanReset { get; }
        int InputRevision { get; }
        string ModelLabel { get; }
        void Rotate(float degrees);
        void ScaleBy(float ratio);
        void ResetTransform();
    }
    public sealed class ModelTransformState
    {
        public float Yaw { get; private set; }
        public float Scale { get; private set; } = 1;
        public float Minimum { get; }
        public float Maximum { get; }
        public ModelTransformState(float minimum = 0.5f, float maximum = 2)
        {
            if (!Finite(minimum) || !Finite(maximum) || minimum <= 0 || minimum > 1 || maximum < 1)
                throw new ArgumentOutOfRangeException(nameof(minimum), "Scale bounds must be finite, positive and contain 1.");
            Minimum = minimum; Maximum = maximum;
        }
        public void Rotate(float degrees) { if (Finite(degrees)) Yaw = Mathf.Repeat(Yaw + Mathf.Clamp(degrees, -360, 360), 360); }
        public void ScaleBy(float ratio)
        { if (Finite(ratio) && ratio > 0) Scale = Mathf.Clamp(Scale * Mathf.Clamp(ratio, 0.001f, 1000), Minimum, Maximum); }
        public void Reset() { Yaw = 0; Scale = 1; }
        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
    public readonly struct GestureContact
    {
        public readonly int Id;
        public readonly Vector2 Position;
        public readonly bool OverUi;
        public GestureContact(int id, Vector2 position, bool overUi = false) { Id = id; Position = position; OverUi = overUi; }
    }
    public readonly struct ModelGestureDelta
    {
        public readonly float Yaw, ScaleRatio;
        public ModelGestureDelta(float yaw, float ratio) { Yaw = yaw; ScaleRatio = ratio; }
    }
    // Contact ownership lasts until every finger releases. UI crossing cancels the sequence.
    public sealed class ModelGestureState
    {
        private int count, firstId, secondId;
        private Vector2 position;
        private float distance;
        private bool blocked;
        public void Cancel() { blocked = true; count = 0; }
        public ModelGestureDelta Process(int activeCount, GestureContact first, GestureContact second,
            float screenWidth, bool allowed, float degreesPerScreen = 180)
        {
            var none = new ModelGestureDelta(0, 1);
            if (activeCount == 0) { count = 0; blocked = false; return none; }
            if (!allowed || activeCount > 2 || first.OverUi || (activeCount == 2 && second.OverUi)) Cancel();
            if (blocked || screenWidth <= 0 || !Finite(first.Position) || (activeCount == 2 && !Finite(second.Position))) return none;
            var currentDistance = activeCount == 2 ? Vector2.Distance(first.Position, second.Position) : 0;
            if (count != activeCount || firstId != first.Id || (activeCount == 2 && secondId != second.Id))
            {
                count = activeCount; firstId = first.Id; secondId = second.Id;
                position = first.Position; distance = currentDistance; return none;
            }
            var yaw = activeCount == 1 ? (first.Position.x - position.x) / screenWidth * degreesPerScreen : 0;
            var ratio = activeCount == 2 && distance >= 2 && currentDistance >= 2 ? currentDistance / distance : 1;
            position = first.Position; distance = currentDistance;
            return new ModelGestureDelta(yaw, ratio);
        }
        private static bool Finite(Vector2 p) => !float.IsNaN(p.x) && !float.IsInfinity(p.x) && !float.IsNaN(p.y) && !float.IsInfinity(p.y);
    }
}

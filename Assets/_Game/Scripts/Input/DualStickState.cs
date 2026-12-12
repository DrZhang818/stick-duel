using System;
using System.Numerics;

namespace StickDuel.Input
{
    // 坐标原点在屏幕左下角。以半径为单位判定手势，布局和输入共用同一份几何数据。
    public sealed class DualStickState
    {
        public const float DeadZone = 0.20f;
        private const float ChargeThreshold = 0.55f;
        private const float TapTravel = 0.16f;

        private readonly Action<PlayerInputEdge> _emit;
        private readonly DoubleTap _taps = new();
        private int? _leftId;
        private int? _rightId;
        private bool _charging;
        private Vector2 _tapStart;

        public float Radius { get; private set; }
        public Vector2 LeftCenter { get; private set; }
        public Vector2 RightCenter { get; private set; }
        public Vector2 LeftOffset { get; private set; }
        public Vector2 RightOffset { get; private set; }
        public bool LeftActive => _leftId.HasValue;
        public bool RightActive => _rightId.HasValue;
        public Vector2 Aim { get; private set; } = Vector2.UnitX;
        public float Movement { get; private set; }

        public DualStickState(Action<PlayerInputEdge> emit)
        {
            _emit = emit;
        }

        public void SetLayout(float x, float y, float width, float height)
        {
            float radius = Math.Min(width * 0.14f, height * 0.16f);
            Vector2 left = new(x + radius * 1.48f, y + radius * 1.36f);
            Vector2 right = new(x + width - radius * 1.48f, left.Y);
            if (left == LeftCenter && right == RightCenter && radius == Radius)
                return;

            // 安全区变化时丢弃旧坐标系的手势，避免自动触发跳跃或双击。
            CancelAll();
            Radius = radius;
            LeftCenter = left;
            RightCenter = right;
        }

        public void Press(int id, Vector2 point, float time)
        {
            if (Radius <= 0 || id == _leftId || id == _rightId)
                return;

            if (!LeftActive && Vector2.Distance(point, LeftCenter) <= Radius)
                _leftId = id;
            else if (!RightActive && Vector2.Distance(point, RightCenter) <= Radius)
            {
                _rightId = id;
                _tapStart = point;
                _taps.Begin(time);
            }
            Move(id, point);
        }

        public void Move(int id, Vector2 point)
        {
            if (id == _leftId)
            {
                LeftOffset = Offset(point, LeftCenter);
                float x = LeftOffset.X;
                float y = LeftOffset.Y;
                Movement = Math.Sign(x) * Math.Max(0, Math.Abs(x) - DeadZone) / (1 - DeadZone);
                if (LeftOffset.Length() <= DeadZone)
                    EndCharge(PlayerInputEdge.CancelCharge);
                else if (!_charging && Math.Abs(y) >= ChargeThreshold && Math.Abs(y) > Math.Abs(x))
                {
                    _charging = true;
                    _emit(y > 0 ? PlayerInputEdge.BeginJump : PlayerInputEdge.BeginGuard);
                }
            }
            else if (id == _rightId)
            {
                RightOffset = Offset(point, RightCenter);
                if (Vector2.Distance(point, _tapStart) > TapTravel * Radius || RightOffset.Length() > DeadZone)
                    _taps.Cancel();
                if (RightOffset.Length() > DeadZone)
                    Aim = Vector2.Normalize(RightOffset);
            }
        }

        private Vector2 Offset(Vector2 point, Vector2 center)
        {
            Vector2 delta = point - center;
            return delta / Math.Max(Radius, delta.Length());
        }

        public void Release(int id, Vector2 point, float time)
        {
            // 最后一帧也可能包含位移，快速划动可能只有按下和抬起两次采样。
            Move(id, point);
            if (id == _leftId)
            {
                EndCharge(PlayerInputEdge.ReleaseCharge);
                ClearLeft();
            }
            else if (id == _rightId)
            {
                if (_taps.End(time))
                    _emit(PlayerInputEdge.RequestSkill);
                _rightId = null;
                RightOffset = Vector2.Zero;
            }
        }

        public void Cancel(int id)
        {
            if (id == _leftId)
            {
                EndCharge(PlayerInputEdge.CancelCharge);
                ClearLeft();
            }
            else if (id == _rightId)
            {
                _taps.Cancel();
                _rightId = null;
                RightOffset = Vector2.Zero;
            }
        }

        public void CancelAll(bool resetAim = false)
        {
            EndCharge(PlayerInputEdge.CancelCharge);
            ClearLeft();
            _taps.Cancel();
            _rightId = null;
            RightOffset = Vector2.Zero;
            if (resetAim)
                Aim = Vector2.UnitX;
        }

        private void ClearLeft()
        {
            _leftId = null;
            LeftOffset = Vector2.Zero;
            Movement = 0;
        }

        private void EndCharge(PlayerInputEdge edge)
        {
            if (_charging)
                _emit(edge);
            _charging = false;
        }
    }

    internal sealed class DoubleTap
    {
        private float? _pressed;
        private float? _previousLift;

        public void Begin(float time) => _pressed = time;

        public bool End(float time)
        {
            if (!_pressed.HasValue || time - _pressed.Value > 0.20f)
            {
                Cancel();
                return false;
            }

            _pressed = null;
            if (_previousLift.HasValue && time - _previousLift.Value <= 0.32f)
            {
                _previousLift = null;
                return true;
            }
            _previousLift = time;
            return false;
        }

        public void Cancel()
        {
            _pressed = _previousLift = null;
        }
    }
}

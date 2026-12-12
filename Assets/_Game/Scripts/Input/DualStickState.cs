using System;
using System.Numerics;

namespace StickDuel.Input
{
    // 坐标原点在屏幕左下角。以半径为单位判定手势，布局和输入共用同一份几何数据。
    public sealed class DualStickState
    {
        public const float DeadZone = 0.20f;
        private const float ChargeMinRadius = 0.75f;
        public const float ChargeHalfAngle = 50f;
        private static readonly float ChargeSlope = (float)Math.Tan(ChargeHalfAngle * Math.PI / 180);
        private const double TurnDwell = 0.3;
        private const float TapTravel = 0.16f;
        private const float TapSeparation = 0.18f;

        private readonly Action<PlayerInputEdge> _emit;
        private readonly DoubleTap _taps = new();
        private int? _leftId;
        private int? _rightId;
        private bool _turned;
        private int _zone;
        private double _readyAt;
        private bool _chargeSent;
        private Vector2 _tapStart;
        private Vector2 _previousTap;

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

        // 圆心坐标与半径相加再相减时有浮点误差，精确落在圆周上的触点也算命中。
        private bool Contains(Vector2 point, Vector2 center) =>
            Radius > 0 && Vector2.Distance(point, center) <= Radius + 0.001f;

        internal bool ContainsLeft(Vector2 point) => Contains(point, LeftCenter);

        public void Press(int id, Vector2 point, double time)
        {
            if (Radius <= 0 || id == _leftId || id == _rightId)
                return;

            if (!LeftActive && ContainsLeft(point))
                _leftId = id;
            else if (!RightActive && Contains(point, RightCenter))
            {
                _rightId = id;
                _tapStart = point;
                // 比较两次按下的位置。若相距过远，当前按压仍可作为下一对的第一次。
                if (Vector2.Distance(point, _previousTap) > TapSeparation * Radius)
                    _taps.Cancel();
                _taps.Begin(time);
            }
            Move(id, point, time);
        }

        public void Move(int id, Vector2 point, double time)
        {
            if (id == _leftId)
            {
                LeftOffset = Offset(point, LeftCenter);
                float x = LeftOffset.X;
                float y = LeftOffset.Y;
                Movement = Math.Sign(x) * Math.Max(0, Math.Abs(x) - DeadZone) / (1 - DeadZone);
                // 中心直推时经过的内圈不算转向。横向滑入或退出后重入都要重新停留。
                // 按离圆心的距离判定推杆幅度，避免竖直高度限制截断扇区两端。
                float distance = LeftOffset.Length();
                bool vertical = Math.Abs(x) <= Math.Abs(y) * ChargeSlope + 0.000001f;
                if (!vertical && distance > DeadZone)
                    _turned = true;
                int zone = vertical && distance >= ChargeMinRadius ? Math.Sign(y) : 0;
                if (zone != _zone)
                {
                    if (_zone != 0)
                    {
                        CancelCharge();
                        _turned = true;
                    }
                    _zone = zone;
                    _readyAt = time + (_turned ? TurnDwell : 0);
                }
                Tick(time);
            }
            else if (id == _rightId)
            {
                RightOffset = Offset(point, RightCenter);
                if (Vector2.Distance(point, _tapStart) > TapTravel * Radius)
                    _taps.Cancel();
                if (RightOffset.Length() > DeadZone)
                    Aim = Vector2.Normalize(RightOffset);
            }
        }

        // 触点静止时也由采样循环调用。未离开判定区时只发送一次开始事件。
        public void Tick(double time)
        {
            if (_zone == 0 || _chargeSent || time < _readyAt)
                return;
            _chargeSent = true;
            _emit(_zone > 0 ? PlayerInputEdge.BeginAutoJump : PlayerInputEdge.BeginAutoGuard);
        }

        private Vector2 Offset(Vector2 point, Vector2 center)
        {
            Vector2 delta = point - center;
            return delta / Math.Max(Radius, delta.Length());
        }

        public void Release(int id, Vector2 point, double time)
        {
            if (id == _leftId)
            {
                ClearLeft();
            }
            else if (id == _rightId)
            {
                // 快速拖动可能只有按下和抬起两帧，最后一帧也必须检查位移。
                Move(id, point, time);
                _previousTap = _tapStart;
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
            ClearLeft();
            _taps.Cancel();
            _rightId = null;
            RightOffset = Vector2.Zero;
            if (resetAim)
                Aim = Vector2.UnitX;
        }

        private void ClearLeft()
        {
            CancelCharge();
            _zone = 0;
            _turned = false;
            _leftId = null;
            LeftOffset = Vector2.Zero;
            Movement = 0;
        }

        private void CancelCharge()
        {
            if (_chargeSent)
                _emit(PlayerInputEdge.CancelCharge);
            _chargeSent = false;
        }
    }

    internal sealed class DoubleTap
    {
        private double? _pressed;
        private double? _previousLift;
        private const double TimeEpsilon = 0.000001;

        public void Begin(double time) => _pressed = time;

        public bool End(double time)
        {
            if (!_pressed.HasValue || time - _pressed.Value > 0.20 + TimeEpsilon)
            {
                Cancel();
                return false;
            }

            _pressed = null;
            if (_previousLift.HasValue && time - _previousLift.Value <= 0.32 + TimeEpsilon)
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

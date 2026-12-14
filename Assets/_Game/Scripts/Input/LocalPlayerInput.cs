using System.Collections.Generic;
using UnityEngine;
using LegacyInput = UnityEngine.Input;
using Point = System.Numerics.Vector2;

namespace StickDuel.Input
{
    public sealed class LocalPlayerInput : IPlayerInput
    {
        private const int MouseId = -1;
        private readonly Queue<PlayerInputEdge> _edges = new();
        private readonly DoubleTap _skillKey = new();
        private KeyCode _chargeKey;
        private float _keyboardMovement;
        private Vector2 _keyboardAim = Vector2.left;

        public DualStickState Sticks { get; }
        public float Movement => Sticks?.LeftActive == true ? Sticks.Movement : _keyboardMovement;
        public Vector2 AimDirection => Sticks == null ? _keyboardAim : new Vector2(Sticks.Aim.X, Sticks.Aim.Y);
        public static bool ToggleModePressed => LegacyInput.GetKeyDown(KeyCode.Tab);
        public static bool ResetPressed => LegacyInput.GetKeyDown(KeyCode.R);

        public LocalPlayerInput(bool useSticks)
        {
            if (useSticks)
                Sticks = new DualStickState(_edges.Enqueue);
        }

        public void Sample()
        {
            if (Sticks != null)
            {
                SamplePointers();
                Sticks.Tick(Time.unscaledTimeAsDouble);
                if (Sticks.LeftActive)
                    return;

                _keyboardMovement = Axis(KeyCode.A, KeyCode.D);
                ReadCharge(KeyCode.W, KeyCode.S);
                return;
            }

            _keyboardMovement = Axis(KeyCode.LeftArrow, KeyCode.RightArrow);
            ReadCharge(KeyCode.UpArrow, KeyCode.DownArrow);
            Vector2 aim = new(Axis(KeyCode.J, KeyCode.L), Axis(KeyCode.K, KeyCode.I));
            if (aim != Vector2.zero)
                _keyboardAim = aim.normalized;

            if (LegacyInput.GetKeyDown(KeyCode.U))
                _skillKey.Begin(Time.unscaledTimeAsDouble);
            if (LegacyInput.GetKeyUp(KeyCode.U) && _skillKey.End(Time.unscaledTimeAsDouble))
                _edges.Enqueue(PlayerInputEdge.RequestSkill);
        }

        public void UpdateLayout()
        {
            Rect area = Screen.safeArea;
            Sticks?.SetLayout(area.x, area.y, area.width, area.height);
        }

        private void SamplePointers()
        {
            UpdateLayout();
            int count = LegacyInput.touchCount;
            if (count > 0)
            {
                Sticks.Cancel(MouseId);
                for (int i = 0; i < count; i++)
                {
                    Touch touch = LegacyInput.GetTouch(i);
                    ReadPointer(touch.fingerId, touch.position, touch.phase);
                }
                return;
            }

            // 手机触摸可能同时生成鼠标事件，避免一次轻点被配成双击。
            if (Application.isMobilePlatform)
                return;

            if (LegacyInput.GetMouseButtonDown(0))
                ReadPointer(MouseId, LegacyInput.mousePosition, TouchPhase.Began);
            if (LegacyInput.GetMouseButtonUp(0))
                ReadPointer(MouseId, LegacyInput.mousePosition, TouchPhase.Ended);
            else if (LegacyInput.GetMouseButton(0))
                ReadPointer(MouseId, LegacyInput.mousePosition, TouchPhase.Moved);
        }

        private void ReadPointer(int id, Vector2 position, TouchPhase phase)
        {
            Point point = new(position.x, position.y);
            switch (phase)
            {
                case TouchPhase.Began:
                    // 左轮盘接管前取消已有键盘蓄力，释放事件不能跨输入源生效。
                    if (_chargeKey != KeyCode.None && Sticks.ContainsLeft(point))
                    {
                        _edges.Enqueue(PlayerInputEdge.CancelCharge);
                        _chargeKey = KeyCode.None;
                    }
                    Sticks.Press(id, point, Time.unscaledTimeAsDouble);
                    break;
                case TouchPhase.Moved:
                    Sticks.Move(id, point, Time.unscaledTimeAsDouble);
                    break;
                case TouchPhase.Ended:
                    Sticks.Release(id, point, Time.unscaledTimeAsDouble);
                    break;
                case TouchPhase.Canceled:
                    Sticks.Cancel(id);
                    break;
            }
        }

        private static float Axis(KeyCode negative, KeyCode positive)
        {
            return (LegacyInput.GetKey(positive) ? 1f : 0f) - (LegacyInput.GetKey(negative) ? 1f : 0f);
        }

        private void ReadCharge(KeyCode jump, KeyCode guard)
        {
            if (_chargeKey != KeyCode.None && !LegacyInput.GetKey(_chargeKey))
            {
                _edges.Enqueue(PlayerInputEdge.ReleaseCharge);
                _chargeKey = KeyCode.None;
            }

            if (_chargeKey != KeyCode.None)
                return;

            if (LegacyInput.GetKeyDown(jump))
                _chargeKey = jump;
            else if (LegacyInput.GetKeyDown(guard))
                _chargeKey = guard;
            else
                return;

            _edges.Enqueue(_chargeKey == jump ? PlayerInputEdge.BeginJump : PlayerInputEdge.BeginGuard);
        }

        public void Cancel(bool resetAim = false)
        {
            Sticks?.CancelAll(resetAim);
            if (resetAim)
                _keyboardAim = Vector2.left;
            _skillKey.Cancel();
            _edges.Clear();
            _edges.Enqueue(PlayerInputEdge.CancelCharge);
            _chargeKey = KeyCode.None;
            _keyboardMovement = 0f;
        }

        public bool TryDequeue(out PlayerInputEdge edge) => _edges.TryDequeue(out edge);
    }
}

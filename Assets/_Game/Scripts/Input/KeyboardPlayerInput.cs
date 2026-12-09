using System.Collections.Generic;
using UnityEngine;
using LegacyInput = UnityEngine.Input;

namespace StickDuel.Input
{
    public sealed class KeyboardPlayerInput : IPlayerInput
    {
        private readonly Queue<PlayerInputEdge> _edges = new();
        private readonly KeyCode _leftKey;
        private readonly KeyCode _rightKey;
        private readonly KeyCode _jumpKey;
        private readonly KeyCode _guardKey;
        private readonly Vector2 _initialAim;
        private readonly bool _usesMouse;
        private KeyCode _chargeKey;

        public float Movement { get; private set; }
        public Vector2 AimDirection { get; private set; }
        public static bool ToggleModePressed => LegacyInput.GetKeyDown(KeyCode.Tab);
        public static bool ResetPressed => LegacyInput.GetKeyDown(KeyCode.R);

        public static KeyboardPlayerInput CreatePlayerOne()
        {
            return new KeyboardPlayerInput(KeyCode.A, KeyCode.D, KeyCode.W, KeyCode.S, Vector2.right, true);
        }

        public static KeyboardPlayerInput CreatePlayerTwo()
        {
            return new KeyboardPlayerInput(KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow,
                                           Vector2.left, false);
        }

        private KeyboardPlayerInput(KeyCode leftKey, KeyCode rightKey, KeyCode jumpKey, KeyCode guardKey,
                                    Vector2 initialAim, bool usesMouse)
        {
            _leftKey = leftKey;
            _rightKey = rightKey;
            _jumpKey = jumpKey;
            _guardKey = guardKey;
            _initialAim = AimDirection = initialAim;
            _usesMouse = usesMouse;
        }

        public void Sample(Camera camera, Vector2 aimOrigin)
        {
            Movement = Axis(_leftKey, _rightKey);
            ReadCharge();
            if (_usesMouse)
            {
                if (LegacyInput.GetMouseButton(0))
                {
                    Vector3 pointer = LegacyInput.mousePosition;
                    pointer.z = Mathf.Abs(camera.transform.position.z);
                    AimDirection = (Vector2)camera.ScreenToWorldPoint(pointer) - aimOrigin;
                }
            }
            else
            {
                Vector2 aim = new(Axis(KeyCode.J, KeyCode.L), Axis(KeyCode.K, KeyCode.I));
                if (aim != Vector2.zero)
                    AimDirection = aim;
            }
        }

        private static float Axis(KeyCode negative, KeyCode positive)
        {
            return (LegacyInput.GetKey(positive) ? 1f : 0f) - (LegacyInput.GetKey(negative) ? 1f : 0f);
        }

        private void ReadCharge()
        {
            if (_chargeKey != KeyCode.None && !LegacyInput.GetKey(_chargeKey))
            {
                _edges.Enqueue(PlayerInputEdge.ReleaseCharge);
                _chargeKey = KeyCode.None;
            }

            if (_chargeKey != KeyCode.None)
                return;

            if (LegacyInput.GetKeyDown(_jumpKey))
                BeginCharge(_jumpKey, PlayerInputEdge.BeginJump);
            else if (LegacyInput.GetKeyDown(_guardKey))
                BeginCharge(_guardKey, PlayerInputEdge.BeginGuard);
        }

        private void BeginCharge(KeyCode key, PlayerInputEdge edge)
        {
            _chargeKey = key;
            _edges.Enqueue(edge);
        }

        public void CancelCharge()
        {
            _edges.Clear();
            _edges.Enqueue(PlayerInputEdge.CancelCharge);
            _chargeKey = KeyCode.None;
            Movement = 0f;
        }

        public void Clear()
        {
            CancelCharge();
            AimDirection = _initialAim;
        }

        public bool TryDequeue(out PlayerInputEdge edge)
        {
            return _edges.TryDequeue(out edge);
        }
    }
}

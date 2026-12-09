using System.Collections.Generic;
using StickDuel.Combat;
using StickDuel.Input;
using StickDuel.Ragdoll;
using UnityEngine;
using LegacyInput = UnityEngine.Input;

namespace StickDuel.Core
{
    // A 组物理验收入口，可替换输入源，方便 B 组接入正式输入与表现。
    public sealed class M1PhysicsLab : MonoBehaviour
    {
        [SerializeField] private RagdollController playerOne;
        [SerializeField] private RagdollController playerTwo;
        [SerializeField] private Camera arenaCamera;

        private readonly LabInput _one = new(KeyCode.W, KeyCode.S, Vector2.right);
        private readonly LabInput _two = new(KeyCode.UpArrow, KeyCode.DownArrow, Vector2.left);
        private bool _dualControl;
        private bool _keyboardEnabled = true;
        private string _lastEvent = "Ready";
        private float _flashOneUntil;
        private float _flashTwoUntil;
        private Vector2 _clashPoint;
        private float _clashUntil;

        public RagdollController PlayerOne => playerOne;
        public RagdollController PlayerTwo => playerTwo;

        public void Configure(RagdollController first, RagdollController second, Camera fixedCamera)
        {
            playerOne = first;
            playerTwo = second;
            arenaCamera = fixedCamera;
        }

        private void Start()
        {
            playerOne.AssignPlayer(0, Vector2.right);
            playerTwo.AssignPlayer(1, Vector2.left);
            ConfigureKeyboard(false);
            playerOne.Fighter.Hit += hit => ShowHit(1, hit);
            playerTwo.Fighter.Hit += hit => ShowHit(2, hit);
            playerOne.Blade.Clashed += point =>
            {
                _clashPoint = point;
                _clashUntil = Time.time + 0.22f;
                _lastEvent = "Blade clash";
            };
        }

        public void SetInputSources(IPlayerInput first, IPlayerInput second)
        {
            _keyboardEnabled = false;
            playerOne.InputSource = first;
            playerTwo.InputSource = second;
        }

        public void ConfigureKeyboard(bool dualControl)
        {
            _keyboardEnabled = true;
            _dualControl = dualControl;
            _one.Clear();
            _two.Clear();
            playerOne.InputSource = _one;
            playerTwo.InputSource = dualControl ? _two : null;
        }

        private void Update()
        {
            if (!_keyboardEnabled)
                return;

            if (LegacyInput.GetKeyDown(KeyCode.Tab))
            {
                ConfigureKeyboard(!_dualControl);
                ResetFighters();
            }
            if (LegacyInput.GetKeyDown(KeyCode.R))
                ResetFighters();

            _one.ReadMovement(KeyCode.A, KeyCode.D);
            _one.ReadCharge();
            if (LegacyInput.GetMouseButton(0))
            {
                Vector3 pointer = LegacyInput.mousePosition;
                pointer.z = Mathf.Abs(arenaCamera.transform.position.z);
                _one.AimDirection = (Vector2)arenaCamera.ScreenToWorldPoint(pointer) - playerOne.Torso.position;
            }

            if (!_dualControl)
                return;

            _two.ReadMovement(KeyCode.LeftArrow, KeyCode.RightArrow);
            _two.ReadCharge();
            Vector2 aim = new(LabInput.Axis(KeyCode.J, KeyCode.L), LabInput.Axis(KeyCode.K, KeyCode.I));
            if (aim != Vector2.zero)
                _two.AimDirection = aim;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
                return;

            _one.CancelCharge();
            _two.CancelCharge();
        }

        public void ResetFighters()
        {
            _one.Clear();
            _two.Clear();
            playerOne.ResetPose();
            playerTwo.ResetPose();
            Physics2D.SyncTransforms();
            _flashOneUntil = _flashTwoUntil = _clashUntil = 0f;
            _lastEvent = "Ready";
        }

        private void ShowHit(int player, HitResult hit)
        {
            if (player == 1)
                _flashOneUntil = Time.time + 0.18f;
            else
                _flashTwoUntil = Time.time + 0.18f;

            _lastEvent = $"P{player}  {hit.Region}  {hit.Speed:F2} m/s  -{hit.Damage:F1} HP" +
                         (hit.Guarded ? "  (Guard)" : "");
        }

        private void OnGUI()
        {
            if (playerOne.Fighter == null || playerTwo.Fighter == null)
                return;

            Color previous = GUI.color;
            int p2X = Mathf.Max(300, Screen.width - 230);
            GUI.color = Time.time < _flashOneUntil ? new Color(1f, 0.5f, 0.5f) : Color.white;
            GUI.Label(new Rect(18, 15, 250, 26), FighterStatus("P1", playerOne));
            GUI.color = Time.time < _flashTwoUntil ? new Color(1f, 0.5f, 0.5f) : Color.white;
            GUI.Label(new Rect(p2X, 15, 230, 26), FighterStatus("P2", playerTwo));
            GUI.color = Color.white;
            GUI.Label(new Rect(18, 44, 510, 26), (_dualControl ? "Dual control" : "Dummy") + "   " + _lastEvent);
            GUI.Label(new Rect(18, Screen.height - 50, 900, 27),
                      "P1 A/D move, W jump, S guard, hold LMB to aim   |   Tab mode   R reset");
            if (_dualControl)
                GUI.Label(new Rect(18, Screen.height - 28, 800, 26),
                          "P2 arrows move/jump/guard, IJKL aim");
            if (Time.time < _clashUntil)
            {
                Vector3 flash = arenaCamera.WorldToScreenPoint(_clashPoint);
                GUI.color = Color.yellow;
                GUI.Label(new Rect(flash.x - 12f, Screen.height - flash.y - 12f, 65f, 27f), "CLASH");
            }
            GUI.color = previous;
        }

        private static string FighterStatus(string name, RagdollController player)
        {
            string action = player.Fighter.IsGuarding ? "Guard" :
                            player.IsCharging ? $"Charge {player.ChargeFraction:P0}" : "";
            return $"{name}   {player.Fighter.Health:F0} HP   {action}";
        }

        private sealed class LabInput : IPlayerInput
        {
            private readonly Queue<PlayerInputEdge> _edges = new();
            private readonly KeyCode _jumpKey;
            private readonly KeyCode _guardKey;
            private readonly Vector2 _initialAim;
            private KeyCode _chargeKey;

            public float Movement { get; private set; }
            public Vector2 AimDirection { get; set; }

            public LabInput(KeyCode jumpKey, KeyCode guardKey, Vector2 initialAim)
            {
                _jumpKey = jumpKey;
                _guardKey = guardKey;
                _initialAim = AimDirection = initialAim;
            }

            public static float Axis(KeyCode negative, KeyCode positive)
            {
                return (LegacyInput.GetKey(positive) ? 1f : 0f) - (LegacyInput.GetKey(negative) ? 1f : 0f);
            }

            public void ReadMovement(KeyCode left, KeyCode right)
            {
                Movement = Axis(left, right);
            }

            public void ReadCharge()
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
}

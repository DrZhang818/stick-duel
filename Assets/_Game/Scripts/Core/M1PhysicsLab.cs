using System;
using StickDuel.Input;
using StickDuel.Ragdoll;
using UnityEngine;

namespace StickDuel.Core
{
    public sealed class M1PhysicsLab : MonoBehaviour
    {
        [SerializeField] private RagdollController playerOne;
        [SerializeField] private RagdollController playerTwo;
        [SerializeField] private Camera arenaCamera;

        private readonly LocalPlayerInput _one = new(useSticks: true);
        private readonly LocalPlayerInput _two = new(useSticks: false);
        private bool _localInputEnabled = true;

        public RagdollController PlayerOne => playerOne;
        public RagdollController PlayerTwo => playerTwo;
        public Camera ArenaCamera => arenaCamera;
        public DualStickState Sticks => _localInputEnabled ? _one.Sticks : null;
        public bool DualControl { get; private set; }
        public event Action FightersReset;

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
            ConfigureLocalInput(false);
            _one.UpdateLayout();
        }

        public void SetInputSources(IPlayerInput first, IPlayerInput second)
        {
            _localInputEnabled = false;
            playerOne.InputSource = first;
            playerTwo.InputSource = second;
        }

        public void ConfigureLocalInput(bool dualControl)
        {
            _localInputEnabled = true;
            DualControl = dualControl;
            CancelInput(resetAim: true);
            playerOne.InputSource = _one;
            playerTwo.InputSource = dualControl ? _two : null;
        }

        private void Update()
        {
            if (!_localInputEnabled)
                return;

            if (LocalPlayerInput.ToggleModePressed)
            {
                ConfigureLocalInput(!DualControl);
                ResetFighters();
            }
            if (LocalPlayerInput.ResetPressed)
                ResetFighters();

            _one.Sample();
            if (DualControl)
                _two.Sample();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                CancelInput();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                CancelInput();
        }

        private void OnDisable() => CancelInput();

        private void CancelInput(bool resetAim = false)
        {
            _one.Cancel(resetAim);
            _two.Cancel(resetAim);
        }

        public void ResetFighters()
        {
            CancelInput(resetAim: true);
            playerOne.ResetPose();
            playerTwo.ResetPose();
            Physics2D.SyncTransforms();
            FightersReset?.Invoke();
        }
    }
}

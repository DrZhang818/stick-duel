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

        private readonly KeyboardPlayerInput _one = KeyboardPlayerInput.CreatePlayerOne();
        private readonly KeyboardPlayerInput _two = KeyboardPlayerInput.CreatePlayerTwo();
        private bool _keyboardEnabled = true;

        public RagdollController PlayerOne => playerOne;
        public RagdollController PlayerTwo => playerTwo;
        public Camera ArenaCamera => arenaCamera;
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
            ConfigureKeyboard(false);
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
            DualControl = dualControl;
            _one.Clear();
            _two.Clear();
            playerOne.InputSource = _one;
            playerTwo.InputSource = dualControl ? _two : null;
        }

        private void Update()
        {
            if (!_keyboardEnabled)
                return;

            if (KeyboardPlayerInput.ToggleModePressed)
            {
                ConfigureKeyboard(!DualControl);
                ResetFighters();
            }
            if (KeyboardPlayerInput.ResetPressed)
                ResetFighters();

            _one.Sample(arenaCamera, playerOne.Torso.position);
            if (DualControl)
                _two.Sample(arenaCamera, playerTwo.Torso.position);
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
            FightersReset?.Invoke();
        }
    }
}

using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using StickDuel.Input;

namespace StickDuel.Tests
{
    public sealed class DualStickTests
    {
        private readonly List<PlayerInputEdge> _events = new();
        private DualStickState _sticks;
        private Vector2 _left;
        private Vector2 _right;
        private Vector2 _up;
        private Vector2 _across;

        [SetUp]
        public void SetUp()
        {
            _events.Clear();
            _sticks = new DualStickState(_events.Add);
            _sticks.SetLayout(70, 30, 1800, 900);
            _left = _sticks.LeftCenter;
            _right = _sticks.RightCenter;
            _up = Vector2.UnitY * _sticks.Radius;
            _across = Vector2.UnitX * _sticks.Radius;
        }

        [TestCase(1800, 900)]
        [TestCase(2200, 940)]
        [TestCase(1024, 768)]
        public void BothDiscsFitInsideMirroredSafeArea(int width, int height)
        {
            _sticks.SetLayout(70, 30, width, height);
            float r = _sticks.Radius;
            Assert.That(r, Is.GreaterThan(0.1f * height));
            Assert.That(_sticks.LeftCenter.X - r, Is.GreaterThan(70));
            Assert.That(_sticks.LeftCenter.Y - r, Is.GreaterThan(30));
            Assert.That(_sticks.LeftCenter.Y, Is.LessThan(30 + height / 2f));
            Assert.That(_sticks.RightCenter.Y, Is.EqualTo(_sticks.LeftCenter.Y));
            Assert.That(_sticks.LeftCenter.X + _sticks.RightCenter.X, Is.EqualTo(140 + width).Within(0.01f));
            Assert.That(_sticks.RightCenter.X - _sticks.LeftCenter.X, Is.GreaterThan(2 * r));
        }

        [Test]
        public void FingersKeepTheirOwnStickWhenCrossingAndReleasing()
        {
            _sticks.Press(41, _left, 0);
            _sticks.Press(7, _right, 0);
            _sticks.Press(8, _left - _across * 0.7f, 0);
            _sticks.Move(7, _right + _up - _across);
            _sticks.Move(41, _right);
            _sticks.Release(8, _left, 0.1f);
            Assert.That(_sticks.Movement, Is.EqualTo(1));
            Assert.That(_sticks.Aim.X, Is.EqualTo(-0.707f).Within(0.001f));
            Assert.That(_sticks.Aim.Y, Is.EqualTo(0.707f).Within(0.001f));
            _sticks.Release(41, _right, 0.2f);
            Assert.That(_sticks.Movement, Is.Zero);
            _sticks.Move(7, _left);
            _sticks.Release(7, _left, 0.3f);
            Assert.That(_sticks.Aim, Is.EqualTo(-Vector2.UnitX));
            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void HorizontalAndOutsideStartsDoNotCharge()
        {
            _sticks.Press(1, _left + 2 * _up, 0);
            _sticks.Move(1, _left + _up);
            _sticks.Release(1, _left + _up, 0.1f);
            _sticks.Press(2, _left, 0);
            _sticks.Move(2, _left + _across * 0.05f);
            Assert.That(_sticks.Movement, Is.Zero);
            _sticks.Move(2, _left + _across * 0.8f + _up * 0.6f);
            Assert.That(_sticks.Movement, Is.InRange(0.4f, 0.95f));
            _sticks.Release(2, _left + _across, 0.2f);
            Assert.That(_events, Is.Empty);
        }

        [TestCase(1, PlayerInputEdge.BeginJump)]
        [TestCase(-1, PlayerInputEdge.BeginGuard)]
        public void VerticalChargeLocksWhileSteeringUntilLift(int sign, PlayerInputEdge start)
        {
            _sticks.Press(1, _left, 0);
            _sticks.Move(1, _left + sign * _up);
            _sticks.Move(1, _left + _across - sign * _up);
            Assert.That(_sticks.Movement, Is.GreaterThan(0.5f));
            _sticks.Release(1, _left + _across, 0.5f);
            Assert.That(_events, Is.EqualTo(new[] { start, PlayerInputEdge.ReleaseCharge }));
        }

        [Test]
        public void CenterAndSystemCancellationNeverReleaseCharge()
        {
            _sticks.Press(1, _left, 0);
            _sticks.Move(1, _left - _up);
            _sticks.Move(1, _left);
            _sticks.Release(1, _left, 0.2f);
            _sticks.Press(2, _left + _up * 0.9f, 0.3f);
            _sticks.Cancel(2);
            _sticks.Release(2, _left + _up, 0.4f);
            Assert.That(_events, Is.EqualTo(new[] {
                PlayerInputEdge.BeginGuard, PlayerInputEdge.CancelCharge,
                PlayerInputEdge.BeginJump, PlayerInputEdge.CancelCharge
            }));
        }

        [Test]
        public void DoubleTapCommitsOnceOnSecondLiftAndPreservesAim()
        {
            _sticks.Press(3, _right, 0);
            _sticks.Move(3, _right + _up);
            _sticks.Release(3, _right + _up, 0.2f);
            Tap(1);
            _sticks.Press(8, _right, 1.15f);
            Assert.That(_events, Is.Empty);
            _sticks.Release(8, _right + 0.04f * _across, 1.2f);
            Tap(1.25f);
            Assert.That(_sticks.Aim, Is.EqualTo(Vector2.UnitY));
            Assert.That(_events, Is.EqualTo(new[] { PlayerInputEdge.RequestSkill }));
        }

        [Test]
        public void TwoShortTapsTooFarApartDoNotRequestSkill()
        {
            Tap(0);
            Tap(0.6f);
            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void ReleasingRightLeavesLeftChargeActive()
        {
            _sticks.Press(1, _left, 0);
            _sticks.Move(1, _left + _up);
            Tap(0);
            Tap(0.1f);
            _sticks.Release(1, _left + _up, 0.3f);
            Assert.That(_events, Is.EqualTo(new[] {
                PlayerInputEdge.BeginJump, PlayerInputEdge.RequestSkill, PlayerInputEdge.ReleaseCharge
            }));
        }

        [Test]
        public void FinalSampleOfFastSwipeIsConsumedInOrder()
        {
            _sticks.Press(1, _left, 0);
            _sticks.Release(1, _left + _up, 0.01f);
            _sticks.Press(2, _right, 0.02f);
            _sticks.Release(2, _right - _across, 0.03f);
            Assert.That(_sticks.Aim, Is.EqualTo(-Vector2.UnitX));
            Assert.That(_events, Is.EqualTo(new[] { PlayerInputEdge.BeginJump, PlayerInputEdge.ReleaseCharge }));
        }

        [TestCase("drag")]
        [TestCase("travel")]
        [TestCase("cancel")]
        [TestCase("long")]
        [TestCase("off-center")]
        [TestCase("resize")]
        public void InvalidSecondTapBreaksPair(string gesture)
        {
            Tap(0);
            float next = 0.25f;
            _sticks.Press(4, gesture == "off-center" ? _right + 0.6f * _up : _right, 0.1f);
            switch (gesture)
            {
                case "travel": _sticks.Move(4, _right + 0.19f * _up); break;
                case "drag": _sticks.Move(4, _right + _up); break;
                case "cancel": _sticks.Cancel(4); break;
                case "long": next = 0.6f; break;
                case "resize": _sticks.SetLayout(70, 30, 1800, 890); break;
            }
            _sticks.Release(4, _right, next - 0.03f);
            Tap(next);
            Assert.That(_events, Is.Empty);
        }

        private void Tap(float time)
        {
            _sticks.Press(6, _right, time);
            _sticks.Release(6, _right, time + 0.05f);
        }
    }
}

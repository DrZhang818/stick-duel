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
            _sticks.Move(7, _right + _up - _across, 0.05);
            _sticks.Move(41, _right, 0.05);
            _sticks.Release(8, _left, 0.1f);
            Assert.That(_sticks.Movement, Is.EqualTo(1));
            Assert.That(_sticks.Aim.X, Is.EqualTo(-0.707f).Within(0.001f));
            Assert.That(_sticks.Aim.Y, Is.EqualTo(0.707f).Within(0.001f));
            _sticks.Release(41, _right, 0.2f);
            Assert.That(_sticks.Movement, Is.Zero);
            _sticks.Move(7, _left, 0.25);
            _sticks.Release(7, _left, 0.3f);
            Assert.That(_sticks.Aim, Is.EqualTo(-Vector2.UnitX));
            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void HorizontalAndOutsideStartsDoNotCharge()
        {
            _sticks.Press(1, _left + 2 * _up, 0);
            _sticks.Move(1, _left + _up, 0.05);
            _sticks.Release(1, _left + _up, 0.1f);
            _sticks.Press(2, _left, 0);
            _sticks.Move(2, _left + _across * 0.05f, 0.05);
            Assert.That(_sticks.Movement, Is.Zero);
            _sticks.Move(2, _left + _across * 0.8f + _up * 0.6f, 0.10);
            Assert.That(_sticks.Movement, Is.InRange(0.4f, 0.95f));
            _sticks.Release(2, _left + _across, 0.2f);
            Assert.That(_events, Is.Empty);
        }

        [TestCase(1, PlayerInputEdge.BeginAutoJump)]
        [TestCase(-1, PlayerInputEdge.BeginAutoGuard)]
        public void LeavingVerticalZoneCancelsWithoutReleasing(int sign, PlayerInputEdge start)
        {
            _sticks.Press(1, _left, 0);
            _sticks.Move(1, _left + sign * _up, 0.02);
            _sticks.Move(1, _left + _across - sign * _up, 0.10);
            Assert.That(_sticks.Movement, Is.GreaterThan(0.5f));
            _sticks.Release(1, _left + _across, 0.5f);
            Assert.That(_events, Is.EqualTo(new[] { start, PlayerInputEdge.CancelCharge }));
        }

        [Test]
        public void CenterAndSystemCancellationNeverReleaseCharge()
        {
            _sticks.Press(1, _left, 0);
            _sticks.Move(1, _left - _up, 0.05);
            _sticks.Move(1, _left, 0.10);
            _sticks.Release(1, _left, 0.2f);
            _sticks.Press(2, _left + _up * 0.9f, 0.3f);
            _sticks.Cancel(2);
            _sticks.Release(2, _left + _up, 0.4f);
            Assert.That(_events, Is.EqualTo(new[] {
                PlayerInputEdge.BeginAutoGuard, PlayerInputEdge.CancelCharge,
                PlayerInputEdge.BeginAutoJump, PlayerInputEdge.CancelCharge
            }));
        }

        [Test]
        public void DoubleTapCommitsOnceOnSecondLiftAndPreservesAim()
        {
            _sticks.Press(3, _right, 0);
            _sticks.Move(3, _right + _up, 0.1);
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
            _sticks.Move(1, _left + _up, 0);
            Tap(0);
            Tap(0.1f);
            _sticks.Release(1, _left + _up, 0.3f);
            Assert.That(_events, Is.EqualTo(new[] {
                PlayerInputEdge.BeginAutoJump, PlayerInputEdge.RequestSkill, PlayerInputEdge.CancelCharge
            }));
        }

        [Test]
        public void FastSwipeCannotJumpButStillUpdatesAim()
        {
            _sticks.Press(1, _left, 0);
            _sticks.Release(1, _left + _up, 0.01f);
            _sticks.Press(2, _right, 0.02f);
            _sticks.Release(2, _right - _across, 0.03f);
            Assert.That(_sticks.Aim, Is.EqualTo(-Vector2.UnitX));
            Assert.That(_events, Is.Empty);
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
                case "travel": _sticks.Move(4, _right + 0.19f * _up, 0.12); break;
                case "drag": _sticks.Move(4, _right + _up, 0.12); break;
                case "cancel": _sticks.Cancel(4); break;
                case "long": next = 0.6f; break;
                case "resize": _sticks.SetLayout(70, 30, 1800, 890); break;
            }
            _sticks.Release(4, _right, next - 0.03f);
            Tap(next);
            Assert.That(_events, Is.Empty);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void TapTwiceNearSameRimPoint(int sign)
        {
            Vector2 p = _right + sign * 0.93f * _across;
            Vector2 q = p + 0.06f * _up;
            _sticks.Press(1, p, 0);
            _sticks.Release(1, p, 0.05f);
            _sticks.Press(2, q, 0.1f);
            Assert.That(_events, Is.Empty);
            _sticks.Release(2, q, 0.16f);
            Assert.That(_events, Is.EqualTo(new[] { PlayerInputEdge.RequestSkill }));
            Assert.That(Vector2.Distance(_sticks.Aim, Vector2.Normalize(q - _right)), Is.LessThan(0.001f));
        }

        [Test]
        public void FarTapsDoNotPairButTheLastOneCanStartANewPair()
        {
            Vector2 a = _right + 0.8f * _up;
            Vector2 b = _right - 0.8f * _up;
            _sticks.Press(1, a, 0);
            _sticks.Release(1, a, 0.05f);
            _sticks.Press(2, b, 0.10f);
            _sticks.Release(2, b, 0.15f);
            Assert.That(_events, Is.Empty);
            _sticks.Press(3, b, 0.20f);
            _sticks.Release(3, b, 0.25f);
            Assert.That(_events, Is.EqualTo(new[] { PlayerInputEdge.RequestSkill }));
        }

        [Test]
        public void NearbyCenterTapsStillNeedSpatialAgreement()
        {
            Vector2 d = 0.15f * _across;
            _sticks.Press(1, _right - d, 0);
            _sticks.Release(1, _right - d, 0.05f);
            _sticks.Press(2, _right + d, 0.1f);
            _sticks.Release(2, _right + d, 0.15f);
            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void TimeLimitsIncludeExactBoundary()
        {
            _sticks.Press(1, _right, 1f);
            _sticks.Release(1, _right, 1.2f);
            _sticks.Press(2, _right, 1.4f);
            _sticks.Release(2, _right, 1.52f);
            Assert.That(_events, Is.EqualTo(new[] { PlayerInputEdge.RequestSkill }));
        }

        [TestCase(1, PlayerInputEdge.BeginAutoJump)]
        [TestCase(-1, PlayerInputEdge.BeginAutoGuard)]
        public void DirectPushStartsImmediatelyAndLiftCancels(int sign, PlayerInputEdge edge)
        {
            _sticks.Press(1, _left, 0);
            _sticks.Move(1, _left + sign * 0.65f * _up, 0.02);
            Assert.That(_events, Is.Empty);
            _sticks.Move(1, _left + sign * 0.90f * _up, 0.04);
            Assert.That(_events, Is.EqualTo(new[] { edge }));
            _sticks.Release(1, _left + sign * _up, 0.2);
            _sticks.Tick(5);
            Assert.That(_events, Is.EqualTo(new[] { edge, PlayerInputEdge.CancelCharge }));
        }

        [TestCase(1, PlayerInputEdge.BeginAutoJump)]
        [TestCase(-1, PlayerInputEdge.BeginAutoGuard)]
        public void TurnRequiresContinuousDwellAndCannotRepeat(int sign, PlayerInputEdge edge)
        {
            _sticks.Press(1, _left + 0.9f * _across, 0);
            _sticks.Move(1, _left + sign * _up, 0.1);
            _sticks.Tick(0.35);
            _sticks.Move(1, _left + sign * _up + 1.3f * _across, 0.36);
            _sticks.Tick(1.5);
            Assert.That(_events, Is.Empty);
            _sticks.Move(1, _left + sign * _up, 2);
            _sticks.Move(1, _left + sign * _up + 0.1f * _across, 2.2);
            _sticks.Tick(2.299);
            Assert.That(_events, Is.Empty);
            _sticks.Tick(2.3);
            Assert.That(_events, Is.EqualTo(new[] { edge }));
            _sticks.Tick(6);
            _sticks.Move(1, _left + sign * _up, 7);
            Assert.That(_events, Is.EqualTo(new[] { edge }));
        }

        [TestCase(1, 1)]
        [TestCase(1, -1)]
        [TestCase(-1, 1)]
        [TestCase(-1, -1)]
        public void ChargeArcIncludes50DegreesAndCancelsAt51(int vertical, int side)
        {
            Vector2 AtAngle(double degrees, float radius = 0.98f)
            {
                double radians = degrees * System.Math.PI / 180;
                return _left + radius * (vertical * (float)System.Math.Cos(radians) * _up
                    + side * (float)System.Math.Sin(radians) * _across);
            }

            _sticks.Press(1, _left, 0);
            _sticks.Move(1, AtAngle(45, 0.74f), 0.05);
            Assert.That(_events, Is.Empty);
            _sticks.Move(1, AtAngle(50, 0.76f), 0.1);
            var start = vertical > 0 ? PlayerInputEdge.BeginAutoJump : PlayerInputEdge.BeginAutoGuard;
            Assert.That(_events, Is.EqualTo(new[] { start }));
            _sticks.Move(1, AtAngle(51), 0.2);
            Assert.That(_events, Is.EqualTo(new[] { start, PlayerInputEdge.CancelCharge }));
        }

        [Test]
        public void ReversingOrChangingLayoutDropsEarlierHold()
        {
            _sticks.Press(1, _left, 0);
            _sticks.Move(1, _left + _up, 0.1);
            _sticks.Move(1, _left - _up, 0.2);
            _sticks.Tick(0.499);
            Assert.That(_events, Is.EqualTo(new[] { PlayerInputEdge.BeginAutoJump, PlayerInputEdge.CancelCharge }));
            _sticks.SetLayout(0, 0, 1920, 1080);
            _sticks.Tick(1.5);
            Assert.That(_events.Count, Is.EqualTo(2));
        }

        [Test]
        public void EdgeDragCannotBecomeATapEvenWhenReturning()
        {
            Vector2 p = _right - _across * 0.9f;
            _sticks.Press(1, p, 0);
            _sticks.Move(1, _right, 0.01);
            _sticks.Release(1, p, 0.04);
            _sticks.Press(2, p, 0.1);
            _sticks.Release(2, p, 0.17);
            Assert.That(_events, Is.Empty);
        }

        [TestCase(1920, 1080)]
        [TestCase(2200, 940)]
        [TestCase(1024, 768)]
        public void TapsExactlyOnTheRimCountAtDifferentResolutions(int width, int height)
        {
            _sticks.SetLayout(0, 0, width, height);
            Vector2 rim = _sticks.RightCenter + Vector2.UnitX * _sticks.Radius;
            _sticks.Press(1, rim, 0);
            _sticks.Release(1, rim, 0.05);
            _sticks.Press(2, rim, 0.1);
            _sticks.Release(2, rim, 0.15);
            CollectionAssert.AreEqual(new[] { PlayerInputEdge.RequestSkill }, _events);
        }

        private void Tap(float time)
        {
            _sticks.Press(6, _right, time);
            _sticks.Release(6, _right, time + 0.05f);
        }
    }
}

using System.Collections;
using NUnit.Framework;
using StickDuel.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Point = System.Numerics.Vector2;

namespace StickDuel.Tests
{
    public sealed class MobileControlTests
    {
        [UnityTest]
        public IEnumerator PauseDropsTouchesAndQueuedActionsBeforeTheNextPhysicsStep()
        {
            yield return SceneManager.LoadSceneAsync("M1PhysicsLab");
            yield return new WaitForFixedUpdate();
            var lab = Object.FindFirstObjectByType<M1PhysicsLab>();
            var one = lab.PlayerOne;
            var sticks = lab.Sticks;
            var left = sticks.LeftCenter;
            var right = sticks.RightCenter;
            var down = left - Point.UnitY * sticks.Radius;
            int requests = 0;
            one.SkillRequested += () => requests++;
            sticks.Press(1, left, 0);
            sticks.Move(1, down, 0);
            yield return new WaitForFixedUpdate();
            Assert.That(one.IsCharging, Is.True);

            sticks.Press(2, right, 0.1f);
            sticks.Release(2, right, 0.15f);
            sticks.Press(3, right, 0.2f);
            sticks.Release(3, right, 0.25f);
            lab.SendMessage("OnApplicationPause", true);
            lab.SendMessage("OnApplicationPause", false);
            sticks.Release(1, down, 0.3f);
            yield return new WaitForFixedUpdate();
            Assert.That(requests, Is.Zero);
            Assert.That(one.IsCharging, Is.False);
            Assert.That(one.Fighter.IsGuarding, Is.False);
            Assert.That(sticks.LeftActive, Is.False);
        }

        [UnityTest]
        public IEnumerator LabConsumesDualStickInputAndResetsActiveTouches()
        {
            yield return SceneManager.LoadSceneAsync("M1PhysicsLab");
            yield return new WaitForFixedUpdate();
            var lab = Object.FindFirstObjectByType<M1PhysicsLab>();
            var one = lab.PlayerOne;
            var sticks = lab.Sticks;
            Assert.That(sticks, Is.Not.Null);
            var right = sticks.RightCenter;
            var left = sticks.LeftCenter;
            var up = Point.UnitY * sticks.Radius;
            var across = Point.UnitX * sticks.Radius;
            float x = one.Torso.position.x;
            sticks.Press(31, left, 0);
            sticks.Press(11, right, 0);
            sticks.Move(31, left + across, 0);
            sticks.Move(11, right - across + up, 0);
            for (int i = 0; i < 27; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(one.Torso.position.x, Is.GreaterThan(x + 0.5f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(one.BladeBody.rotation, 135)), Is.LessThan(45));
            sticks.Release(11, right - across + up, 0.7f);
            double turn = Time.unscaledTimeAsDouble;
            sticks.Move(31, left - up, turn);
            Assert.That(one.IsCharging, Is.False);
            sticks.Tick(turn + 0.3);
            yield return new WaitForFixedUpdate();
            Assert.That(one.IsCharging, Is.True);
            int requests = 0;
            one.SkillRequested += () => requests++;
            for (int i = 0; i < 2; i++)
            {
                Point rim = right + across * 0.92f;
                sticks.Press(11, rim, turn + 0.50 + i * 0.1);
                sticks.Release(11, rim, turn + 0.55 + i * 0.1);
            }
            yield return new WaitForFixedUpdate();
            Assert.That(requests, Is.EqualTo(1));
            Assert.That(one.SkillDirection.x, Is.LessThan(0f), "the arm was still pointing left at the request");
            for (int i = 0; i < 30; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(one.Fighter.IsGuarding, Is.True);
            Assert.That(one.IsCharging, Is.False);
            sticks.Release(31, left - up, turn + 1.2);
            sticks.Press(31, left, turn + 1.3);
            sticks.Move(31, left + up, turn + 1.3);
            yield return new WaitForFixedUpdate();
            Assert.That(one.IsCharging, Is.True);
            lab.ResetFighters();
            sticks.Release(31, left + up, turn + 1.5);
            yield return new WaitForFixedUpdate();
            Assert.That(one.IsCharging, Is.False);
            Assert.That(one.InputSource.Movement, Is.Zero);
            Assert.That(one.InputSource.AimDirection, Is.EqualTo(Vector2.right));
            Assert.That(one.Fighter.IsGuarding, Is.False);
            Assert.That(requests, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator FullChargeActsOnceWhileHeldAndEarlyLiftCancels()
        {
            yield return SceneManager.LoadSceneAsync("M1PhysicsLab");
            for (int i = 0; i < 25; i++)
                yield return new WaitForFixedUpdate();
            var lab = Object.FindFirstObjectByType<M1PhysicsLab>();
            var one = lab.PlayerOne;
            var sticks = lab.Sticks;
            Point top = sticks.LeftCenter + Point.UnitY * sticks.Radius * 0.92f;
            Point bottom = sticks.LeftCenter - Point.UnitY * sticks.Radius * 0.92f;
            int guards = 0;
            one.Fighter.GuardStarted += () => guards++;
            sticks.Press(1, bottom, 0);
            for (int i = 0; i < 12; i++)
                yield return new WaitForFixedUpdate();
            sticks.Release(1, bottom, 0.24);
            yield return new WaitForFixedUpdate();
            Assert.That(guards, Is.Zero);
            Assert.That(one.IsCharging, Is.False);
            sticks.Press(2, bottom, 0.30);
            for (int i = 0; i < 80; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(guards, Is.EqualTo(1));
            Assert.That(one.IsCharging || one.Fighter.IsGuarding, Is.False);
            sticks.Release(2, bottom, 2);
            sticks.Press(3, top, 2.1);
            for (int i = 0; i < 33; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(sticks.LeftActive, Is.True);
            Assert.That(one.Torso.linearVelocityY, Is.GreaterThan(2f));
            Assert.That(one.IsCharging, Is.False);
            Assert.That(guards, Is.EqualTo(1));
        }
    }
}

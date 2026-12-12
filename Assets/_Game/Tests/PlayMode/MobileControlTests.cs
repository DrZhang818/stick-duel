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
            sticks.Move(1, down);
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
            sticks.Move(31, left + across);
            sticks.Move(11, right - across + up);
            for (int i = 0; i < 27; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(one.Torso.position.x, Is.GreaterThan(x + 0.5f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(one.BladeBody.rotation, 135)), Is.LessThan(45));
            sticks.Release(11, right - across + up, 0.7f);
            sticks.Move(31, left - up);
            yield return new WaitForFixedUpdate();
            Assert.That(one.IsCharging, Is.True);
            int requests = 0;
            one.SkillRequested += () => requests++;
            for (int i = 0; i < 2; i++)
            {
                sticks.Press(11, right, 1 + i * 0.1f);
                sticks.Release(11, right, 1.05f + i * 0.1f);
            }
            sticks.Release(31, left - up, 1.3f);
            yield return new WaitForFixedUpdate();
            Assert.That(requests, Is.EqualTo(1));
            Assert.That(one.Fighter.IsGuarding, Is.True);
            sticks.Press(31, left, 1.4f);
            sticks.Move(31, left + up);
            yield return new WaitForFixedUpdate();
            Assert.That(one.IsCharging, Is.True);
            lab.ResetFighters();
            sticks.Release(31, left + up, 1.6f);
            yield return new WaitForFixedUpdate();
            Assert.That(one.IsCharging, Is.False);
            Assert.That(one.InputSource.Movement, Is.Zero);
            Assert.That(one.InputSource.AimDirection, Is.EqualTo(Vector2.right));
            Assert.That(one.Fighter.IsGuarding, Is.False);
            Assert.That(requests, Is.EqualTo(1));
        }
    }
}

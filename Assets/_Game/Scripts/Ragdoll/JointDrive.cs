using UnityEngine;

namespace StickDuel.Ragdoll
{
    internal static class JointDrive
    {
        public static void HoldAngle(Rigidbody2D body, float angle, float maxSpeed, float maxTorque,
                                     float loadedInertia, float response = 12f)
        {
            float error = Mathf.DeltaAngle(body.rotation, angle);
            float desiredSpeed = Mathf.Clamp(error * response, -maxSpeed, maxSpeed);
            float inertia = Mathf.Max(body.inertia, loadedInertia);
            float torque = (desiredSpeed - body.angularVelocity) * Mathf.Deg2Rad * 24f * inertia;
            body.AddTorque(Mathf.Clamp(torque, -maxTorque, maxTorque));
        }
    }
}

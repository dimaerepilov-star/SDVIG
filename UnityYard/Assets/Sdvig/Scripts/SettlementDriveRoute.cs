#if UNITY_EDITOR || SDVIG_LAB
using System;

namespace Sdvig.Yard
{
    public struct SettlementDriveRoute
    {
        public const float HalfWidth = 1.25f, HalfLength = 3f;
        public float X, Z, Heading;
        double Angle => Heading * Math.PI / 180;
        public float ForwardX => (float)Math.Sin(Angle);
        public float ForwardZ => (float)Math.Cos(Angle);
        public float DoorX => X - ForwardZ * (HalfWidth + .8f);
        public float DoorZ => Z + ForwardX * (HalfWidth + .8f);

        public SettlementDriveRoute Advance(float throttle, float steer, float dt, float laneX, float south, float north)
        {
            float distance = throttle * 10 * dt;
            var next = this;
            next.Heading += steer * distance * 4;
            next.X += distance * next.ForwardX;
            next.Z += distance * next.ForwardZ;
            float width = Math.Abs(next.ForwardZ) * HalfWidth + Math.Abs(next.ForwardX) * HalfLength;
            if (Math.Abs(next.X - laneX) + width > 4) return this;
            float length = Math.Abs(next.ForwardX) * HalfWidth + Math.Abs(next.ForwardZ) * HalfLength;
            // Start and finish mark axle positions with a half-length of clearance beyond each.
            if (next.Z - length < south - HalfLength || next.Z + length > north + HalfLength)
            {
                if (steer != 0 || Heading % 180 != 0) return this;
                next.Z = Math.Min(north, Math.Max(south, next.Z));
            }
            return next;
        }
    }
}
#endif

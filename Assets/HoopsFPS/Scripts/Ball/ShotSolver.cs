using UnityEngine;

namespace HoopsFPS
{
    public struct ShotSolution
    {
        public Vector3 velocity;
        public float flightTime;
        public float launchAngleRad;
        public bool valid;
    }

    /// <summary>
    /// Pure analytic ballistic solver (1:1 port of the proven web version).
    /// v = (d / cosθ) · sqrt(g / (2·(d·tanθ − h))); requires d·tanθ > 2h for
    /// a descending arrival — the angle is raised if needed, clamped at max.
    /// Assumes zero drag (ball linear damping must stay 0).
    /// </summary>
    public static class ShotSolver
    {
        public static ShotSolution Solve(Vector3 release, Vector3 target, float launchAngleRad,
            float gravity, float maxAngleRad = 72f * Mathf.Deg2Rad, float descentMargin = 0f)
        {
            var sol = new ShotSolution();
            float dx = target.x - release.x;
            float dz = target.z - release.z;
            float h = target.y - release.y;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < 1e-4f || gravity <= 0f) return sol;

            float ux = dx / d, uz = dz / d;
            float theta = launchAngleRad;
            float needed = Mathf.Atan2(2f * h + descentMargin, d);
            if (theta < needed) theta = needed + 0.02f;
            if (theta > maxAngleRad) theta = maxAngleRad;

            float cos = Mathf.Cos(theta);
            float tan = Mathf.Tan(theta);
            float denom = d * tan - h;
            if (denom <= 0f || cos <= 0f) return sol;

            float v = d / cos * Mathf.Sqrt(gravity / (2f * denom));
            sol.velocity = new Vector3(v * cos * ux, v * Mathf.Sin(theta), v * cos * uz);
            sol.flightTime = d / (v * cos);
            sol.launchAngleRad = theta;
            sol.valid = d * tan > 2f * h;
            return sol;
        }
    }

    public struct ComputedShot
    {
        public Vector3 velocity;
        public Vector3 spin;
        public float flightTime;
        public bool valid;
    }

    /// <summary>
    /// The one shot pipeline shared by player and bots: rim target with depth
    /// bias, distance-based angle curve, solve, then the error model — e
    /// drives a speed multiplier (depth), an angle delta (early=flat,
    /// late=high) and gaussian lateral scatter. e=0 reproduces the analytic
    /// make exactly. Includes the under-rim fallback toss.
    /// </summary>
    public static class ShotMath
    {
        public static Vector3 RimCenter =>
            new Vector3(0f, GameConfig.I.hoop.rimHeight, GameConfig.I.hoop.rimCenterZ);

        public static float LaunchAngleFor(float d)
        {
            var s = GameConfig.I.shot;
            float dN = Mathf.Min(1f, d / GameConfig.I.court.threePointRadius);
            return Mathf.Lerp(s.launchAngleNearDeg, s.launchAngleFarDeg, dN) * Mathf.Deg2Rad;
        }

        public static void RimTargetFrom(Vector3 p, out Vector3 target, out float ux, out float uz, out float d)
        {
            var s = GameConfig.I.shot;
            Vector3 rim = RimCenter;
            float dx = rim.x - p.x, dz = rim.z - p.z;
            d = Mathf.Max(1e-3f, Mathf.Sqrt(dx * dx + dz * dz));
            ux = dx / d;
            uz = dz / d;
            target = new Vector3(rim.x + ux * s.depthBias, rim.y + s.targetHeightEps, rim.z + uz * s.depthBias);
        }

        public static ComputedShot Compute(Vector3 release, float e, bool moving = false, bool airborne = false)
        {
            var s = GameConfig.I.shot;
            float g = GameConfig.I.Gravity;
            RimTargetFrom(release, out var target, out float ux, out float uz, out float d);

            float theta = LaunchAngleFor(d) + s.angleErrorScaleDeg * Mathf.Deg2Rad * e;
            var sol = ShotSolver.Solve(release, target, theta, g,
                s.maxLaunchAngleDeg * Mathf.Deg2Rad, s.descentMargin);

            bool degenerate = sol.velocity == Vector3.zero;
            Vector3 vel = degenerate
                ? new Vector3(ux * s.fallbackTossForward, s.fallbackTossUp, uz * s.fallbackTossForward)
                : sol.velocity;

            vel *= 1f + s.speedErrorScale * e;

            float sigmaDeg = s.yawSigmaPerErrorDeg * Mathf.Abs(e)
                + (moving ? s.yawSigmaMoveDeg : 0f)
                + (airborne ? s.yawSigmaAirDeg : 0f);
            if (sigmaDeg > 0f)
            {
                float psi = Gaussian() * sigmaDeg * Mathf.Deg2Rad;
                vel = Quaternion.AngleAxis(psi * Mathf.Rad2Deg, Vector3.up) * vel;
            }

            return new ComputedShot
            {
                velocity = vel,
                spin = new Vector3(-uz, 0f, ux) * s.backspinRadPerSec,
                flightTime = sol.flightTime,
                valid = sol.valid && !degenerate,
            };
        }

        /// <summary>Box-Muller standard normal.</summary>
        public static float Gaussian()
        {
            float u = 1f - Random.value;
            float v = Random.value;
            return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v);
        }
    }
}

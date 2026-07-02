using System.Collections.Generic;
using UnityEngine;

namespace HoopsFPS
{
    public enum PoseName
    {
        Idle, Moving, Holding, Carry, ShotSet, ReadyToCatch, Catching, Shooting, Passing,
    }

    public struct ArmTarget
    {
        public Vector3 hand;
        public Vector3 pole;
        public ArmTarget(Vector3 h, Vector3 p) { hand = h; pole = p; }
    }

    public struct Pose
    {
        public ArmTarget left;
        public ArmTarget right;
    }

    public class PoseKey
    {
        public float t;
        public Pose pose;
        public string evt;
    }

    public class PoseClip
    {
        public float duration;
        public PoseKey[] keys;
        public PoseName next;
        public float EventTime(string evt)
        {
            foreach (var k in keys)
                if (k.evt == evt) return k.t * duration;
            return -1f;
        }
    }

    /// <summary>
    /// Pose data in camera space — UNITY convention: +x right, +y up,
    /// +z FORWARD (the web build used -z forward; every z here is flipped).
    /// Hands cup the ball at the configured pocket/release points, never
    /// occupy it. Bottom screen edge at 70 deg FOV needs |y|/|z| under ~0.7.
    /// </summary>
    public static class ArmPoses
    {
        static readonly Vector3 PoleR = new Vector3(0.8f, -0.55f, 0.25f);
        static readonly Vector3 PoleL = new Vector3(-0.8f, -0.55f, 0.25f);

        static Pose P(float lx, float ly, float lz, float rx, float ry, float rz) => new Pose
        {
            left = new ArmTarget(new Vector3(lx, ly, lz), PoleL),
            right = new ArmTarget(new Vector3(rx, ry, rz), PoleR),
        };

        public static readonly Pose Idle = P(-0.26f, -0.34f, 0.5f, 0.26f, -0.34f, 0.5f);
        public static readonly Pose Moving = P(-0.24f, -0.3f, 0.46f, 0.24f, -0.3f, 0.46f);
        public static readonly Pose Holding = P(-0.22f, -0.28f, 0.44f, 0.28f, -0.3f, 0.48f);
        public static readonly Pose Carry = P(-0.15f, -0.3f, 0.46f, 0.15f, -0.3f, 0.46f);
        public static readonly Pose ShotSet = P(-0.02f, -0.16f, 0.36f, 0.14f, -0.26f, 0.38f);
        public static readonly Pose ShotRelease = P(-0.18f, -0.08f, 0.4f, 0.13f, 0.12f, 0.44f);
        public static readonly Pose Ready = P(-0.19f, -0.12f, 0.5f, 0.19f, -0.12f, 0.5f);
        static readonly Pose PassWind = P(-0.13f, -0.3f, 0.36f, 0.13f, -0.3f, 0.36f);
        static readonly Pose PassExtend = P(-0.15f, -0.18f, 0.6f, 0.15f, -0.18f, 0.6f);

        public static readonly Dictionary<PoseName, Pose> Static = new Dictionary<PoseName, Pose>
        {
            { PoseName.Idle, Idle },
            { PoseName.Moving, Moving },
            { PoseName.Holding, Holding },
            { PoseName.Carry, Carry },
            { PoseName.ShotSet, ShotSet },
            { PoseName.ReadyToCatch, Ready },
        };

        public static readonly Dictionary<PoseName, PoseClip> Clips = new Dictionary<PoseName, PoseClip>
        {
            {
                PoseName.Catching, new PoseClip
                {
                    duration = 0.16f,
                    next = PoseName.Holding,
                    keys = new[]
                    {
                        new PoseKey { t = 0f, pose = Ready },
                        new PoseKey { t = 0.6f, pose = Holding, evt = "attach" },
                        new PoseKey { t = 1f, pose = Holding },
                    },
                }
            },
            {
                PoseName.Shooting, new PoseClip
                {
                    duration = 0.2f,
                    next = PoseName.Idle,
                    keys = new[]
                    {
                        new PoseKey { t = 0f, pose = ShotSet },
                        new PoseKey { t = 0.85f, pose = ShotRelease, evt = "release" },
                        new PoseKey { t = 1f, pose = ShotRelease },
                    },
                }
            },
            {
                PoseName.Passing, new PoseClip
                {
                    duration = 0.24f,
                    next = PoseName.Idle,
                    keys = new[]
                    {
                        new PoseKey { t = 0f, pose = PassWind },
                        new PoseKey { t = 0.6f, pose = PassExtend, evt = "release" },
                        new PoseKey { t = 1f, pose = PassExtend },
                    },
                }
            },
        };

        public static float ClipEventTime(PoseName name, string evt) =>
            Clips.TryGetValue(name, out var clip) ? clip.EventTime(evt) : -1f;

        public static Pose SampleClip(PoseClip clip, float t)
        {
            var a = clip.keys[0];
            var b = clip.keys[clip.keys.Length - 1];
            for (int i = 0; i < clip.keys.Length - 1; i++)
            {
                if (t >= clip.keys[i].t && t <= clip.keys[i + 1].t)
                {
                    a = clip.keys[i];
                    b = clip.keys[i + 1];
                    break;
                }
            }
            float span = Mathf.Max(1e-5f, b.t - a.t);
            float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a.t) / span));
            return new Pose
            {
                left = new ArmTarget(
                    Vector3.Lerp(a.pose.left.hand, b.pose.left.hand, f),
                    Vector3.Lerp(a.pose.left.pole, b.pose.left.pole, f)),
                right = new ArmTarget(
                    Vector3.Lerp(a.pose.right.hand, b.pose.right.hand, f),
                    Vector3.Lerp(a.pose.right.pole, b.pose.right.pole, f)),
            };
        }
    }
}

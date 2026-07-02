using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Procedural first-person arms: analytic two-bone IK over data-driven
    /// poses, spring-blended, layered with walk bob, look lag, breathing,
    /// and the dribble hand-sync (right palm rides the ball's top). Purely
    /// visual; clip timing for launches lives in the gameplay controllers.
    /// </summary>
    public class PlayerArms : MonoBehaviour
    {
        public PoseName State { get; private set; } = PoseName.Idle;

        Transform _rig;
        ArmRig _left, _right;
        float _clipTime;
        PoseClip _clip;

        Vector3 _curL, _curR, _velL, _velR;
        Vector3 _poleL, _poleR;
        float _lagYaw, _lagYawVel, _lagPitch, _lagPitchVel, _breathe;

        public static PlayerArms Create(Transform cameraTransform)
        {
            var go = new GameObject("ArmsRig");
            go.transform.SetParent(cameraTransform, false);
            var arms = go.AddComponent<PlayerArms>();
            arms._rig = go.transform;
            arms._left = new ArmRig(go.transform, -1);
            arms._right = new ArmRig(go.transform, 1);
            arms._curL = ArmPoses.Idle.left.hand;
            arms._curR = ArmPoses.Idle.right.hand;
            return arms;
        }

        public void SetState(PoseName name)
        {
            if (_clip != null) return; // clips run to completion
            if (ArmPoses.Clips.TryGetValue(name, out var clip))
            {
                PlayClip(name);
                return;
            }
            State = name;
        }

        public void PlayClip(PoseName name)
        {
            if (!ArmPoses.Clips.TryGetValue(name, out var clip)) return;
            State = name;
            _clip = clip;
            _clipTime = 0f;
        }

        public void Tick(float dt, PlayerController player)
        {
            var a = GameConfig.I.arms;
            Pose pose;

            if (_clip != null)
            {
                _clipTime += dt;
                float t = Mathf.Min(1f, _clipTime / _clip.duration);
                pose = ArmPoses.SampleClip(_clip, t);
                if (t >= 1f)
                {
                    State = _clip.next;
                    _clip = null;
                }
            }
            else
            {
                if (State == PoseName.Idle || State == PoseName.Moving)
                    State = player.HorizontalSpeed > a.movingSpeedThreshold ? PoseName.Moving : PoseName.Idle;
                pose = ArmPoses.Static[State];
            }

            Vector3 targetL = pose.left.hand;
            Vector3 targetR = pose.right.hand;
            _poleL = pose.left.pole;
            _poleR = pose.right.pole;

            // Dribble hand-sync: glue the palm to the ball top through the
            // upper bounce, follow through below it.
            bool dribbling = player.Dribble.active;
            if (dribbling && State == PoseName.Holding)
            {
                float contact = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((player.Dribble.height01 - 0.45f) / 0.4f));
                if (contact > 0f)
                {
                    Vector3 camBall = player.Cam.transform.InverseTransformPoint(
                        player.Dribble.world + Vector3.up * (GameConfig.I.ball.radius + 0.02f));
                    targetR = Vector3.Lerp(targetR, camBall, contact);
                }
                else
                {
                    targetR.y += (player.Dribble.height01 - 0.5f) * GameConfig.I.possession.handSyncAmp;
                }
            }

            // Walk bob.
            float bobMul = dribbling ? 0.5f : 1f;
            float bob = Mathf.Min(1f, player.HorizontalSpeed / GameConfig.I.player.walkSpeed)
                * (player.IsGrounded ? 1f : 0.25f) * bobMul;
            float bx = Mathf.Sin(player.StridePhase) * a.bobAmpX * bob;
            float by = Mathf.Abs(Mathf.Sin(player.StridePhase)) * a.bobAmpY * bob;
            targetL += new Vector3(bx, by - Mathf.Sin(player.StridePhase) * a.bobAmpY * 0.3f * bob, 0f);
            targetR += new Vector3(bx, by + Mathf.Sin(player.StridePhase) * a.bobAmpY * 0.3f * bob, 0f);

            // Breathing.
            _breathe += dt * a.breatheHz * Mathf.PI * 2f;
            float br = Mathf.Sin(_breathe) * a.breatheAmp * (1f - bob);
            targetL.y += br;
            targetR.y += br;

            SpringTo(ref _curL, ref _velL, targetL, a.poseSpringOmega, dt);
            SpringTo(ref _curR, ref _velR, targetR, a.poseSpringOmega, dt);

            // Look lag: rig trails view deltas on a damped spring.
            _lagYaw -= player.YawDelta * Mathf.Deg2Rad * a.lagTrail;
            _lagPitch -= player.PitchDelta * Mathf.Deg2Rad * a.lagTrail;
            _lagYawVel += (-a.lagStiffness * _lagYaw - a.lagDamping * _lagYawVel) * dt;
            _lagPitchVel += (-a.lagStiffness * _lagPitch - a.lagDamping * _lagPitchVel) * dt;
            _lagYaw = Mathf.Clamp(_lagYaw + _lagYawVel * dt, -a.lagYawMax, a.lagYawMax);
            _lagPitch = Mathf.Clamp(_lagPitch + _lagPitchVel * dt, -a.lagPitchMax, a.lagPitchMax);
            _rig.localRotation = Quaternion.Euler(
                _lagPitch * Mathf.Rad2Deg, _lagYaw * Mathf.Rad2Deg, _lagYaw * Mathf.Rad2Deg * 0.35f);

            _left.Solve(_curL, _poleL);
            _right.Solve(_curR, _poleR);
        }

        static void SpringTo(ref Vector3 cur, ref Vector3 vel, Vector3 target, float omega, float dt)
        {
            vel += (omega * omega * (target - cur) - 2f * omega * vel) * dt;
            cur += vel * dt;
        }
    }

    /// <summary>One visual arm: joints + limbs posed by analytic two-bone IK.</summary>
    public class ArmRig
    {
        readonly int _side;
        readonly Vector3 _shoulder;
        readonly Transform _upper, _fore, _elbow, _hand;
        readonly Transform _parent;

        public ArmRig(Transform parent, int side)
        {
            _parent = parent;
            _side = side;
            var a = GameConfig.I.arms;
            _shoulder = new Vector3(side * a.shoulder.x, a.shoulder.y, a.shoulder.z);

            var jersey = ProceduralAssets.Mat(new Color(0.18f, 0.37f, 0.82f), 0.45f);
            var skin = ProceduralAssets.Mat(new Color(0.85f, 0.63f, 0.42f), 0.3f);

            _upper = Cyl(parent, "Upper", a.limbRadius, jersey);
            _fore = Cyl(parent, "Fore", a.limbRadius * 0.85f, skin);
            _elbow = Ball(parent, "Elbow", a.limbRadius * 0.95f, skin);
            _hand = Box(parent, "Hand", new Vector3(a.handSize, a.handSize * 1.25f, a.handSize * 0.5f), skin);
        }

        static Transform Cyl(Transform p, string n, float r, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = n;
            go.transform.SetParent(p, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = new Vector3(r * 2f, 0.5f, r * 2f);
            return go.transform;
        }

        static Transform Ball(Transform p, string n, float r, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = n;
            go.transform.SetParent(p, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = Vector3.one * (r * 2f);
            return go.transform;
        }

        static Transform Box(Transform p, string n, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = n;
            go.transform.SetParent(p, false);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = size;
            return go.transform;
        }

        public void Solve(Vector3 hand, Vector3 pole)
        {
            var a = GameConfig.I.arms;
            float l1 = a.upperArmLength, l2 = a.forearmLength;

            Vector3 toHand = hand - _shoulder;
            float dist = Mathf.Clamp(toHand.magnitude, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
            Vector3 n = toHand.sqrMagnitude > 1e-8f ? toHand.normalized : Vector3.down;
            Vector3 clampedHand = _shoulder + n * dist;

            float aLen = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
            float r = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - aLen * aLen));
            Vector3 p = pole - n * Vector3.Dot(pole, n);
            if (p.sqrMagnitude < 1e-8f) p = Vector3.down;
            p.Normalize();
            Vector3 elbow = _shoulder + n * aLen + p * r;

            PlaceSegment(_upper, _shoulder, elbow);
            PlaceSegment(_fore, elbow, clampedHand);
            _elbow.localPosition = elbow;

            Vector3 dir = (clampedHand - elbow).normalized;
            _hand.localPosition = clampedHand + dir * (a.handSize * 0.5f);
            _hand.localRotation =
                Quaternion.AngleAxis(_side * 28f, dir) * Quaternion.FromToRotation(Vector3.up, dir);
        }

        void PlaceSegment(Transform seg, Vector3 from, Vector3 to)
        {
            seg.localPosition = (from + to) * 0.5f;
            Vector3 d = to - from;
            float len = Mathf.Max(1e-4f, d.magnitude);
            var s = seg.localScale;
            seg.localScale = new Vector3(s.x, len * 0.5f, s.z); // cylinder height = 2*scaleY
            seg.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
        }
    }
}

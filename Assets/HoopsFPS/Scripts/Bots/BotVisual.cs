using UnityEngine;

namespace HoopsFPS
{
    public enum BotPose { Idle, Jog, Call, Hold, Catch, Shoot }

    /// <summary>
    /// Bot body with two rendering tiers:
    /// 1) Character asset tier — if a rigged prefab exists at
    ///    Resources/HoopsFPS/BotCharacter (e.g. a Mixamo import processed by
    ///    the included editor tool), it is instantiated and driven through an
    ///    Animator (Speed float; Call/Hold/Shoot/Catch bools/triggers).
    /// 2) Procedural tier — a pose-blended primitive body (jersey, head,
    ///    swinging limbs), so the game is complete with zero assets.
    /// Gameplay only ever talks to this class; the tiers are interchangeable.
    /// </summary>
    public class BotVisual : MonoBehaviour
    {
        public Transform Root => transform;

        BotPose _pose = (BotPose)(-1); // unset, so the first SetPose applies
        Animator _animator;
        bool _assetTier;

        // Procedural rig.
        Transform _torso, _head;
        Transform _armL, _armR, _foreL, _foreR, _legL, _legR, _shinL, _shinR;
        float _stride, _wave;

        // Blended channels: shoulderL/R pitch, shoulder lateral raise R,
        // elbows, lean.
        float _shL, _shR, _shLatR, _elb, _lean;
        float _tShL, _tShR, _tShLatR, _tElb, _tLean;

        public static BotVisual Create(Transform parent, Color jersey)
        {
            var go = new GameObject("BotVisual");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<BotVisual>();

            var prefab = Resources.Load<GameObject>("HoopsFPS/BotCharacter");
            if (prefab != null)
            {
                var inst = Instantiate(prefab, go.transform, false);
                v._animator = inst.GetComponentInChildren<Animator>();
                v._assetTier = v._animator != null;
            }
            if (!v._assetTier) v.BuildProceduralBody(jersey);
            v.SetPose(BotPose.Idle);
            return v;
        }

        public void SetPose(BotPose pose)
        {
            if (_pose == pose) return;
            _pose = pose;
            if (_assetTier && _animator != null)
            {
                _animator.SetBool("Call", pose == BotPose.Call);
                _animator.SetBool("Hold", pose == BotPose.Hold);
                if (pose == BotPose.Shoot) _animator.SetTrigger("Shoot");
                if (pose == BotPose.Catch) _animator.SetTrigger("Catch");
                return;
            }
            switch (pose)
            {
                case BotPose.Idle: SetTargets(0.15f, 0.15f, 0f, 0.5f, 0.02f); break;
                case BotPose.Jog: SetTargets(0.5f, 0.5f, 0f, 1.2f, 0.1f); break;
                case BotPose.Call: SetTargets(0.15f, 0f, 2.9f, 0.2f, 0.03f); break;
                case BotPose.Hold: SetTargets(1.05f, 1.05f, 0f, 1.25f, 0.04f); break;
                case BotPose.Catch: SetTargets(1.3f, 1.3f, 0f, 0.15f, 0.06f); break;
                case BotPose.Shoot: SetTargets(2.5f, 2.5f, 0f, 0.35f, -0.07f); break;
            }
        }

        void SetTargets(float shL, float shR, float latR, float elb, float lean)
        {
            _tShL = shL; _tShR = shR; _tShLatR = latR; _tElb = elb; _tLean = lean;
        }

        public void Tick(float dt, float speedH)
        {
            if (_assetTier)
            {
                if (_animator != null) _animator.SetFloat("Speed", speedH);
                return;
            }

            const float omega = 10f;
            _shL = Mathf.Lerp(_shL, _tShL, 1f - Mathf.Exp(-omega * dt));
            _shR = Mathf.Lerp(_shR, _tShR, 1f - Mathf.Exp(-omega * dt));
            _shLatR = Mathf.Lerp(_shLatR, _tShLatR, 1f - Mathf.Exp(-omega * dt));
            _elb = Mathf.Lerp(_elb, _tElb, 1f - Mathf.Exp(-omega * dt));
            _lean = Mathf.Lerp(_lean, _tLean, 1f - Mathf.Exp(-omega * dt));

            float jog = Mathf.Clamp01((speedH - 0.3f) / 0.6f);
            _stride += speedH * dt / 0.95f * Mathf.PI;
            _wave += dt * 2.3f * Mathf.PI * 2f;
            float swing = Mathf.Sin(_stride) * 0.7f * jog;
            float armSwing = _pose == BotPose.Idle || _pose == BotPose.Jog ? swing : 0f;
            float wave = _pose == BotPose.Call ? Mathf.Sin(_wave) * 0.18f : 0f;

            _torso.localRotation = Quaternion.Euler((_lean + jog * 0.02f) * Mathf.Rad2Deg, 0f, 0f);
            _armL.localRotation = Quaternion.Euler((-_shL - armSwing) * Mathf.Rad2Deg, 0f, 8f);
            _armR.localRotation = Quaternion.Euler((-_shR + armSwing + wave) * Mathf.Rad2Deg, 0f,
                -8f - _shLatR * Mathf.Rad2Deg);
            _foreL.localRotation = Quaternion.Euler(-_elb * Mathf.Rad2Deg, 0f, 0f);
            _foreR.localRotation = Quaternion.Euler((-_elb + wave) * Mathf.Rad2Deg, 0f, 0f);
            _legL.localRotation = Quaternion.Euler(swing * Mathf.Rad2Deg, 0f, 0f);
            _legR.localRotation = Quaternion.Euler(-swing * Mathf.Rad2Deg, 0f, 0f);
            float kneeL = Mathf.Max(0f, -Mathf.Sin(_stride)) * 0.9f * jog + 0.05f;
            float kneeR = Mathf.Max(0f, Mathf.Sin(_stride)) * 0.9f * jog + 0.05f;
            _shinL.localRotation = Quaternion.Euler(kneeL * Mathf.Rad2Deg, 0f, 0f);
            _shinR.localRotation = Quaternion.Euler(kneeR * Mathf.Rad2Deg, 0f, 0f);
        }

        void BuildProceduralBody(Color jerseyColor)
        {
            float H = 2f * (GameConfig.I.bot.capsuleHalfHeight + GameConfig.I.bot.capsuleRadius);
            var jersey = ProceduralAssets.Mat(jerseyColor, 0.4f);
            var skin = ProceduralAssets.Mat(new Color(0.85f, 0.63f, 0.42f), 0.3f);
            var shorts = ProceduralAssets.Mat(new Color(0.16f, 0.18f, 0.22f), 0.4f);
            var shoe = ProceduralAssets.Mat(new Color(0.95f, 0.95f, 0.95f), 0.5f);

            float hipY = H * 0.51f, shoulderY = H * 0.79f, headR = H * 0.073f;
            float upper = H * 0.16f, fore = H * 0.15f, thigh = hipY - H * 0.265f, shin = H * 0.22f;
            float limbR = H * 0.028f, legR = H * 0.036f;

            _torso = new GameObject("Torso").transform;
            _torso.SetParent(transform, false);
            _torso.localPosition = new Vector3(0f, hipY, 0f);
            ProceduralAssets.Primitive(PrimitiveType.Capsule, "Chest", _torso,
                new Vector3(0f, (shoulderY - hipY) * 0.55f, 0f),
                new Vector3(H * 0.21f, (shoulderY - hipY) * 0.62f, H * 0.14f), jersey);
            _head = ProceduralAssets.Primitive(PrimitiveType.Sphere, "Head", _torso,
                new Vector3(0f, shoulderY - hipY + headR * 1.6f, 0f),
                Vector3.one * (headR * 2f), skin).transform;
            // Eyes (forward = +Z for Unity convention).
            var eyeMat = ProceduralAssets.Mat(new Color(0.1f, 0.1f, 0.12f), 0.6f);
            ProceduralAssets.Primitive(PrimitiveType.Sphere, "EyeL", _head,
                new Vector3(-0.3f, 0.1f, 0.42f), Vector3.one * 0.14f, eyeMat);
            ProceduralAssets.Primitive(PrimitiveType.Sphere, "EyeR", _head,
                new Vector3(0.3f, 0.1f, 0.42f), Vector3.one * 0.14f, eyeMat);
            ProceduralAssets.Primitive(PrimitiveType.Cube, "Pelvis", transform,
                new Vector3(0f, hipY - 0.04f, 0f), new Vector3(H * 0.2f, H * 0.09f, H * 0.13f), shorts);

            Transform Limb(string name, Transform parent, Vector3 pivot, float len, float radius, Material mat, out Transform lower, float lowerLen, Material lowerMat, bool foot)
            {
                var piv = new GameObject(name).transform;
                piv.SetParent(parent, false);
                piv.localPosition = pivot;
                ProceduralAssets.Primitive(PrimitiveType.Capsule, name + "Seg", piv,
                    new Vector3(0f, -len / 2f, 0f), new Vector3(radius * 2f, len / 2f, radius * 2f), mat);
                var lowPiv = new GameObject(name + "Lower").transform;
                lowPiv.SetParent(piv, false);
                lowPiv.localPosition = new Vector3(0f, -len, 0f);
                ProceduralAssets.Primitive(PrimitiveType.Capsule, name + "LowerSeg", lowPiv,
                    new Vector3(0f, -lowerLen / 2f, 0f),
                    new Vector3(radius * 1.7f, lowerLen / 2f, radius * 1.7f), lowerMat);
                if (foot)
                {
                    ProceduralAssets.Primitive(PrimitiveType.Cube, name + "Foot", lowPiv,
                        new Vector3(0f, -lowerLen, radius * 1.4f),
                        new Vector3(radius * 2.4f, radius * 1.3f, radius * 4.4f), shoe);
                }
                lower = lowPiv;
                return piv;
            }

            float shX = H * 0.135f, hipX = H * 0.06f;
            _armL = Limb("ArmL", _torso, new Vector3(-shX, shoulderY - hipY, 0f), upper, limbR, jersey, out _foreL, fore, skin, false);
            _armR = Limb("ArmR", _torso, new Vector3(shX, shoulderY - hipY, 0f), upper, limbR, jersey, out _foreR, fore, skin, false);
            _legL = Limb("LegL", transform, new Vector3(-hipX, hipY, 0f), thigh, legR, shorts, out _shinL, shin, skin, true);
            _legR = Limb("LegR", transform, new Vector3(hipX, hipY, 0f), thigh, legR, shorts, out _shinR, shin, skin, true);
        }
    }
}

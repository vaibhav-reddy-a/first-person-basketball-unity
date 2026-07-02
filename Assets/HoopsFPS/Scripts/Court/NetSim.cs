using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Lightweight verlet-simulated net: rings of particles hung from the rim
    /// with structural + shear constraints, pushed aside by the ball. Renders
    /// as a tube-quad lattice mesh rebuilt per frame. Cheap (~100 particles)
    /// and sells every made basket.
    /// </summary>
    public class NetSim : MonoBehaviour
    {
        public BallController ball;

        const int Rings = 7;
        int _strands;
        Vector3[] _pos;
        Vector3[] _prev;
        bool[] _pinned;
        float[] _restRing;   // rest length to next ring (same strand)
        float[] _restShear;
        Mesh _mesh;
        Vector3[] _verts;
        int[] _tris;

        void Start()
        {
            var h = GameConfig.I.hoop;
            _strands = h.netStrands;
            int n = Rings * _strands;
            _pos = new Vector3[n];
            _prev = new Vector3[n];
            _pinned = new bool[n];
            _restRing = new float[Rings - 1];
            _restShear = new float[Rings - 1];

            for (int r = 0; r < Rings; r++)
            {
                float t = r / (float)(Rings - 1);
                float radius = Mathf.Lerp(h.rimInnerRadius, h.netBottomRadius, t);
                float y = -h.netDepth * t;
                for (int s = 0; s < _strands; s++)
                {
                    float a = (s + (r % 2) * 0.5f) / _strands * Mathf.PI * 2f;
                    int i = r * _strands + s;
                    _pos[i] = transform.position + new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                    _prev[i] = _pos[i];
                    _pinned[i] = r == 0;
                }
            }
            for (int r = 0; r < Rings - 1; r++)
            {
                _restRing[r] = Vector3.Distance(_pos[r * _strands], _pos[(r + 1) * _strands]);
                _restShear[r] = Vector3.Distance(_pos[r * _strands], _pos[(r + 1) * _strands + 1 % _strands]);
            }

            BuildMesh();
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float g = GameConfig.I.Gravity;
            Vector3 ballPos = ball != null ? ball.transform.position : Vector3.zero;
            float ballR = GameConfig.I.ball.radius + 0.015f;
            bool ballNear = ball != null &&
                (ballPos - transform.position).sqrMagnitude < 1.2f * 1.2f;

            // Verlet integrate.
            for (int i = 0; i < _pos.Length; i++)
            {
                if (_pinned[i]) continue;
                Vector3 p = _pos[i];
                Vector3 vel = (p - _prev[i]) * 0.985f; // damping
                _prev[i] = p;
                _pos[i] = p + vel + Vector3.down * (g * dt * dt);
            }

            // Constraints (few iterations are plenty at this scale).
            for (int iter = 0; iter < 3; iter++)
            {
                for (int r = 0; r < Rings - 1; r++)
                {
                    for (int s = 0; s < _strands; s++)
                    {
                        Constrain(r * _strands + s, (r + 1) * _strands + s, _restRing[r]);
                        Constrain(r * _strands + s, (r + 1) * _strands + (s + 1) % _strands, _restShear[r]);
                    }
                }
                if (ballNear)
                {
                    for (int i = 0; i < _pos.Length; i++)
                    {
                        if (_pinned[i]) continue;
                        Vector3 d = _pos[i] - ballPos;
                        float dist = d.magnitude;
                        if (dist < ballR && dist > 1e-5f)
                            _pos[i] = ballPos + d / dist * ballR;
                    }
                }
            }
        }

        void Constrain(int a, int b, float rest)
        {
            Vector3 d = _pos[b] - _pos[a];
            float dist = d.magnitude;
            if (dist < 1e-6f) return;
            Vector3 corr = d * ((dist - rest) / dist);
            if (_pinned[a]) _pos[b] -= corr;
            else if (_pinned[b]) _pos[a] += corr;
            else { _pos[a] += corr * 0.5f; _pos[b] -= corr * 0.5f; }
        }

        void BuildMesh()
        {
            _mesh = new Mesh { name = "NetMesh" };
            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            var m = ProceduralAssets.Mat(new Color(0.96f, 0.96f, 0.94f), 0.1f);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Each strand segment becomes a thin camera-independent quad pair
            // (a cross of two quads reads as a cord from all angles).
            int segs = (Rings - 1) * _strands * 2; // vertical + diagonal
            _verts = new Vector3[segs * 8];
            _tris = new int[segs * 12];
            for (int q = 0; q < segs * 2; q++)
            {
                int v = q * 4;
                int t = q * 6;
                _tris[t] = v; _tris[t + 1] = v + 1; _tris[t + 2] = v + 2;
                _tris[t + 3] = v; _tris[t + 4] = v + 2; _tris[t + 5] = v + 3;
            }
        }

        void LateUpdate()
        {
            const float w = 0.006f;
            int vi = 0;
            for (int r = 0; r < Rings - 1; r++)
            {
                for (int s = 0; s < _strands; s++)
                {
                    WriteCord(ref vi, _pos[r * _strands + s], _pos[(r + 1) * _strands + s], w);
                    WriteCord(ref vi, _pos[r * _strands + s], _pos[(r + 1) * _strands + (s + 1) % _strands], w);
                }
            }
            _mesh.Clear();
            // Mesh space is local: convert.
            var local = new Vector3[_verts.Length];
            var inv = transform.worldToLocalMatrix;
            for (int i = 0; i < _verts.Length; i++) local[i] = inv.MultiplyPoint3x4(_verts[i]);
            _mesh.vertices = local;
            _mesh.triangles = _tris;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        void WriteCord(ref int vi, Vector3 a, Vector3 b, float w)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 side1 = Vector3.Cross(dir, Vector3.up);
            if (side1.sqrMagnitude < 1e-4f) side1 = Vector3.right;
            side1 = side1.normalized * w;
            Vector3 side2 = Vector3.Cross(dir, side1).normalized * w;

            _verts[vi++] = a - side1; _verts[vi++] = a + side1;
            _verts[vi++] = b + side1; _verts[vi++] = b - side1;
            _verts[vi++] = a - side2; _verts[vi++] = a + side2;
            _verts[vi++] = b + side2; _verts[vi++] = b - side2;
        }
    }
}

using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Glass backboard with frame and shooter's square, true-torus rim with a
    /// 24-sphere collider ring (centers at innerRadius + tubeRadius, matching
    /// the visual exactly), padded stanchion, simulated net, score sensors.
    /// </summary>
    public static class HoopBuilder
    {
        public static void Build(Transform root, BallController ball)
        {
            var h = GameConfig.I.hoop;
            var rimCenter = new Vector3(0f, h.rimHeight, h.rimCenterZ);
            float faceZ = h.rimCenterZ - h.boardFaceOffset;
            float boardCenterY = h.boardBottomY + h.boardHeight / 2f;
            float ringRadius = h.rimInnerRadius + h.rimTubeRadius;

            var hoopRoot = new GameObject("Hoop").transform;
            hoopRoot.SetParent(root, false);

            // ---- backboard: tempered-glass look + white frame + square ----
            var glass = ProceduralAssets.Primitive(PrimitiveType.Cube, "Backboard", hoopRoot,
                new Vector3(0f, boardCenterY, faceZ - h.boardThickness / 2f),
                new Vector3(h.boardWidth, h.boardHeight, h.boardThickness),
                ProceduralAssets.Glass(new Color(0.85f, 0.92f, 1f, 0.28f)), true);
            glass.GetComponent<Collider>().material = new PhysicsMaterial("BoardMat")
            {
                bounciness = h.boardBounciness,
                dynamicFriction = h.boardFriction,
                staticFriction = h.boardFriction,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            SurfaceMarker.Mark(glass, SurfaceKind.Backboard);

            var frameMat = ProceduralAssets.Mat(Color.white, 0.5f, 0.1f);
            void FrameBar(Vector3 pos, Vector3 scale) =>
                ProceduralAssets.Primitive(PrimitiveType.Cube, "BoardFrame", hoopRoot, pos, scale, frameMat);
            float fz = faceZ + 0.004f;
            FrameBar(new Vector3(0f, h.boardBottomY + 0.02f, fz), new Vector3(h.boardWidth, 0.05f, 0.02f));
            FrameBar(new Vector3(0f, h.boardBottomY + h.boardHeight - 0.02f, fz), new Vector3(h.boardWidth, 0.05f, 0.02f));
            FrameBar(new Vector3(-h.boardWidth / 2f + 0.02f, boardCenterY, fz), new Vector3(0.05f, h.boardHeight, 0.02f));
            FrameBar(new Vector3(h.boardWidth / 2f - 0.02f, boardCenterY, fz), new Vector3(0.05f, h.boardHeight, 0.02f));

            var squareMat = ProceduralAssets.Mat(new Color(0.85f, 0.3f, 0.12f), 0.4f);
            float sqW = 0.59f, sqH = 0.45f;
            FrameBarColored(hoopRoot, new Vector3(0f, h.rimHeight, fz), new Vector3(sqW, 0.025f, 0.015f), squareMat);
            FrameBarColored(hoopRoot, new Vector3(0f, h.rimHeight + sqH, fz), new Vector3(sqW, 0.025f, 0.015f), squareMat);
            FrameBarColored(hoopRoot, new Vector3(-sqW / 2f, h.rimHeight + sqH / 2f, fz), new Vector3(0.025f, sqH, 0.015f), squareMat);
            FrameBarColored(hoopRoot, new Vector3(sqW / 2f, h.rimHeight + sqH / 2f, fz), new Vector3(0.025f, sqH, 0.015f), squareMat);

            // ---- rim: true torus mesh + sphere collider ring ----
            var rimGo = new GameObject("Rim");
            rimGo.transform.SetParent(hoopRoot, false);
            rimGo.transform.position = rimCenter;
            var mf = rimGo.AddComponent<MeshFilter>();
            mf.sharedMesh = ProceduralAssets.Torus(ringRadius, h.rimTubeRadius);
            var mr = rimGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ProceduralAssets.Mat(new Color(0.9f, 0.32f, 0.1f), 0.6f, 0.7f);

            var rimMat = new PhysicsMaterial("RimMat")
            {
                bounciness = h.rimBounciness,
                dynamicFriction = h.rimFriction,
                staticFriction = h.rimFriction,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            for (int i = 0; i < h.rimColliderCount; i++)
            {
                float a = i / (float)h.rimColliderCount * Mathf.PI * 2f;
                var seg = new GameObject("RimCollider");
                seg.transform.SetParent(rimGo.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(a) * ringRadius, 0f, Mathf.Sin(a) * ringRadius);
                var sc = seg.AddComponent<SphereCollider>();
                sc.radius = h.rimTubeRadius;
                sc.material = rimMat;
                SurfaceMarker.Mark(seg, SurfaceKind.Rim);
            }

            // ---- stanchion: padded pole + arm behind the baseline ----
            var padMat = ProceduralAssets.Mat(new Color(0.16f, 0.27f, 0.45f), 0.3f);
            var steelMat = ProceduralAssets.Mat(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.8f);
            float poleZ = -0.7f;
            var pole = ProceduralAssets.Primitive(PrimitiveType.Cylinder, "Pole", hoopRoot,
                new Vector3(0f, 1.9f, poleZ), new Vector3(0.18f, 1.9f, 0.18f), steelMat, true);
            SurfaceMarker.Mark(pole, SurfaceKind.Backboard);
            ProceduralAssets.Primitive(PrimitiveType.Cube, "PolePad", hoopRoot,
                new Vector3(0f, 0.9f, poleZ), new Vector3(0.42f, 1.8f, 0.42f), padMat);
            float armLen = faceZ - h.boardThickness - poleZ;
            ProceduralAssets.Primitive(PrimitiveType.Cube, "Arm", hoopRoot,
                new Vector3(0f, 3.45f, poleZ + armLen / 2f), new Vector3(0.12f, 0.12f, armLen), steelMat);
            ProceduralAssets.Primitive(PrimitiveType.Cube, "BoardPad", hoopRoot,
                new Vector3(0f, h.boardBottomY - 0.04f, faceZ - h.boardThickness / 2f),
                new Vector3(h.boardWidth * 0.7f, 0.08f, h.boardThickness + 0.04f), padMat);

            // ---- simulated net ----
            var net = new GameObject("Net");
            net.transform.SetParent(hoopRoot, false);
            net.transform.position = rimCenter + Vector3.down * h.rimTubeRadius;
            var sim = net.AddComponent<NetSim>();
            sim.ball = ball;

            // ---- score sensors ----
            var sensors = new GameObject("ScoringSensors");
            sensors.transform.SetParent(hoopRoot, false);
            var scoring = sensors.AddComponent<ScoringSensors>();
            scoring.ball = ball;
            MakeSensor(sensors.transform, rimCenter + Vector3.up * h.scoreSensorTopOffset,
                h.scoreSensorRadius, scoring, true);
            MakeSensor(sensors.transform, rimCenter + Vector3.down * h.scoreSensorBottomOffset,
                h.scoreSensorRadius, scoring, false);
        }

        static void FrameBarColored(Transform parent, Vector3 pos, Vector3 scale, Material m) =>
            ProceduralAssets.Primitive(PrimitiveType.Cube, "SquareBar", parent, pos, scale, m);

        static void MakeSensor(Transform parent, Vector3 pos, float radius, ScoringSensors scoring, bool top)
        {
            var go = new GameObject(top ? "SensorTop" : "SensorBottom");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            // Thin disc region; a capsule shorter than its diameter degrades
            // to a sphere, so use a box.
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(radius * 2f, 0.04f, radius * 2f);
            col.isTrigger = true;
            var s = go.AddComponent<ScoreSensorTrigger>();
            s.scoring = scoring;
            s.isTop = top;
        }
    }

    public class ScoreSensorTrigger : MonoBehaviour
    {
        public ScoringSensors scoring;
        public bool isTop;

        void OnTriggerEnter(Collider other)
        {
            var ball = other.GetComponentInParent<BallController>();
            if (ball == null || scoring == null) return;
            if (isTop) scoring.OnTopSensor(ball);
            else scoring.OnBottomSensor(ball);
        }
    }
}

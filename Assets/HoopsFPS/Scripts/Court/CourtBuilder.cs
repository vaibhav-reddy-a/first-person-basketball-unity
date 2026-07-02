using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Builds the gym: wood floor with painted lines (procedural texture),
    /// surrounding apron, walls, simple bleachers, ceiling fixtures, and the
    /// out-of-bounds trigger ring. Production look without external assets.
    /// </summary>
    public static class CourtBuilder
    {
        public static void Build(Transform root, BallController ball)
        {
            var c = GameConfig.I.court;
            float planeW = c.width + 2f * c.apron;
            float planeL = c.length + 2f * c.apron;
            float centerZ = c.length / 2f;

            var courtRoot = new GameObject("Court").transform;
            courtRoot.SetParent(root, false);

            // ---- floor ----
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); // 10x10 default
            floor.name = "CourtFloor";
            floor.transform.SetParent(courtRoot, false);
            floor.transform.position = new Vector3(0f, 0f, centerZ);
            floor.transform.localScale = new Vector3(planeW / 10f, 1f, planeL / 10f);
            var floorMat = ProceduralAssets.TexturedMat(ProceduralAssets.CourtTexture(), 0.55f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
            SetupFloorPhysics(floor);
            SurfaceMarker.Mark(floor, SurfaceKind.Floor);

            // Concrete surround beyond the apron so misses still land on floor.
            var surround = GameObject.CreatePrimitive(PrimitiveType.Plane);
            surround.name = "Surround";
            surround.transform.SetParent(courtRoot, false);
            surround.transform.position = new Vector3(0f, -0.01f, centerZ);
            surround.transform.localScale = new Vector3(8f, 1f, 8f);
            surround.GetComponent<MeshRenderer>().sharedMaterial =
                ProceduralAssets.Mat(new Color(0.22f, 0.25f, 0.29f), 0.2f);
            SetupFloorPhysics(surround);
            SurfaceMarker.Mark(surround, SurfaceKind.Floor);

            // ---- gym shell: walls, ceiling, bleachers ----
            // A downloaded arena/environment prefab at
            // Resources/HoopsFPS/Environment replaces the procedural shell.
            // Floor, lines, hoop and OOB stay code-built — they're gameplay
            // surfaces and must match the physics exactly.
            var envPrefab = Resources.Load<GameObject>("HoopsFPS/Environment");
            if (envPrefab != null)
            {
                var env = Object.Instantiate(envPrefab, courtRoot, false);
                env.name = "EnvironmentOverride";
                env.transform.position = new Vector3(0f, 0f, centerZ);
            }
            else
            {
                BuildGymShell(courtRoot, centerZ);
            }

            // ---- out-of-bounds trigger ring + under-floor catcher ----
            var oob = GameConfig.I.oob;
            float xEdge = planeW / 2f + oob.sensorMargin;
            float zLo = -c.apron - oob.sensorMargin;
            float zHi = c.length + c.apron + oob.sensorMargin;
            MakeOobTrigger(courtRoot, ball, new Vector3(xEdge + 2f, 15f, centerZ), new Vector3(4f, 30f, zHi - zLo + 8f));
            MakeOobTrigger(courtRoot, ball, new Vector3(-(xEdge + 2f), 15f, centerZ), new Vector3(4f, 30f, zHi - zLo + 8f));
            MakeOobTrigger(courtRoot, ball, new Vector3(0f, 15f, zHi + 2f), new Vector3(2f * xEdge + 8f, 30f, 4f));
            MakeOobTrigger(courtRoot, ball, new Vector3(0f, 15f, zLo - 2f), new Vector3(2f * xEdge + 8f, 30f, 4f));
            MakeOobTrigger(courtRoot, ball, new Vector3(0f, -4f, centerZ), new Vector3(120f, 2f, 120f));
        }

        static void SetupFloorPhysics(GameObject floor)
        {
            var c = GameConfig.I.court;
            var col = floor.GetComponent<Collider>();
            col.material = new PhysicsMaterial("FloorMat")
            {
                bounciness = c.floorBounciness,
                dynamicFriction = c.floorFriction,
                staticFriction = c.floorFriction,
                bounceCombine = PhysicsMaterialCombine.Average,
                frictionCombine = PhysicsMaterialCombine.Average,
            };
        }

        static void BuildGymShell(Transform parent, float centerZ)
        {
            var wallMat = ProceduralAssets.Mat(new Color(0.78f, 0.74f, 0.66f), 0.15f);
            var trimMat = ProceduralAssets.Mat(new Color(0.16f, 0.27f, 0.45f), 0.3f);
            var seatMat = ProceduralAssets.Mat(new Color(0.2f, 0.35f, 0.6f), 0.35f);
            float W = 34f, L = 34f, H = 9f;

            // Walls (with a dark lower trim band like real gyms).
            void Wall(Vector3 pos, Vector3 scale)
            {
                ProceduralAssets.Primitive(PrimitiveType.Cube, "Wall", parent, pos, scale, wallMat, true);
                var trimPos = new Vector3(pos.x, 1.1f, pos.z);
                var trimScale = new Vector3(
                    scale.x > scale.z ? scale.x : 0.12f, 2.2f,
                    scale.z > scale.x ? scale.z : 0.12f);
                ProceduralAssets.Primitive(PrimitiveType.Cube, "WallTrim", parent, trimPos, trimScale, trimMat);
            }

            Wall(new Vector3(0f, H / 2f, centerZ - L / 2f), new Vector3(W, H, 0.3f));
            Wall(new Vector3(0f, H / 2f, centerZ + L / 2f), new Vector3(W, H, 0.3f));
            Wall(new Vector3(-W / 2f, H / 2f, centerZ), new Vector3(0.3f, H, L));
            Wall(new Vector3(W / 2f, H / 2f, centerZ), new Vector3(0.3f, H, L));

            // Ceiling + simple light fixtures.
            ProceduralAssets.Primitive(PrimitiveType.Cube, "Ceiling", parent,
                new Vector3(0f, H, centerZ), new Vector3(W, 0.3f, L),
                ProceduralAssets.Mat(new Color(0.35f, 0.36f, 0.4f), 0.1f));
            var fixtureMat = ProceduralAssets.Mat(Color.white, 0.1f);
            if (fixtureMat.HasProperty("_EmissionColor"))
            {
                fixtureMat.EnableKeyword("_EMISSION");
                fixtureMat.SetColor("_EmissionColor", Color.white * 2.2f);
            }
            for (int ix = -1; ix <= 1; ix++)
            {
                for (int iz = 0; iz < 3; iz++)
                {
                    ProceduralAssets.Primitive(PrimitiveType.Cube, "LightFixture", parent,
                        new Vector3(ix * 9f, H - 0.35f, centerZ - 9f + iz * 9f),
                        new Vector3(2.4f, 0.12f, 1.1f), fixtureMat);
                }
            }

            // Bleachers along both sidelines: stepped rows.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < 5; row++)
                {
                    float x = side * (GameConfig.I.court.width / 2f + 3.2f + row * 0.9f);
                    ProceduralAssets.Primitive(PrimitiveType.Cube, "Bleacher", parent,
                        new Vector3(x, 0.25f + row * 0.45f, centerZ),
                        new Vector3(0.85f, 0.5f + row * 0.9f, 22f), seatMat, true);
                }
            }
        }

        static void MakeOobTrigger(Transform parent, BallController ball, Vector3 pos, Vector3 size)
        {
            var go = new GameObject("OobTrigger");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            var t = go.AddComponent<OobTrigger>();
            t.ball = ball;
        }
    }

    public class OobTrigger : MonoBehaviour
    {
        public BallController ball;

        void OnTriggerEnter(Collider other)
        {
            if (ball == null) return;
            if (other.GetComponentInParent<BallController>() != ball) return;
            GameEvents.EmitOutOfBounds(ball.transform.position);
            ball.ScheduleOobRespawn();
        }
    }
}

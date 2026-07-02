using UnityEngine;

namespace HoopsFPS
{
    /// <summary>
    /// Code-generated production assets: PBR materials (URP with Built-in
    /// fallback), the wood court texture with painted lines, the pebbled
    /// basketball albedo with seams, and a true torus mesh for the rim.
    /// Everything an artist would normally paint, synthesized at startup.
    /// </summary>
    public static class ProceduralAssets
    {
        static Shader _lit;
        static Shader Lit
        {
            get
            {
                if (_lit == null)
                {
                    _lit = Shader.Find("Universal Render Pipeline/Lit");
                    if (_lit == null) _lit = Shader.Find("Standard");
                }
                return _lit;
            }
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static void SetTexture(Material m, Texture2D t)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
        }

        public static Material Mat(Color color, float smoothness = 0.4f, float metallic = 0f)
        {
            var m = new Material(Lit);
            SetColor(m, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        public static Material TexturedMat(Texture2D tex, float smoothness = 0.4f)
        {
            var m = Mat(Color.white, smoothness);
            SetTexture(m, tex);
            return m;
        }

        /// <summary>Transparent glass (backboard). Handles URP keyword setup.</summary>
        public static Material Glass(Color tint)
        {
            var m = new Material(Lit);
            SetColor(m, tint);
            if (m.HasProperty("_Surface"))
            {
                // URP transparent surface incantation.
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                // Built-in Standard transparent.
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.95f);
            return m;
        }

        // ---------------------------------------------------------------
        // Court floor: hardwood planks + painted key, lines, arcs.
        // World mapping: x in [-halfW-apron, halfW+apron], z in [-apron, length+apron].
        // ---------------------------------------------------------------
        public static Texture2D CourtTexture(int size = 2048)
        {
            var c = GameConfig.I.court;
            float xMin = -(c.width / 2f + c.apron);
            float xMax = c.width / 2f + c.apron;
            float zMin = -c.apron;
            float zMax = c.length + c.apron;
            int W = size;
            int H = Mathf.RoundToInt(size * (zMax - zMin) / (xMax - xMin));
            float pxPerM = W / (xMax - xMin);

            var apronCol = new Color32(0x5b, 0x67, 0x70, 255);
            var wood = new Color32(0xc8, 0x90, 0x58, 255);
            var woodDark = new Color32(0xbd, 0x85, 0x4e, 255);
            var keyCol = new Color32(0xb3, 0x50, 0x2e, 255);
            var lineCol = new Color32(0xf5, 0xf0, 0xe6, 255);

            var px = new Color32[W * H];
            float lineW = c.lineWidth;
            float rimZ = GameConfig.I.hoop.rimCenterZ;
            float cornerX = c.width / 2f - c.cornerThreeOffset;
            float r3 = c.threePointRadius;
            float zJoin = rimZ + Mathf.Sqrt(Mathf.Max(0f, r3 * r3 - cornerX * cornerX));

            for (int y = 0; y < H; y++)
            {
                float wz = zMin + (zMax - zMin) * y / (H - 1);
                for (int x = 0; x < W; x++)
                {
                    float wx = xMin + (xMax - xMin) * x / (W - 1);
                    Color32 col = apronCol;
                    bool onCourt = Mathf.Abs(wx) <= c.width / 2f && wz >= 0f && wz <= c.length;

                    if (onCourt)
                    {
                        // Plank pattern: 0.12m planks with staggered rows and
                        // per-plank tone variation — reads as real hardwood.
                        int row = Mathf.FloorToInt(wx / 0.12f);
                        float stagger = (row % 3) * 1.37f;
                        int plank = Mathf.FloorToInt((wz + stagger) / 1.8f);
                        float n = Hash(row * 73856093 ^ plank * 19349663);
                        col = Color32.Lerp(wood, woodDark, 0.25f + 0.5f * n);
                        // Fine grain.
                        float grain = Mathf.PerlinNoise(wx * 18f, wz * 2.2f) * 0.07f;
                        col = Color32.Lerp(col, woodDark, grain);

                        bool inKey = Mathf.Abs(wx) <= c.keyWidth / 2f && wz <= c.keyLength;
                        if (inKey) col = Color32.Lerp(keyCol, new Color32(0xa0, 0x46, 0x28, 255), n * 0.3f);
                    }

                    // Painted lines.
                    bool line = false;
                    // Boundary.
                    line |= onCourt && (Near(Mathf.Abs(wx), c.width / 2f, lineW) || Near(wz, 0f, lineW) || Near(wz, c.length, lineW));
                    // Key box.
                    line |= wz >= 0f && wz <= c.keyLength + lineW &&
                            (Near(Mathf.Abs(wx), c.keyWidth / 2f, lineW) && wz <= c.keyLength ||
                             Near(wz, c.keyLength, lineW) && Mathf.Abs(wx) <= c.keyWidth / 2f);
                    // FT circle.
                    line |= Near(Mathf.Sqrt(wx * wx + (wz - c.keyLength) * (wz - c.keyLength)), c.ftCircleRadius, lineW);
                    // Center semicircle.
                    line |= wz <= c.length && Near(Mathf.Sqrt(wx * wx + (wz - c.length) * (wz - c.length)), c.centerCircleRadius, lineW);
                    // Three-point arc + corner lines.
                    float dRim = Mathf.Sqrt(wx * wx + (wz - rimZ) * (wz - rimZ));
                    line |= wz >= zJoin && Near(dRim, r3, lineW) && Mathf.Abs(wx) <= cornerX + lineW;
                    line |= wz >= 0f && wz <= zJoin && Near(Mathf.Abs(wx), cornerX, lineW);

                    if (line && onCourt) col = lineCol;
                    px[y * W + x] = col;
                }
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 8;
            return tex;
        }

        static bool Near(float v, float target, float halfWidth) =>
            Mathf.Abs(v - target) <= halfWidth;

        static float Hash(int n)
        {
            n = (n << 13) ^ n;
            return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
        }

        // ---------------------------------------------------------------
        // Basketball albedo: pebbled orange leather + black channel seams,
        // drawn in standard sphere UV space (u = longitude, v = latitude).
        // ---------------------------------------------------------------
        public static Texture2D BasketballTexture(int size = 512)
        {
            var orange = new Color(0.85f, 0.42f, 0.18f);
            var darkOrange = new Color(0.72f, 0.33f, 0.13f);
            var seam = new Color(0.12f, 0.08f, 0.06f);
            var px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1);          // latitude 0..1
                float lat = (v - 0.5f) * Mathf.PI;        // -pi/2..pi/2
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1);      // longitude 0..1
                    float lon = u * 2f * Mathf.PI;

                    // Pebble grain.
                    float pebble = Mathf.PerlinNoise(u * 90f, v * 45f);
                    Color col = Color.Lerp(orange, darkOrange, pebble * 0.55f);

                    // Seams: two meridians, the equator, and two curved
                    // channel seams (offset sine bands) like a real ball.
                    float w = 0.012f;
                    bool s = Mathf.Abs(v - 0.5f) < w;                                  // equator
                    s |= Mathf.Min(Mathf.Abs(u - 0.25f), Mathf.Abs(u - 0.75f)) < w;    // meridians
                    float curve = 0.18f * Mathf.Cos(lat);
                    s |= Mathf.Abs(Repeat01(u) - (0.5f + curve)) < w * 1.1f;
                    s |= Mathf.Abs(Repeat01(u + 0.5f) - (0.5f + curve)) < w * 1.1f;
                    if (s) col = seam;

                    px[y * size + x] = col;
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.SetPixels(px);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        static float Repeat01(float v) => v - Mathf.Floor(v);

        // ---------------------------------------------------------------
        // True torus mesh for the rim (no asset needed).
        // ---------------------------------------------------------------
        public static Mesh Torus(float ringRadius, float tubeRadius, int ringSeg = 48, int tubeSeg = 12)
        {
            var mesh = new Mesh();
            int vcount = (ringSeg + 1) * (tubeSeg + 1);
            var verts = new Vector3[vcount];
            var norms = new Vector3[vcount];
            var uvs = new Vector2[vcount];
            var tris = new int[ringSeg * tubeSeg * 6];

            for (int i = 0; i <= ringSeg; i++)
            {
                float a = i / (float)ringSeg * Mathf.PI * 2f;
                var center = new Vector3(Mathf.Cos(a) * ringRadius, 0f, Mathf.Sin(a) * ringRadius);
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= tubeSeg; j++)
                {
                    float b = j / (float)tubeSeg * Mathf.PI * 2f;
                    var n = outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    int idx = i * (tubeSeg + 1) + j;
                    verts[idx] = center + n * tubeRadius;
                    norms[idx] = n;
                    uvs[idx] = new Vector2(i / (float)ringSeg, j / (float)tubeSeg);
                }
            }
            int t = 0;
            for (int i = 0; i < ringSeg; i++)
            {
                for (int j = 0; j < tubeSeg; j++)
                {
                    int a0 = i * (tubeSeg + 1) + j;
                    int a1 = a0 + tubeSeg + 1;
                    tris[t++] = a0; tris[t++] = a1; tris[t++] = a0 + 1;
                    tris[t++] = a1; tris[t++] = a1 + 1; tris[t++] = a0 + 1;
                }
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent,
            Vector3 localPos, Vector3 localScale, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
            }
            return go;
        }
    }
}

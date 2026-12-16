using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The monster: "Ghost Girl Slendrina" by DemonKun (CC BY 4.0). The file is one rigid low-detail mesh, so it is
/// rounded off, given bones, and its texture is repainted with dirt, blood and torn edges.
/// </summary>
public static partial class StoreBuilder
{
    const string GhostDir = Root + "/Models/GhostGirl";
    enum Part { Dress, Arm, Hand, Hair, Head, Neck }

    class Soup
    {
        public readonly List<Vector3> p = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<Part> part = new List<Part>();
        public List<int> tri = new List<int>();
    }

    static GhostRig BuildGhost(Transform root)
    {
        var soup = LoadGhost();
        var mat = GhostMaterial(soup);
        // The hands already have plenty of detail. Everything else is smoothed.
        for (int i = 0; i < 3; i++) Refine(soup);

        var body = new GameObject("Visual").transform;
        body.SetParent(root, false);
        var bones = new List<Transform>();
        Transform Bone(string name, Transform parent, float x, float y, float z)
        {
            var b = new GameObject(name).transform;
            b.SetParent(parent, false);
            b.position = body.TransformPoint(new Vector3(x, y, z));
            bones.Add(b);
            return b;
        }
        var rig = body.gameObject.AddComponent<GhostRig>();
        rig.root = root;
        var hips = Bone("Hips", body, 0, 1.05f, 0);             // 0
        rig.chest = Bone("Chest", hips, 0, 1.2f, 0);            // 1
        rig.neck = Bone("Neck", rig.chest, 0, 1.57f, -0.01f);   // 2
        rig.jaw = Bone("Jaw", rig.neck, 0, 1.66f, 0.05f);       // 3
        var s0 = Bone("Skirt 1", hips, 0, 0.95f, 0);            // 4
        var s1 = Bone("Skirt 2", s0, 0, 0.62f, 0);              // 5
        var s2 = Bone("Skirt 3", s1, 0, 0.32f, 0);              // 6
        var h0 = Bone("Hair 1", rig.neck, 0, 1.62f, -0.06f);    // 7
        var h1 = Bone("Hair 2", h0, 0, 1.47f, -0.08f);          // 8
        rig.skirt = new[] { s0, s1, s2 };
        rig.hair = new[] { h0, h1 };
        rig.upperArm = new Transform[2]; rig.foreArm = new Transform[2]; rig.hand = new Transform[2];
        for (int i = 0; i < 2; i++)                             // 9-11 and 12-14
        {
            float s = i == 0 ? -1 : 1;
            rig.upperArm[i] = Bone("Upper arm", rig.chest, s * 0.15f, 1.52f, 0f);
            rig.foreArm[i] = Bone("Forearm", rig.upperArm[i], s * 0.245f, 1.22f, -0.04f);
            rig.hand[i] = Bone("Hand", rig.foreArm[i], s * 0.325f, 0.87f, 0.08f);
        }
        rig.face = new GameObject("Face").transform;
        rig.face.SetParent(rig.neck, false);
        rig.face.position = body.TransformPoint(new Vector3(0, 1.71f, 0.08f));

        // Weights come straight from where each point is.
        float Step(float from, float to, float v) { float t = Mathf.Clamp01((v - from) / (to - from)); return t * t * (3 - 2 * t); }
        BoneWeight Two(int a, int b, float toB) => new BoneWeight { boneIndex0 = a, weight0 = 1 - toB, boneIndex1 = b, weight1 = toB };
        var weights = new BoneWeight[soup.p.Count];
        for (int i = 0; i < weights.Length; i++)
        {
            var p = soup.p[i];
            int arm = p.x < 0 ? 9 : 12;
            switch (soup.part[i])
            {
                case Part.Dress:
                    weights[i] = p.y > 1.05f ? Two(0, 1, Step(1.05f, 1.3f, p.y)) : p.y > 0.8f ? Two(4, 0, Step(0.8f, 1.05f, p.y))
                               : p.y > 0.47f ? Two(5, 4, Step(0.47f, 0.8f, p.y)) : Two(6, 5, Step(0.15f, 0.47f, p.y));
                    break;
                case Part.Arm: weights[i] = p.y > 1.02f ? Two(arm + 1, arm, Step(1.14f, 1.3f, p.y)) : Two(arm + 2, arm + 1, Step(0.85f, 0.9f, p.y)); break;
                case Part.Hand: weights[i] = Two(arm + 2, arm + 2, 0); break;
                case Part.Hair: weights[i] = p.y > 1.5f ? Two(7, 2, Step(1.5f, 1.68f, p.y)) : Two(8, 7, Step(1.3f, 1.5f, p.y)); break;
                case Part.Head: weights[i] = Two(2, 3, (1 - Step(1.635f, 1.70f, p.y)) * Step(-0.02f, 0.03f, p.z)); break;
                default: weights[i] = Two(2, 1, 1 - Step(1.5f, 1.6f, p.y)); break;
            }
        }

        var mesh = new Mesh { name = "Ghost" };
        mesh.SetVertices(soup.p); mesh.SetNormals(soup.n); mesh.SetUVs(0, soup.uv);
        mesh.SetTriangles(soup.tri, 0);
        mesh.boneWeights = weights;
        mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * body.localToWorldMatrix).ToArray();
        mesh.RecalculateBounds();
        meshes.Add(mesh);
        var skin = body.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = mesh;
        skin.bones = bones.ToArray();
        skin.rootBone = hips;
        skin.sharedMaterial = mat;
        skin.quality = SkinQuality.Bone2;
        skin.updateWhenOffscreen = true;
        return rig;
    }

    /// <summary>Reads the model, stands it on the floor at 1.85 m facing +Z, and works out which piece is which.</summary>
    static Soup LoadGhost()
    {
        var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GhostDir + "/scene.gltf"));
        var mf = go.GetComponentInChildren<MeshFilter>();
        var src = mf.sharedMesh;
        var pts = src.vertices.Select(v => mf.transform.TransformPoint(v)).ToArray();
        var nrm = src.normals.Select(v => mf.transform.TransformDirection(v).normalized).ToArray();
        var uv = src.uv;
        var tri = src.triangles;
        Object.DestroyImmediate(go);

        float lo = pts.Min(p => p.y), k = 1.85f / (pts.Max(p => p.y) - lo), cx = (pts.Min(p => p.x) + pts.Max(p => p.x)) / 2;
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector3(pts[i].x - cx, pts[i].y - lo, pts[i].z) * k;

        // Points that sit in the same place belong together, and so does everything joined by triangles.
        var id = new int[pts.Length];
        var seen = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < pts.Length; i++)
        {
            var key = Vector3Int.RoundToInt(pts[i] * 5000f);
            if (!seen.TryGetValue(key, out id[i])) seen[key] = id[i] = i;
        }
        var up = Enumerable.Range(0, pts.Length).ToArray();
        int Find(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
        for (int t = 0; t < tri.Length; t += 3) { up[Find(id[tri[t]])] = Find(id[tri[t + 1]]); up[Find(id[tri[t + 1]])] = Find(id[tri[t + 2]]); }

        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(GhostDir + "/textures/SlendrinaDiffuseMap_baseColor.png"));
        var soup = new Soup();
        var parts = new Dictionary<int, Part>();
        foreach (var g in Enumerable.Range(0, pts.Length).GroupBy(i => Find(id[i])))
        {
            float y0 = g.Min(i => pts[i].y), y1 = g.Max(i => pts[i].y), x = g.Average(i => pts[i].x);
            // Colour is read inside the triangles, because the corners sit on the black edges of the texture.
            var tris = Enumerable.Range(0, tri.Length / 3).Where(t => Find(id[tri[t * 3]]) == g.Key).ToArray();
            float shade = tris.Average(t => tex.GetPixelBilinear((uv[tri[t * 3]].x + uv[tri[t * 3 + 1]].x + uv[tri[t * 3 + 2]].x) / 3, (uv[tri[t * 3]].y + uv[tri[t * 3 + 1]].y + uv[tri[t * 3 + 2]].y) / 3).grayscale);
            var part = y0 < 0.3f ? Part.Dress : y1 < 1f ? Part.Hand : Mathf.Abs(x) > 0.1f && shade > 0.4f ? Part.Arm : y0 < 1.5f && shade < 0.3f ? Part.Hair : y1 > 1.7f ? (shade < 0.12f ? Part.Hair : Part.Head) : Part.Neck;
            parts[g.Key] = part;
            Debug.Log($"GHOST {part} points={g.Count()} y {y0:0.00}..{y1:0.00} x={x:0.00} shade={shade:0.00}");
        }
        Object.DestroyImmediate(tex);

        // One smooth normal per place, so rounding never opens a crack along a seam.
        var sum = new Vector3[pts.Length];
        for (int i = 0; i < pts.Length; i++) sum[id[i]] += nrm[i];
        for (int i = 0; i < pts.Length; i++)
        {
            soup.p.Add(pts[i]); soup.uv.Add(uv[i]);
            soup.n.Add(sum[id[i]].sqrMagnitude > 0.01f ? sum[id[i]].normalized : nrm[i]);
            soup.part.Add(parts[Find(id[i])]);
        }
        soup.tri.AddRange(tri);
        return soup;
    }

    /// <summary>Splits every triangle in four and bulges the new points outwards, so flat sides become round.</summary>
    static void Refine(Soup s)
    {
        var mids = new Dictionary<(int, int), int>();
        int Mid(int a, int b)
        {
            var key = a < b ? (a, b) : (b, a);
            if (mids.TryGetValue(key, out int at)) return at;
            Vector3 m = (s.p[a] + s.p[b]) / 2;
            var pa = m - s.n[a] * Vector3.Dot(m - s.p[a], s.n[a]);
            var pb = m - s.n[b] * Vector3.Dot(m - s.p[b], s.n[b]);
            s.p.Add(Vector3.Lerp(m, (pa + pb) / 2, 0.7f));
            var n = s.n[a] + s.n[b];
            s.n.Add(n.sqrMagnitude > 0.01f ? n.normalized : s.n[a]);
            s.uv.Add((s.uv[a] + s.uv[b]) / 2);
            s.part.Add(s.part[a]);
            return mids[key] = s.p.Count - 1;
        }
        var tri = new List<int>();
        for (int t = 0; t < s.tri.Count; t += 3)
        {
            int a = s.tri[t], b = s.tri[t + 1], c = s.tri[t + 2];
            if (s.part[a] == Part.Hand) { tri.AddRange(new[] { a, b, c }); continue; }
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            tri.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
        }
        s.tri = tri;
    }

    static float Fbm(float x, float y)
    {
        float v = 0, a = 0.5f;
        for (int i = 0; i < 4; i++) { v += a * Mathf.PerlinNoise(x + 31.7f * i + 100, y + 17.3f * i + 100); x *= 2.1f; y *= 2.1f; a *= 0.5f; }
        return v / 0.9375f;
    }

    /// <summary>Repaints the texture. Each texel knows where on the body it is, so dirt and blood follow the shape.</summary>
    static Material GhostMaterial(Soup s)
    {
        const int size = 2048;
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(GhostDir + "/textures/SlendrinaDiffuseMap_baseColor.png"));
        var px = new Color[size * size];
        var level = new byte[size * size];
        for (int t = 0; t < s.tri.Count; t += 3)
        {
            int ia = s.tri[t], ib = s.tri[t + 1], ic = s.tri[t + 2];
            Vector2 a = s.uv[ia] * size, b = s.uv[ib] * size, c = s.uv[ic] * size;
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            if (Mathf.Abs(area) < 1e-4f) continue;
            const int pad = 4;
            for (int y = Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y)) - pad; y <= Mathf.Max(a.y, b.y, c.y) + pad; y++)
                for (int x = Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x)) - pad; x <= Mathf.Max(a.x, b.x, c.x) + pad; x++)
                {
                    float px0 = x + 0.5f, py0 = y + 0.5f;
                    float v = ((px0 - a.x) * (c.y - a.y) - (c.x - a.x) * (py0 - a.y)) / area;
                    float w = ((b.x - a.x) * (py0 - a.y) - (px0 - a.x) * (b.y - a.y)) / area;
                    float u = 1 - v - w;
                    bool inside = u >= 0 && v >= 0 && w >= 0;
                    int at = (int)Mathf.Repeat(y, size) * size + (int)Mathf.Repeat(x, size);
                    if (!inside)
                    {
                        // A thin border in the same colours, so no black line shows along the seams.
                        if (level[at] > 0) continue;
                        u = Mathf.Max(0, u); v = Mathf.Max(0, v); w = Mathf.Max(0, w);
                        float all = u + v + w; u /= all; v /= all; w /= all;
                        var near = a * u + b * v + c * w;
                        if ((near - new Vector2(px0, py0)).sqrMagnitude > pad * pad) continue;
                    }
                    level[at] = (byte)(inside ? 2 : 1);
                    var uv = s.uv[ia] * u + s.uv[ib] * v + s.uv[ic] * w;
                    px[at] = Paint(s.part[ia], s.p[ia] * u + s.p[ib] * v + s.p[ic] * w, tex.GetPixelBilinear(uv.x, uv.y));
                }
        }
        Object.DestroyImmediate(tex);
        var painted = Tex("ghost", size, (x, y) => px[y * size + x]);

        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", painted);
        m.SetFloat("_Cull", 0);
        m.doubleSidedGI = true;
        m.SetFloat("_Smoothness", 0.02f); // cloth, hair and dead skin: no shine in the torch beam
        m.SetFloat("_SpecularHighlights", 0);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.SetFloat("_EnvironmentReflections", 0);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.SetFloat("_AlphaClip", 1);
        m.SetFloat("_Cutoff", 0.5f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        return (Material)Save(m, ArtDir + "/M_Ghost.mat");
    }

    static Color Paint(Part part, Vector3 p, Color src)
    {
        var dirt = new Color(0.085f, 0.06f, 0.042f);
        var blood = new Color(0.115f, 0.008f, 0.005f);
        float round = Mathf.Atan2(p.x, p.z); // how far round the body
        float fine = Fbm(p.x * 60, p.y * 60 + p.z * 47), broad = Fbm(p.x * 6 + p.z * 5, p.y * 5);
        float Over(float from, float to, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, v));
        Color c;
        float alpha = 1;
        switch (part)
        {
            case Part.Dress:
            case Part.Arm:
            {
                float g = src.grayscale;
                c = new Color(0.60f, 0.555f, 0.47f) * Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.6f, 1f, g));
                // Creases, water stains and grime.
                float crease = Fbm(round * 7, p.y * 1.3f);
                c *= Mathf.Lerp(0.55f, 1.1f, Over(0.3f, 0.65f, crease)) * Mathf.Lerp(0.85f, 1.08f, fine);
                c = Color.Lerp(c, new Color(0.3f, 0.22f, 0.13f), 0.6f * Over(0.48f, 0.72f, broad));
                if (part == Part.Dress)
                {
                    c = Color.Lerp(c, dirt, 0.95f * Over(0.85f, 0.05f, p.y + (broad - 0.5f) * 0.7f));
                    // Blood run down the front, from the mouth.
                    float run = 0.03f + 1.05f * Mathf.Pow(Mathf.PerlinNoise(p.x * 55 + 50 + (broad - 0.5f) * 1.2f, 3.3f), 1.8f) * Mathf.Exp(-p.x * p.x * 130);
                    float bib = p.z > 0 ? Over(1.53f - run, 1.6f - run, p.y) * Over(0.13f, 0.04f, Mathf.Abs(p.x)) * Over(0.28f, 0.6f, fine + 0.1f) : 0;
                    float splash = Over(0.6f, 0.66f, Fbm(p.x * 9 + 7, p.y * 8 + p.z * 6));
                    c = Color.Lerp(c, blood, Mathf.Max(bib * 0.93f, splash * 0.8f));
                    // A torn hem.
                    float tear = 0.07f + 0.2f * Mathf.PerlinNoise(round * 5 + 20, 1.5f) * Mathf.PerlinNoise(round * 23 + 60, 4.5f) * 2;
                    if (p.y < tear || Fbm(p.x * 14 + 3, p.y * 11 + p.z * 13) > 0.76f && p.y < 0.75f) alpha = 0;
                }
                else c = Color.Lerp(c, blood, 0.95f * Over(1.12f, 0.9f, p.y + (Fbm(p.x * 30, p.y * 9) - 0.5f) * 0.5f));
                break;
            }
            case Part.Hand:
                c = Color.Lerp(new Color(0.36f, 0.32f, 0.27f) * Mathf.Lerp(0.6f, 1.1f, fine), blood, 0.5f + 0.45f * Over(0.86f, 0.76f, p.y));
                break;
            case Part.Hair:
            {
                float strand = Mathf.PerlinNoise(round * 60 + 200, p.y * 2.5f);
                c = Color.Lerp(new Color(0.012f, 0.010f, 0.009f), new Color(0.075f, 0.06f, 0.048f), strand * strand);
                // The ends thin out into strands instead of stopping in a straight edge.
                if (Over(1.6f, 1.28f, p.y) * 0.75f > Mathf.PerlinNoise(round * 24 + 80, p.y * 0.8f)) alpha = 0;
                break;
            }
            case Part.Head:
            {
                float g = Mathf.Clamp01((src.grayscale - 0.27f) * 1.4f);
                c = Color.Lerp(new Color(0.004f, 0.002f, 0.002f), new Color(0.63f, 0.57f, 0.48f), g) * Mathf.Lerp(0.6f, 1.15f, fine);
                // Dead veins under the skin.
                float vein = 1 - Over(0f, 0.035f, Mathf.Abs(Fbm(p.x * 22 + 9, p.y * 17) - 0.5f));
                c = Color.Lerp(c, new Color(0.17f, 0.085f, 0.07f), vein * 0.55f * g);
                if (p.z > 0)
                {
                    float wander = (Mathf.PerlinNoise(p.y * 45, 2) - 0.5f) * 0.012f;
                    float tears = Over(0.0075f, 0.003f, Mathf.Abs(Mathf.Abs(p.x) - 0.034f + wander)) * Over(1.775f, 1.75f, p.y);
                    float mouth = Over(1.67f, 1.62f, p.y + (fine - 0.5f) * 0.06f);
                    c = Color.Lerp(c, blood, Mathf.Max(tears, mouth * 0.75f) * 0.9f * Mathf.Clamp01(g * 2f));
                }
                break;
            }
            default:
                c = Color.Lerp(new Color(0.3f, 0.25f, 0.2f), blood, 0.7f) * Mathf.Lerp(0.7f, 1.1f, fine);
                break;
        }
        c.a = alpha;
        return c;
    }
}
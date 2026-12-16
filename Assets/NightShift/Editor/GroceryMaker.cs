using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Models every grocery (cans, bottles, cartons, jars, bags, boxes, fruit) and stocks the shelves.</summary>
public class GroceryMaker
{
    class Part { public Mesh mesh; public Material mat; }

    readonly Func<string, Material> label;                       // label picture by product id
    readonly Func<string, Color, float, float, Material> solid;  // name, colour, smoothness, metallic
    readonly List<Mesh> save;
    readonly System.Random rng = new System.Random(52);
    readonly List<ProductCatalog.Product> made = new List<ProductCatalog.Product>();
    public ProductCatalog Catalog { get; private set; }

    public GroceryMaker(Func<string, Material> label, Func<string, Color, float, float, Material> solid, List<Mesh> save)
    {
        this.label = label; this.solid = solid; this.save = save;
        Products();
        Catalog = ScriptableObject.CreateInstance<ProductCatalog>();
        Catalog.products = made.ToArray();
    }

    /// <summary>Shelves must point at the saved copy, not the one in memory.</summary>
    public void UseSavedCatalog(ProductCatalog saved) { Catalog = saved; }

    // =====================================================================
    //  The range
    // =====================================================================
    void Products()
    {
        Color C(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        foreach (var (id, name, price) in new[] { ("soup", "Tomato soup", 1.29f), ("beans", "Beans", 0.99f), ("corn", "Sweetcorn", 1.09f) }) Can(id, name, price, 0.039f, 0.112f);
        Can("catfood", "Cat food", 0.89f, 0.043f, 0.07f);
        Can("energy", "Volt energy drink", 2.49f, 0.029f, 0.165f);
        Bag("pasta", "Pasta", 1.79f, 0.16f, 0.25f, 0.07f);
        Bag("rice", "Rice", 2.29f, 0.15f, 0.22f, 0.08f);
        Jar("sauce", "Pasta sauce", 2.79f, 0.042f, 0.16f, C("#8E1D10"), C("#C9A23A"));
        Crate("cereal", "Honey ring cereal", 3.99f, 0.195f, 0.3f, 0.065f);
        Bag("chips", "Sea salt chips", 1.99f, 0.2f, 0.27f, 0.1f);
        Bag("chipsb", "Onion chips", 1.99f, 0.2f, 0.27f, 0.1f);
        Crate("cookies", "Chocolate chip cookies", 2.49f, 0.21f, 0.14f, 0.06f);
        Crate("crackers", "Crackers", 2.19f, 0.15f, 0.2f, 0.06f);
        Crate("choc", "Dark chocolate", 1.89f, 0.085f, 0.165f, 0.018f);
        Bag("bread", "Sliced bread", 2.09f, 0.27f, 0.135f, 0.12f, 0.35f);
        Bag("buns", "Buns", 2.39f, 0.24f, 0.11f, 0.14f, 0.35f);
        Jar("jam", "Strawberry jam", 2.59f, 0.037f, 0.1f, C("#7A0A1C"), C("#E8E2D0"));
        Jar("honey", "Honey", 4.19f, 0.037f, 0.11f, C("#C9780E"), C("#E2B32C"));
        Bag("flour", "Flour", 1.49f, 0.12f, 0.19f, 0.085f, 0.2f);
        Bag("sugar", "Sugar", 1.69f, 0.11f, 0.17f, 0.08f, 0.2f);
        Crate("battery", "Batteries", 5.49f, 0.11f, 0.15f, 0.025f);
        Crate("bulbs", "Light bulbs", 3.29f, 0.12f, 0.12f, 0.065f);
        Crate("candles", "Candles", 2.99f, 0.13f, 0.18f, 0.045f);
        Crate("tissue", "Tissues", 1.59f, 0.23f, 0.09f, 0.12f);
        Crate("matches", "Matches", 0.59f, 0.11f, 0.07f, 0.03f);
        Jug("bleach", "Bleach", 2.19f, 0.145f, 0.27f, C("#EDF1F2"), C("#1D58AE"));
        Jug("deterg", "Laundry wash", 6.99f, 0.18f, 0.27f, C("#1A63A0"), C("#C9281E"));
        Bottle("spray", "Lemon cleaner", 2.89f, 0.04f, 0.26f, C("#D9D02E"), C("#2C7D43"), 0.6f);
        Crate("soap", "Soap", 0.99f, 0.1f, 0.065f, 0.04f);
        Bag("dogfood", "Dog food", 8.49f, 0.24f, 0.32f, 0.13f);
        Carton("milk", "Milk", 1.89f);
        Carton("milkg", "Low fat milk", 1.89f);
        Carton("juice", "Orange juice", 2.99f);
        Tub("yogurt", "Berry yogurt", 0.79f);
        Crate("butter", "Butter", 2.69f, 0.13f, 0.06f, 0.07f);
        Bottle("cola", "Cola", 1.99f, 0.042f, 0.31f, C("#1C0B07"), C("#B81410"));
        Bottle("lemon", "Lemonade", 1.99f, 0.042f, 0.31f, C("#B9D79A"), C("#2F9A48"));
        Bottle("water", "Spring water", 0.99f, 0.038f, 0.29f, C("#A9D3E2"), C("#1F6FB0"));
        Fruit("apple", "Apple", 0.45f, 0.04f, C("#A3161A"));
        Fruit("pear", "Green apple", 0.45f, 0.039f, C("#7FA62E"));
        Fruit("orange", "Orange", 0.55f, 0.042f, C("#E47A12"));
        Fruit("lemonf", "Lemon", 0.4f, 0.034f, C("#E8C91F"));
    }

    void Can(string id, string name, float price, float r, float h)
    {
        var steel = solid("Steel", new Color(0.74f, 0.75f, 0.76f), 0.78f, 0.85f);
        Done(id, name, price, new Vector3(r * 2, h, r * 2),
            P(Lathe(new[] { V(r, 0.007f), V(r, h - 0.007f) }, true), label(id)),
            P(Lathe(new[] { V(0, 0), V(r * 0.95f, 0), V(r * 1.02f, 0.004f), V(r, 0.007f) }), steel),
            P(Lathe(new[] { V(r, h - 0.007f), V(r * 1.02f, h - 0.003f), V(r * 0.97f, h), V(r * 0.92f, h - 0.004f), V(0, h - 0.004f) }), steel));
    }

    void Bottle(string id, string name, float price, float r, float h, Color liquid, Color cap, float shoulder = 0.62f)
    {
        float s = h * shoulder, neck = h * 0.9f;
        Done(id, name, price, new Vector3(r * 2, h, r * 2),
            P(Lathe(new[] { V(0, 0), V(r * 0.82f, 0), V(r * 0.98f, 0.012f), V(r * 0.93f, h * 0.12f), V(r, h * 0.17f), V(r, s), V(r * 0.93f, s + h * 0.07f), V(r * 0.66f, s + h * 0.16f), V(r * 0.36f, neck - 0.01f), V(r * 0.34f, neck) }),
              solid("Liquid" + id, liquid, 0.95f, 0f)),
            P(Lathe(new[] { V(r * 1.015f, h * 0.24f), V(r * 1.015f, s - h * 0.03f) }, true), label(id)),
            P(Lathe(new[] { V(r * 0.4f, neck), V(r * 0.4f, h - 0.002f), V(r * 0.35f, h), V(0, h) }), solid("Cap" + id, cap, 0.5f, 0f)));
    }

    void Jar(string id, string name, float price, float r, float h, Color content, Color lid)
    {
        Done(id, name, price, new Vector3(r * 2, h, r * 2),
            P(Lathe(new[] { V(0, 0), V(r * 0.9f, 0), V(r, 0.008f), V(r, h * 0.74f), V(r * 0.86f, h * 0.84f) }), solid("Jar" + id, content, 0.96f, 0f)),
            P(Lathe(new[] { V(r * 1.012f, h * 0.16f), V(r * 1.012f, h * 0.68f) }, true), label(id)),
            P(Lathe(new[] { V(r * 0.93f, h * 0.83f), V(r * 0.95f, h * 0.98f), V(r * 0.88f, h), V(0, h) }), solid("Lid" + id, lid, 0.65f, 0.5f)));
    }

    void Jug(string id, string name, float price, float w, float h, Color body, Color cap)
    {
        float r = w / 2, d = 0.5f;
        var plastic = solid("Plastic" + id, body, 0.6f, 0f);
        var handle = new Mesh();
        var arc = new List<CombineInstance>();
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI, b = (i + 1) / 6f * Mathf.PI;
            var p = new Vector3(-r * 0.45f - Mathf.Sin(a) * r * 0.42f, h * 0.76f - Mathf.Cos(a) * h * 0.13f, 0);
            var q = new Vector3(-r * 0.45f - Mathf.Sin(b) * r * 0.42f, h * 0.76f - Mathf.Cos(b) * h * 0.13f, 0);
            arc.Add(new CombineInstance { mesh = Cuboid(0.022f, (q - p).magnitude + 0.008f, 0.024f), transform = Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, q - p), Vector3.one) });
        }
        handle.CombineMeshes(arc.ToArray(), true, true);
        Done(id, name, price, new Vector3(w, h, w * d),
            P(Squash(Lathe(new[] { V(0, 0), V(r * 0.9f, 0), V(r, 0.012f), V(r, h * 0.58f), V(r * 0.9f, h * 0.68f), V(r * 0.55f, h * 0.82f), V(r * 0.24f, h * 0.88f), V(r * 0.22f, h * 0.91f) }), d), plastic),
            P(handle, plastic),
            P(Squash(Lathe(new[] { V(r * 1.01f, h * 0.07f), V(r * 1.01f, h * 0.55f) }, true, -80, 80), d), label(id)),
            P(Lathe(new[] { V(r * 0.27f, h * 0.89f), V(r * 0.27f, h * 0.99f), V(r * 0.22f, h), V(0, h) }), solid("Cap" + id, cap, 0.5f, 0f)));
    }

    void Carton(string id, string name, float price)
    {
        const float w = 0.092f, h = 0.185f, top = 0.052f;
        var m = new Build();
        float a = w / 2, y = h + top;
        // Two sloping faces and two triangular ends, like a real milk carton.
        m.Quad(new Vector3(a, h, a), new Vector3(-a, h, a), new Vector3(-a, y, 0.006f), new Vector3(a, y, 0.006f), false);
        m.Quad(new Vector3(-a, h, -a), new Vector3(a, h, -a), new Vector3(a, y, -0.006f), new Vector3(-a, y, -0.006f), false);
        m.Quad(new Vector3(a, h, -a), new Vector3(a, h, a), new Vector3(a * 0.8f, y, 0.003f), new Vector3(a * 0.8f, y, -0.003f), false);
        m.Quad(new Vector3(-a, h, a), new Vector3(-a, h, -a), new Vector3(-a * 0.8f, y, -0.003f), new Vector3(-a * 0.8f, y, 0.003f), false);
        m.Box(new Vector3(0, y + 0.009f, 0), new Vector3(w, 0.022f, 0.006f));
        Done(id, name, price, new Vector3(w, y + 0.02f, w),
            P(LabelBox(w, h, w, true), label(id)),
            P(m.Mesh(), solid("CartonTop" + id, id == "juice" ? new Color(0.9f, 0.5f, 0.12f) : new Color(0.93f, 0.95f, 0.97f), 0.45f, 0f)),
            P(Move(Lathe(new[] { V(0.014f, 0), V(0.014f, 0.014f), V(0, 0.014f) }), Matrix4x4.TRS(new Vector3(0, h + top * 0.46f, a * 0.52f), Quaternion.Euler(48, 0, 0), Vector3.one)),
              solid("CartonCap" + id, id == "milk" ? new Color(0.1f, 0.32f, 0.72f) : id == "milkg" ? new Color(0.18f, 0.55f, 0.25f) : new Color(0.95f, 0.95f, 0.9f), 0.5f, 0f)));
    }

    void Tub(string id, string name, float price)
    {
        const float r = 0.038f, h = 0.085f;
        Done(id, name, price, new Vector3(r * 2, h, r * 2),
            P(Lathe(new[] { V(r * 0.78f, 0), V(r * 0.97f, h * 0.93f) }, true), label(id)),
            P(Lathe(new[] { V(r * 1.06f, h * 0.92f), V(r * 1.06f, h * 0.97f), V(0, h) }), solid("Foil", new Color(0.8f, 0.8f, 0.82f), 0.8f, 0.8f)));
    }

    void Crate(string id, string name, float price, float w, float h, float d)
    {
        Done(id, name, price, new Vector3(w, h, d), P(LabelBox(w, h, d, false), label(id)));
    }

    /// <summary>A filled, pinched bag: thick in the middle and flat at the sealed edges.</summary>
    void Bag(string id, string name, float price, float w, float h, float d, float pinch = 0.6f)
    {
        var b = new Build();
        const int nx = 12, ny = 10;
        foreach (int side in new[] { 1, -1 })
        {
            int start = b.v.Count;
            for (int y = 0; y <= ny; y++)
                for (int x = 0; x <= nx; x++)
                {
                    float u = x / (float)nx, t = y / (float)ny;
                    float bulge = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(u, 0.001f, 0.999f)), pinch) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(t, 0.02f, 0.98f)), pinch);
                    float crease = 1f + 0.05f * Mathf.Sin(u * 31f + t * 9f) * Mathf.Sin(t * 23f);
                    float narrow = 1f - 0.07f * Mathf.Sin(Mathf.PI * t);
                    b.v.Add(new Vector3((0.5f - u) * w * narrow, t * h, side * bulge * crease * d / 2));
                    b.uv.Add(side > 0 ? new Vector2(u, t) : new Vector2(1 - u, t));
                }
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    int i = start + y * (nx + 1) + x;
                    if (side > 0) b.t.AddRange(new[] { i, i + nx + 1, i + 1, i + 1, i + nx + 1, i + nx + 2 });
                    else b.t.AddRange(new[] { i, i + 1, i + nx + 1, i + 1, i + nx + 2, i + nx + 1 });
                }
        }
        // Winding is checked rather than assumed: the front must face +Z.
        var m = b.Mesh();
        if (m.normals[(ny / 2) * (nx + 1) + nx / 2].z < 0) { m.triangles = m.triangles.Reverse().ToArray(); m.RecalculateNormals(); }
        Done(id, name, price, new Vector3(w, h, d), P(m, label(id)));
    }

    void Fruit(string id, string name, float price, float r, Color c)
    {
        var pts = new List<Vector2>();
        for (int i = 0; i <= 14; i++)
        {
            float a = Mathf.PI * i / 14f;
            float dent = 1f - 0.22f * Mathf.Exp(-Mathf.Pow(a - Mathf.PI, 2) * 9f) - 0.1f * Mathf.Exp(-a * a * 9f);
            pts.Add(V(Mathf.Sin(a) * r, r - Mathf.Cos(a) * r * dent));
        }
        Done(id, name, price, Vector3.one * r * 2,
            P(Lathe(pts.ToArray()), solid("Fruit" + id, c, id == "orange" || id == "lemonf" ? 0.35f : 0.75f, 0f)),
            P(Move(Cuboid(0.004f, 0.018f, 0.004f), Matrix4x4.Translate(Vector3.up * r * 1.68f)), solid("Stalk", new Color(0.2f, 0.13f, 0.07f), 0.2f, 0f)));
    }

    void Done(string id, string name, float price, Vector3 size, params Part[] parts)
    {
        foreach (var p in parts) { p.mesh.name = id + " part"; p.mesh.RecalculateBounds(); save.Add(p.mesh); }
        made.Add(new ProductCatalog.Product { id = id, label = name, price = price, size = size, meshes = parts.Select(p => p.mesh).ToArray(), materials = parts.Select(p => p.mat).ToArray() });
    }

    // =====================================================================
    //  Stocking
    // =====================================================================
    public class Placed { public int product; public Vector3 pos; public float yaw, tilt; }

    /// <summary>
    /// Fills rows with neat runs of each product. Rows run along world Z. "facing" is +1 when the shelf faces +X.
    /// </summary>
    public List<Placed> Rows(string[] range, float x, float facing, float z0, float z1, float[] heights, string hero = null, float gaps = 0.06f)
    {
        var list = new List<Placed>();
        int next = 0;
        for (int l = 0; l < heights.Length; l++)
        {
            float z = z0;
            bool heroRow = hero != null && l == heights.Length - 2; // about eye level
            int run = 0;
            while (z < z1 - 0.05f)
            {
                string id = heroRow && (run == 1 || run == 2 || run == 4) ? hero : range[next++ % range.Length];
                run++;
                int n = Catalog.IndexOf(id);
                var p = Catalog.products[n];
                int count = Mathf.Max(2, Mathf.RoundToInt(Mathf.Lerp(0.5f, 0.85f, (float)rng.NextDouble()) / (p.size.x + 0.012f)));
                count = Mathf.Min(count, 7);
                for (int i = 0; i < count; i++)
                {
                    if (z + p.size.x > z1) { z = z1; break; }
                    z += p.size.x + 0.01f;
                    for (int deep = 0; deep < 2; deep++)
                    {
                        if (rng.NextDouble() < (deep == 0 ? gaps : 0.15)) continue;
                        float back = 0.015f + p.size.z / 2 + deep * (p.size.z + 0.012f);
                        if (back + p.size.z / 2 > 0.38f) continue;
                        list.Add(new Placed { product = n, yaw = facing * 90f + R(-4, 4), pos = new Vector3(x - facing * back, heights[l], z - p.size.x / 2) });
                    }
                }
                z += 0.03f;
            }
            next++;
        }
        return list;
    }

    /// <summary>Merges placed items into a few meshes and records which vertices belong to which item.</summary>
    public void Stock(Transform parent, GameObject aimTarget, List<Placed> list)
    {
        var stock = aimTarget.AddComponent<ShelfStock>();
        stock.catalog = Catalog;
        var it = aimTarget.AddComponent<Interactable>();
        it.id = "stock";

        var groups = new Dictionary<Material, List<CombineInstance>>();
        var counts = new Dictionary<Material, int>();
        var pending = new List<(ShelfStock.Item item, List<(Material m, int start, int count)> pieces)>();
        foreach (var pl in list)
        {
            var p = Catalog.products[pl.product];
            var trs = Matrix4x4.TRS(pl.pos, Quaternion.Euler(0, pl.yaw, 0) * Quaternion.Euler(0, 0, pl.tilt), Vector3.one);
            var item = new ShelfStock.Item { product = pl.product };
            var pieces = new List<(Material, int, int)>();
            bool first = true;
            for (int i = 0; i < p.meshes.Length; i++)
            {
                var mat = p.materials[i];
                if (!groups.ContainsKey(mat)) { groups[mat] = new List<CombineInstance>(); counts[mat] = 0; }
                groups[mat].Add(new CombineInstance { mesh = p.meshes[i], transform = trs });
                pieces.Add((mat, counts[mat], p.meshes[i].vertexCount));
                counts[mat] += p.meshes[i].vertexCount;
                var b = p.meshes[i].bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = trs.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c >> 1 & 1) * 2 - 1, (c >> 2 & 1) * 2 - 1)));
                    if (first) { item.bounds = new Bounds(corner, Vector3.zero); first = false; } else item.bounds.Encapsulate(corner);
                }
            }
            pending.Add((item, pieces));
        }

        var filters = new Dictionary<Material, MeshFilter>();
        foreach (var kv in groups)
        {
            var m = new Mesh { name = "Stock " + save.Count, indexFormat = IndexFormat.UInt32 };
            m.CombineMeshes(kv.Value.ToArray(), true, true);
            save.Add(m);
            var go = new GameObject("Stock " + kv.Key.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
            var f = go.AddComponent<MeshFilter>();
            f.sharedMesh = m;
            filters[kv.Key] = f;
        }
        foreach (var (item, pieces) in pending)
        {
            item.pieces = pieces.Select(q => new ShelfStock.Piece { filter = filters[q.m], start = q.start, count = q.count }).ToArray();
            stock.items.Add(item);
        }
    }

    // =====================================================================
    //  Geometry
    // =====================================================================
    static Vector2 V(float r, float y) { return new Vector2(r, y); }
    static Part P(Mesh m, Material mat) { return new Part { mesh = m, mat = mat }; }
    float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    class Build
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        /// <summary>Corners run right to left, then up, as seen from outside.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool labelled)
        {
            int i = v.Count;
            v.AddRange(new[] { a, b, c, d });
            var plain = new Vector2(0.02f, 0.98f); // a spot of plain background colour on every label
            uv.AddRange(labelled ? new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) } : new[] { plain, plain, plain, plain });
            t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        public void Box(Vector3 c, Vector3 s, bool front = false, bool allSides = false)
        {
            float x = s.x / 2, y = s.y / 2, z = s.z / 2;
            Vector3 Q(float a, float b, float d) => c + new Vector3(a * x, b * y, d * z);
            Quad(Q(1, -1, 1), Q(-1, -1, 1), Q(-1, 1, 1), Q(1, 1, 1), front);
            Quad(Q(-1, -1, -1), Q(1, -1, -1), Q(1, 1, -1), Q(-1, 1, -1), front);
            Quad(Q(1, -1, -1), Q(1, -1, 1), Q(1, 1, 1), Q(1, 1, -1), allSides);
            Quad(Q(-1, -1, 1), Q(-1, -1, -1), Q(-1, 1, -1), Q(-1, 1, 1), allSides);
            Quad(Q(1, 1, 1), Q(-1, 1, 1), Q(-1, 1, -1), Q(1, 1, -1), false);
            Quad(Q(1, -1, -1), Q(-1, -1, -1), Q(-1, -1, 1), Q(1, -1, 1), false);
        }

        public Mesh Mesh()
        {
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            // Make sure faces point outwards, whatever order the corners came in.
            return m;
        }
    }

    static Mesh LabelBox(float w, float h, float d, bool allSides)
    {
        var b = new Build();
        b.Box(Vector3.up * h / 2, new Vector3(w, h, d), true, allSides);
        return Outward(b.Mesh());
    }

    static Mesh Cuboid(float w, float h, float d)
    {
        var b = new Build();
        b.Box(Vector3.up * h / 2, new Vector3(w, h, d));
        return Outward(b.Mesh());
    }

    static Mesh Outward(Mesh m)
    {
        var c = m.bounds.center;
        if (Vector3.Dot(m.normals[0], m.vertices[0] - c) < 0) { m.triangles = m.triangles.Reverse().ToArray(); m.RecalculateNormals(); }
        return m;
    }

    /// <summary>Spins an outline around the Y axis. With "labelled", the picture appears on the front and again on the back.</summary>
    static Mesh Lathe(Vector2[] outline, bool labelled = false, float from = -180, float to = 180)
    {
        int seg = Mathf.RoundToInt(20 * (to - from) / 360f);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        bool whole = to - from > 359f;
        for (int i = 0; i < outline.Length - 1; i++)
        {
            var a = outline[i]; var b = outline[i + 1];
            var slope = new Vector2(b.y - a.y, a.x - b.x).normalized; // outward normal in the (radius, height) plane
            int start = v.Count;
            for (int s = 0; s <= seg; s++)
            {
                float deg = Mathf.Lerp(from, to, s / (float)seg), th = deg * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(th), 0, Mathf.Cos(th));
                float u = whole ? 0.5f - deg / 180f : 1f - s / (float)seg;
                for (int e = 0; e < 2; e++)
                {
                    var p = e == 0 ? a : b;
                    v.Add(dir * p.x + Vector3.up * p.y);
                    n.Add((dir * slope.x + Vector3.up * slope.y).normalized);
                    uv.Add(labelled ? new Vector2(u, e) : new Vector2(0.02f, 0.98f));
                }
            }
            for (int s = 0; s < seg; s++)
            {
                int k = start + s * 2;
                t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        // Check the winding against the normals.
        var q = m.triangles;
        for (int i = 0; i < q.Length; i += 3)
        {
            var c = Vector3.Cross(v[q[i + 1]] - v[q[i]], v[q[i + 2]] - v[q[i]]);
            if (c.sqrMagnitude < 1e-14f) continue;
            if (Vector3.Dot(c, n[q[i]]) < 0) m.triangles = q.Reverse().ToArray();
            break;
        }
        return m;
    }

    /// <summary>A wrapped body hanging by the feet, its ankles at the top.</summary>
    public Mesh Wrapped()
    {
        // Height and radius, head to ankles.
        var key = new[] { V(0, 0.95f), V(0.075f, 0.98f), V(0.098f, 1.08f), V(0.088f, 1.18f), V(0.062f, 1.24f), V(0.1f, 1.29f), V(0.205f, 1.36f), V(0.21f, 1.5f), V(0.17f, 1.7f), V(0.185f, 1.86f), V(0.16f, 2.05f), V(0.115f, 2.28f), V(0.108f, 2.42f), V(0.062f, 2.66f), V(0.05f, 2.72f), V(0.07f, 2.85f), V(0, 2.9f) };
        var pts = new List<Vector2>();
        for (int i = 0; i < key.Length - 1; i++)
            for (int k = 0; k < 4; k++)
            {
                var p = Vector2.Lerp(key[i], key[i + 1], Mathf.SmoothStep(0, 1, k / 4f));
                pts.Add(new Vector2(p.x * (k % 2 == 0 ? 1f : 0.955f), p.y)); // overlapping strips of cloth
            }
        pts.Add(key[key.Length - 1]);
        var m = Squash(Lathe(pts.ToArray(), true), 0.72f);
        m.RecalculateTangents();
        m.uv = m.vertices.Zip(m.uv, (v, t) => new Vector2(t.x, v.y * 0.5f)).ToArray();
        m.name = "Wrapped body";
        save.Add(m);
        return m;
    }

    static Mesh Squash(Mesh m, float z) { return Move(m, Matrix4x4.Scale(new Vector3(1, 1, z))); }

    static Mesh Move(Mesh m, Matrix4x4 x)
    {
        m.vertices = m.vertices.Select(p => x.MultiplyPoint3x4(p)).ToArray();
        var normal = x.inverse.transpose;
        m.normals = m.normals.Select(p => normal.MultiplyVector(p).normalized).ToArray();
        m.RecalculateBounds();
        return m;
    }
}

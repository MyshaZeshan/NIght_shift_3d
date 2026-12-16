using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>Shop fittings, groceries, signs and the creature.</summary>
public static partial class StoreBuilder
{
    static GroceryMaker shop;
    static readonly Dictionary<string, Material> solids = new Dictionary<string, Material>();
    static Material fridgeGlass, steel, plasticWhite, screenGlow, exitGlow;

    static Texture2D Print(string name) { return AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/Print/" + name + ".png"); }

    static Material Solid(string name, Color c, float smooth, float metallic)
    {
        if (!solids.TryGetValue(name, out var m) || m == null) solids[name] = m = Mat("P_" + name, c, null, metallic, smooth);
        return m;
    }

    static void MakeGroceries()
    {
        solids.Clear();
        cartParts = null;
        shop = new GroceryMaker(id => Mat("L_" + id, Color.white, Print("L_" + id), 0, id == "battery" || id.StartsWith("chips") ? 0.72f : 0.5f), Solid, meshes);
        Save(shop.Catalog, ArtDir + "/Catalog.asset");
        shop.UseSavedCatalog(AssetDatabase.LoadAssetAtPath<ProductCatalog>(ArtDir + "/Catalog.asset"));
        steel = Solid("Steel", new Color(0.74f, 0.75f, 0.76f), 0.78f, 0.85f);
        plasticWhite = Solid("White", new Color(0.86f, 0.87f, 0.86f), 0.62f, 0f);
        fridgeGlass = Clear("FridgeGlass", new Color(0.75f, 0.88f, 0.9f, 0.07f));
        screenGlow = Glow("ScreenGlow", new Color(0.15f, 0.45f, 0.75f), 1.6f);
        exitGlow = Picture("Exit", 1.6f);
    }

    static Material Clear(string name, Color c)
    {
        var m = new Material(glass);
        m.SetColor("_BaseColor", c);
        return (Material)Save(m, ArtDir + "/" + name + ".mat");
    }

    /// <summary>A material showing a printed picture, optionally lit from inside.</summary>
    static Material Picture(string name, float glow = 0f)
    {
        var m = Mat("Print_" + name, Color.white, Print(name), 0, 0.06f);
        if (glow > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", Print(name));
            m.SetColor("_EmissionColor", Color.white * glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
        }
        return m;
    }

    /// <summary>A flat picture. "yaw" is the direction you look in to read it.</summary>
    static GameObject Sheet(Transform parent, string picture, Vector3 at, float w, float h, float yaw, float glow = 0f)
    {
        var q = Prim(PrimitiveType.Quad, "Sign " + picture, at, new Vector3(w, h, 1), Picture(picture, glow), parent, false);
        q.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return q;
    }

    // =====================================================================
    //  Shelves
    // =====================================================================
    static readonly string[][] Range =
    {
        new[] { "juice", "water", "cola", "lemon", "energy" },
        new[] { "soup", "beans", "sauce", "corn", "pasta", "rice", "catfood" },
        new[] { "cereal", "chips", "cookies", "crackers", "chipsb", "choc" },
        new[] { "buns", "jam", "flour", "honey", "sugar", "bread" },
        new[] { "bulbs", "tissue", "candles", "matches", "battery" },
        new[] { "bleach", "deterg", "spray", "soap", "dogfood", "catfood", "tissue" },
    };

    static void Gondola(Transform w, int index, Vector3 at, float len)
    {
        var s = Group("Shelf " + (index + 1), w);
        Box("Back panel", at + Vector3.up * 0.95f, new Vector3(0.04f, 1.9f, len), plasticWhite, s, false);
        Box("Plinth", at + Vector3.up * 0.06f, new Vector3(0.86f, 0.12f, len), rubber, s, false);
        foreach (float z in new[] { -len / 2, 0, len / 2 }) Box("Upright", at + new Vector3(0, 0.96f, z), new Vector3(0.07f, 1.92f, 0.05f), steel, s, false);
        foreach (float z in new[] { -len / 2 - 0.02f, len / 2 + 0.02f }) Box("End panel", at + new Vector3(0, 0.95f, z), new Vector3(0.88f, 1.9f, 0.03f), plasticWhite, s, false);

        float[] h = { 0.15f, 0.56f, 0.98f, 1.4f };
        var prices = new Material(Picture("Prices"));
        prices.SetTextureScale("_BaseMap", new Vector2(6, 1));
        prices = (Material)Save(prices, ArtDir + "/PriceRail.mat");
        foreach (int side in new[] { -1, 1 })
        {
            for (int l = 0; l < h.Length; l++)
            {
                float depth = l == 0 ? 0.44f : 0.4f;
                Box("Shelf board", at + new Vector3(side * depth / 2, h[l] - 0.012f, 0), new Vector3(depth, 0.022f, len), plasticWhite, s, false);
                var rail = Prim(PrimitiveType.Quad, "Price rail", at + new Vector3(side * (depth + 0.004f), h[l] - 0.018f, 0), new Vector3(len, 0.05f, 1), prices, s, false);
                rail.transform.localRotation = Quaternion.Euler(0, side > 0 ? -90 : 90, 0);
                rail.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // Solid, and also what the player aims at.
            var block = Solid("Shelf side", at + new Vector3(side * 0.22f, 0.95f, 0), new Vector3(0.44f, 1.9f, len), s);
            int aisle = index + (side < 0 ? 0 : 1);
            string hero = aisle == 3 && side > 0 ? "bread" : aisle == 4 && side < 0 ? "battery" : null;
            shop.Stock(s, block, shop.Rows(Range[aisle], at.x + side * 0.4f, side, at.z - len / 2 + 0.05f, at.z + len / 2 - 0.05f, h, hero));
        }
    }

    static void Fridges(Transform w)
    {
        var c = Group("Fridges", w);
        Box("Fridge back", new Vector3(0.05f, 1.15f, 10), new Vector3(0.08f, 2.3f, 7.2f), plasticWhite, c, false);
        Box("Fridge top", new Vector3(0.42f, 2.36f, 10), new Vector3(0.84f, 0.3f, 7.2f), darkMetal, c, false);
        Box("Fridge base", new Vector3(0.42f, 0.11f, 10), new Vector3(0.84f, 0.22f, 7.2f), darkMetal, c, false);
        float[] h = { 0.26f, 0.71f, 1.16f, 1.61f };
        foreach (float y in h) Box("Wire shelf", new Vector3(0.38f, y - 0.01f, 10), new Vector3(0.62f, 0.014f, 7.1f), steel, c, false);
        for (int i = 0; i <= 5; i++) Box("Door frame", new Vector3(0.82f, 1.2f, 6.4f + i * 1.44f), new Vector3(0.05f, 2f, 0.07f), steel, c, false);
        for (int i = 0; i < 5; i++)
        {
            var g = Box("Fridge door", new Vector3(0.83f, 1.2f, 7.12f + i * 1.44f), new Vector3(0.012f, 1.96f, 1.36f), fridgeGlass, c, false);
            g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box("Door handle", new Vector3(0.87f, 1.2f, 7.7f + i * 1.44f), new Vector3(0.03f, 0.5f, 0.03f), steel, c, false);
        }
        var block = Solid("Fridge front", new Vector3(0.42f, 1.25f, 10), new Vector3(0.84f, 2.5f, 7.2f), c);
        var range = new[] { "cola", "milkg", "juice", "lemon", "yogurt", "water", "butter", "energy" };
        shop.Stock(c, block, shop.Rows(range, 0.7f, 1, 6.5f, 13.5f, h, "milk", 0.04f));
    }

    static void FruitStand(Transform w, Vector3 at)
    {
        var s = Group("Fruit stand", w);
        Box("Stand", at + Vector3.up * 0.32f, new Vector3(1.9f, 0.64f, 1.0f), wood, s, false);
        var list = new List<GroceryMaker.Placed>();
        string[] kinds = { "apple", "orange", "pear", "lemonf" };
        for (int k = 0; k < 4; k++)
        {
            float cx = at.x - 0.705f + k * 0.47f;
            foreach (float e in new[] { -0.225f, 0.225f }) Box("Crate side", new Vector3(cx + e, 0.72f, at.z), new Vector3(0.018f, 0.16f, 0.94f), wood, s, false);
            foreach (float e in new[] { -0.47f, 0.47f }) Box("Crate end", new Vector3(cx, 0.72f, at.z + e), new Vector3(0.46f, 0.16f, 0.018f), wood, s, false);
            int n = shop.Catalog.IndexOf(kinds[k]);
            float d = shop.Catalog.products[n].size.x * 1.02f;
            for (int layer = 0; layer < 3; layer++)
                for (float x = -0.17f + layer * d / 2; x <= 0.175f - layer * d / 2; x += d)
                    for (float z = -0.41f + layer * d / 2; z <= 0.415f - layer * d / 2; z += d)
                        if (layer < 2 || rng.NextDouble() < 0.6)
                            list.Add(new GroceryMaker.Placed { product = n, pos = new Vector3(cx + x + R(-0.004f, 0.004f), 0.65f + layer * d * 0.78f, at.z + z), yaw = R(0, 360), tilt = R(-25, 25) });
        }
        var block = Solid("Fruit stand side", at + Vector3.up * 0.43f, new Vector3(1.9f, 0.86f, 1f), s);
        shop.Stock(s, block, list);
    }

    // =====================================================================
    //  Everything else that makes it feel like a shop
    // =====================================================================
    static void Dress(Transform w)
    {
        var d = Group("Dressing", w);

        // Coffee corner.
        Box("Coffee counter", new Vector3(0.38f, 0.46f, 3.4f), new Vector3(0.76f, 0.92f, 2.4f), wood, d);
        Box("Counter top", new Vector3(0.4f, 0.94f, 3.4f), new Vector3(0.82f, 0.04f, 2.46f), darkMetal, d, false);
        foreach (float z in new[] { 2.9f, 3.5f })
        {
            Box("Coffee machine", new Vector3(0.32f, 1.24f, z), new Vector3(0.44f, 0.56f, 0.42f), rubber, d, false);
            Box("Machine front", new Vector3(0.545f, 1.36f, z), new Vector3(0.012f, 0.2f, 0.34f), steel, d, false);
            Box("Machine light", new Vector3(0.555f, 1.43f, z + 0.1f), new Vector3(0.01f, 0.02f, 0.03f), ledRed, d, false);
            Cyl("Nozzle", new Vector3(0.5f, 1.16f, z), new Vector3(0.03f, 0.04f, 0.03f), steel, d, false);
            Cyl("Cup", new Vector3(0.5f, 1.01f, z), new Vector3(0.075f, 0.05f, 0.075f), plasticWhite, d, false);
        }
        for (int i = 0; i < 3; i++) Cyl("Cup stack", new Vector3(0.25f + i * 0.09f, 1.11f, 4.3f), new Vector3(0.08f, 0.15f - i * 0.02f, 0.08f), plasticWhite, d, false);
        Sheet(d, "Ad1", new Vector3(0.012f, 2.2f, 3.4f), 0.9f, 1.26f, -90);

        // Chest freezer against the back wall.
        Box("Freezer", new Vector3(6.1f, 0.42f, 15.45f), new Vector3(2f, 0.84f, 0.8f), plasticWhite, d);
        Box("Freezer band", new Vector3(6.1f, 0.5f, 15.04f), new Vector3(2.01f, 0.3f, 0.01f), Solid("FreezerBlue", new Color(0.08f, 0.3f, 0.55f), 0.6f, 0), d, false);
        Box("Freezer lid", new Vector3(6.1f, 0.87f, 15.45f), new Vector3(1.96f, 0.03f, 0.76f), fridgeGlass, d, false);

        // Cash machine.
        Box("Cash machine", new Vector3(23.68f, 0.8f, 1.6f), new Vector3(0.6f, 1.6f, 0.62f), Solid("AtmBlue", new Color(0.07f, 0.13f, 0.26f), 0.5f, 0.2f), d);
        Box("Cash screen", new Vector3(23.375f, 1.28f, 1.6f), new Vector3(0.012f, 0.24f, 0.34f), screenGlow, d, false);
        Box("Cash keys", new Vector3(23.34f, 1.0f, 1.6f), new Vector3(0.08f, 0.03f, 0.26f), steel, d, false);

        // Magazines under the front window.
        Box("Magazine rack", new Vector3(8.8f, 0.6f, 0.36f), new Vector3(2.4f, 1.2f, 0.36f), darkMetal, d);
        for (int i = 0; i < 3; i++)
        {
            var m = Sheet(d, "Magazines", new Vector3(8.8f, 0.3f + i * 0.36f, 0.6f - i * 0.018f), 2.3f, 0.34f, 180);
            m.transform.localRotation = Quaternion.Euler(-14, 180, 0);
        }

        // Baskets by the door.
        var basketRed = Solid("BasketRed", new Color(0.62f, 0.06f, 0.05f), 0.5f, 0f);
        for (int i = 0; i < 6; i++) BasketModel(d, new Vector3(2.45f, 0.02f + i * 0.075f, 1.1f), basketRed, 1f, R(-4, 4));
        Solid("Basket pile", new Vector3(2.45f, 0.35f, 1.1f), new Vector3(0.5f, 0.7f, 0.36f), d);

        // A row of trolleys pushed into each other, beside the entrance.
        for (int i = 0; i < 4; i++) CartModel(d, new Vector3(0.75f + i * 0.24f, 0, 0.62f), 90);
        Solid("Cart row", new Vector3(1.1f, 0.5f, 0.62f), new Vector3(1.7f, 1f, 0.55f), d);

        // Small things.
        Box("Door mat", new Vector3(4.5f, 0.006f, 1.1f), new Vector3(2.4f, 0.012f, 1.3f), rubber, d, false);
        Cyl("Bin", new Vector3(22.9f, 0.4f, 0.6f), new Vector3(0.4f, 0.4f, 0.4f), steel, d);
        foreach (int s in new[] { -1, 1 })
            Box("Wet floor sign", new Vector3(17.2f, 0.3f, 14f + s * 0.1f), new Vector3(0.28f, 0.6f, 0.02f), yellow, d, false).transform.localRotation = Quaternion.Euler(s * -17, 0, 0);
        foreach (var p in new[] { new Vector3(14.2f, 3.36f, 15f), new Vector3(1.5f, 3.36f, 1.5f), new Vector3(22.5f, 3.36f, 5.5f) }) Sph("Camera dome", p, new Vector3(0.22f, 0.2f, 0.22f), rubber, d);
        Sph("Round mirror", new Vector3(23.75f, 3.0f, 15.75f), new Vector3(0.7f, 0.7f, 0.2f), steel, d).transform.localRotation = Quaternion.Euler(25, -135, 0);
        for (int i = 0; i < 4; i++) Box("Ceiling vent", new Vector3(4 + i * 5.4f, 3.395f, 5.6f), new Vector3(0.6f, 0.012f, 0.6f), steel, d, false);
        Box("Skirting", new Vector3(23.985f, 0.06f, 11), new Vector3(0.03f, 0.12f, 22), rubber, d, false);
        Box("Skirting", new Vector3(0.015f, 0.06f, 3), new Vector3(0.03f, 0.12f, 6), rubber, d, false);

        // ---- Signs ----
        float[] aisleX = { 2.3f, 6.2f, 10.2f, 14.2f, 18.2f, 22.2f };
        for (int i = 0; i < 6; i++)
        {
            foreach (float z in new[] { 6.3f, 13.7f })
            {
                Box("Sign board", new Vector3(aisleX[i], 2.62f, z), new Vector3(1.9f, 0.48f, 0.03f), darkMetal, d, false);
                Sheet(d, "Aisle" + (i + 1), new Vector3(aisleX[i], 2.62f, z - 0.02f), 1.86f, 0.465f, 0);
                Sheet(d, "Aisle" + (i + 1), new Vector3(aisleX[i], 2.62f, z + 0.02f), 1.86f, 0.465f, 180);
                foreach (float e in new[] { -0.8f, 0.8f }) Cyl("Sign wire", new Vector3(aisleX[i] + e, 3.13f, z), new Vector3(0.012f, 0.27f, 0.012f), steel, d, false);
            }
        }
        Box("Sign board", new Vector3(15, 2.62f, 3.4f), new Vector3(2.2f, 0.56f, 0.03f), darkMetal, d, false);
        Sheet(d, "Checkout", new Vector3(15, 2.62f, 3.42f), 2.16f, 0.54f, 180);
        Sheet(d, "Checkout", new Vector3(15, 2.62f, 3.38f), 2.16f, 0.54f, 0);
        string[] doors = { "Staff", "Security", "Cold", "Manager" };
        for (int i = 0; i < 4; i++) Sheet(d, doors[i], new Vector3(DoorX[i], 2.62f, D - 0.11f), 1.5f, 0.375f, 0);
        Box("Exit box", new Vector3(4.5f, 2.95f, 0.16f), new Vector3(0.72f, 0.28f, 0.08f), rubber, d, false);
        Prim(PrimitiveType.Quad, "Exit sign", new Vector3(4.5f, 2.95f, 0.205f), new Vector3(0.68f, 0.24f, 1), exitGlow, d, false).transform.localRotation = Quaternion.Euler(0, 180, 0);
        Sheet(d, "Ad2", new Vector3(23.98f, 1.75f, 4.2f), 0.95f, 1.33f, 90);
        Sheet(d, "Ad3", new Vector3(16.9f, 1.7f, 15.89f), 0.75f, 1.05f, 0);
    }

    /// <summary>Things on the street side, added after the walkable area is worked out.</summary>
    static void DressOutside(Transform w)
    {
        Sheet(w, "Store", new Vector3(W / 2, 4.6f, -0.77f), 13f, 1.62f, 0, 1.5f);
        Lamp(w, "Sign light", new Vector3(W / 2 - 3, 4.4f, -2.2f), new Color(0.9f, 0.95f, 0.8f), 7, 7);
        Lamp(w, "Entrance light", new Vector3(4.5f, 2.9f, -1.5f), new Color(1f, 0.93f, 0.8f), 5, 6);
        Sheet(w, "Ad1", new Vector3(1.5f, 1.65f, -0.03f), 1.1f, 1.54f, 0, 0.15f);
        Sheet(w, "Ad2", new Vector3(10.6f, 1.65f, -0.03f), 1.1f, 1.54f, 0, 0.15f);
        Sheet(w, "Ad3", new Vector3(13.6f, 1.65f, -0.03f), 1.1f, 1.54f, 0, 0.15f);
        Box("Kerb", new Vector3(W / 2, -0.03f, -2.3f), new Vector3(W + 2, 0.06f, 0.2f), plasticWhite, w, false);
        for (int i = 0; i < 7; i++) Box("Parking line", new Vector3(3 + i * 2.9f, -0.012f, -7), new Vector3(0.1f, 0.01f, 4.4f), white, w, false);
    }

    static List<(Mesh mesh, Material mat)> cartParts;

    /// <summary>A wire shopping trolley. Its nose points along +Z and its wheels stand on the floor.</summary>
    static Transform CartModel(Transform parent, Vector3 at, float yaw)
    {
        var cart = Group("Cart", parent);
        if (cartParts == null)
        {
            var chrome = Solid("Chrome", new Color(0.8f, 0.82f, 0.84f), 0.75f, 0.3f);
            var handle = Solid("CartRed", new Color(0.6f, 0.05f, 0.04f), 0.5f, 0f);
            var raw = Group("raw", cart);
            void Bar(Vector3 a, Vector3 b, float t, Material m = null)
            {
                var g = Box("bar", (a + b) / 2, new Vector3(t, (b - a).magnitude + t * 0.5f, t), m != null ? m : chrome, raw, false);
                g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            }
            // A point on the wire basket: across (-1..1), up (0..1), along (0 back .. 1 front).
            Vector3 P(float u, float v, float l) => new Vector3(u * Mathf.Lerp(0.26f, 0.2f, l) * (0.88f + 0.12f * v),
                Mathf.Lerp(Mathf.Lerp(0.5f, 0.6f, l), Mathf.Lerp(1f, 0.97f, l), v), Mathf.Lerp(-0.42f, 0.42f, l) + 0.04f * l * v);
            const float wire = 0.006f;
            foreach (int u in new[] { -1, 1 })
            {
                foreach (float v in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }) Bar(P(u, v, 0), P(u, v, 1), v == 1f ? 0.016f : wire);
                for (int i = 0; i <= 14; i++) Bar(P(u, 0, i / 14f), P(u, 1, i / 14f), i % 14 == 0 ? 0.012f : wire);
            }
            foreach (int l in new[] { 0, 1 })
            {
                foreach (float v in new[] { 0f, 0.33f, 0.66f, 1f }) Bar(P(-1, v, l), P(1, v, l), v == 1f ? 0.016f : wire);
                for (int i = 1; i < 9; i++) Bar(P(i / 4.5f - 1, 0, l), P(i / 4.5f - 1, 1, l), wire);
            }
            for (int i = 0; i <= 8; i++) Bar(P(i / 4f - 1, 0, 0), P(i / 4f - 1, 0, 1), wire);
            for (int i = 1; i < 10; i++) Bar(P(-1, 0, i / 10f), P(1, 0, i / 10f), wire);
            foreach (int u in new[] { -1, 1 })
            {
                Bar(new Vector3(u * 0.235f, 0.5f, -0.41f), new Vector3(u * 0.25f, 0.17f, -0.44f), 0.022f);
                Bar(new Vector3(u * 0.25f, 0.17f, -0.46f), new Vector3(u * 0.19f, 0.17f, 0.44f), 0.022f);
                Bar(new Vector3(u * 0.185f, 0.59f, 0.3f), new Vector3(u * 0.2f, 0.17f, 0.22f), 0.018f);
                Bar(new Vector3(u * 0.26f, 1f, -0.42f), new Vector3(u * 0.26f, 1.05f, -0.55f), 0.02f);
                foreach (float z in new[] { -0.42f, 0.4f })
                {
                    float x = u * (z < 0 ? 0.25f : 0.195f);
                    Bar(new Vector3(x, 0.17f, z), new Vector3(x, 0.07f, z - 0.02f), 0.02f);
                    var wheel = Cyl("wheel", new Vector3(x, 0.06f, z - 0.02f), new Vector3(0.12f, 0.014f, 0.12f), rubber, raw, false);
                    wheel.transform.localRotation = Quaternion.Euler(0, 0, 90);
                }
            }
            Bar(new Vector3(-0.2f, 0.17f, 0.1f), new Vector3(0.2f, 0.17f, 0.1f), 0.014f);
            Bar(new Vector3(-0.27f, 1.05f, -0.55f), new Vector3(0.27f, 1.05f, -0.55f), 0.032f, handle);

            cartParts = new List<(Mesh, Material)>();
            foreach (var group in raw.GetComponentsInChildren<MeshFilter>().GroupBy(x => x.GetComponent<Renderer>().sharedMaterial))
            {
                var m = new Mesh { name = "Cart " + group.Key.name };
                m.CombineMeshes(group.Select(x => new CombineInstance { mesh = x.sharedMesh, transform = raw.worldToLocalMatrix * x.transform.localToWorldMatrix }).ToArray(), true, true);
                meshes.Add(m);
                cartParts.Add((m, group.Key));
            }
            Object.DestroyImmediate(raw.gameObject);
        }
        foreach (var (mesh, mat) in cartParts)
        {
            var part = new GameObject("Cart part");
            part.transform.SetParent(cart, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
        cart.localPosition = at;
        cart.localRotation = Quaternion.Euler(0, yaw, 0);
        return cart;
    }

    static Transform BasketModel(Transform parent, Vector3 at, Material m, float size, float yaw)
    {
        var b = Group("Basket", parent);
        const float w = 0.4f, l = 0.28f, h = 0.2f;
        Box("Floor", new Vector3(0, 0.004f, 0), new Vector3(w * 0.88f, 0.008f, l * 0.88f), m, b, false);
        for (int r = 0; r < 4; r++)
        {
            float y = 0.02f + r * h / 3.4f, g = 0.9f + r * 0.035f;
            foreach (int s in new[] { -1, 1 })
            {
                Box("Rib", new Vector3(0, y, s * l / 2 * g), new Vector3(w * g, r == 3 ? 0.024f : 0.012f, 0.008f), m, b, false);
                Box("Rib", new Vector3(s * w / 2 * g, y, 0), new Vector3(0.008f, r == 3 ? 0.024f : 0.012f, l * g), m, b, false);
            }
        }
        for (int i = 0; i < 9; i++)
            foreach (int s in new[] { -1, 1 }) Box("Bar", new Vector3((i - 4) * w * 0.11f, h / 2, s * l / 2 * 0.95f), new Vector3(0.007f, h, 0.007f), m, b, false);
        for (int i = 0; i < 6; i++)
            foreach (int s in new[] { -1, 1 }) Box("Bar", new Vector3(s * w / 2 * 0.95f, h / 2, (i - 2.5f) * l * 0.16f), new Vector3(0.007f, h, 0.007f), m, b, false);
        b.localPosition = at;
        b.localScale = Vector3.one * size;
        b.localRotation = Quaternion.Euler(0, yaw + 90, 0);
        return b;
    }

    // =====================================================================
    //  The creature
    // =====================================================================
    static void BuildCreature(GameDirector dir)
    {
        var root = new GameObject("Monster");
        root.transform.position = new Vector3(15, 0, 2);
        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.4f; agent.height = 2f; agent.acceleration = 16; agent.angularSpeed = 300; agent.stoppingDistance = 0.1f;
        agent.autoBraking = false;
        var m = root.AddComponent<Monster>();

        m.rig = BuildGhost(root.transform);
        // Only lit during a lunge, from below.
        m.faceLight = Lamp(root.transform, "Face light", new Vector3(0, 0.9f, 1.4f), new Color(1f, 0.66f, 0.48f), 0f, 3.5f);

        var pts = new List<Transform>();
        var patrol = new GameObject("Patrol points").transform;
        foreach (var p in new[] {
            new Vector3(2.4f,0,5.6f), new Vector3(2.4f,0,14.4f), new Vector3(6.2f,0,10), new Vector3(10.2f,0,10), new Vector3(14.2f,0,10), new Vector3(18.2f,0,10),
            new Vector3(22,0,11), new Vector3(22,0,2.6f), new Vector3(10,0,2.4f), new Vector3(16,0,5), new Vector3(14,0,14.6f), new Vector3(20.5f,0,14.6f),
            new Vector3(2,0,18.5f), new Vector3(8.5f,0,19), new Vector3(14,0,17.6f), new Vector3(19,0,18) })
        {
            var t = new GameObject("Point").transform;
            t.SetParent(patrol); t.position = p;
            pts.Add(t);
        }
        m.patrolPoints = pts.ToArray();
        dir.monster = m;
    }

    /// <summary>Gives a material surface relief made from a height function.</summary>
    static void Relief(Material m, string name, int size, float depth, System.Func<int, int, float> height)
    {
        Tex(name + "_n", size, (x, y) => { float v = Mathf.Clamp01(height(x, y)); return new Color(v, v, v, 1); });
        string path = ArtDir + "/" + name + "_n.png";
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.NormalMap;
        imp.convertToNormalmap = true;
        imp.heightmapScale = depth;
        imp.SaveAndReimport();
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        m.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
    }
}

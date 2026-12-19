using System;
using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the whole store scene. Menu: Night Shift > Rebuild Store.
/// Rebuilding replaces Store.unity, so edit this file (or stop using the menu) once you hand-edit the scene.
/// </summary>
public static partial class StoreBuilder
{
    const string Root = "Assets/NightShift";
    const string ArtDir = Root + "/Art";
    public const string ScenePath = Root + "/Store.unity";
    const float W = 24f, D = 16f, Back = 22f, H = 3.4f;

    static System.Random rng;
    static Material floor, wall, ceiling, metal, darkMetal, shelf, skin, deadSkin, shirt, trousers, hair, bloodMat, bloodWall, wood,
        paper, white, glass, asphalt, rubber, red, frost, eye, tooth, gore, tubeOn, tubeOff, ledRed, facade, yellow, rags;
    static List<Mesh> meshes;

    [MenuItem("Night Shift/Rebuild Store")]
    public static void BuildFromMenu()
    {
        if (!EditorUtility.DisplayDialog("Rebuild store", "This replaces Store.unity, including any changes you made to it by hand.", "Rebuild", "Cancel")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    [MenuItem("Night Shift/Open Store")]
    public static void Open()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
    }

    public static void Build()
    {
        rng = new System.Random(1998);
        meshes = new List<Mesh>();
        Directory.CreateDirectory(ArtDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        MakeMaterials();
        MakeGroceries();

        var world = new GameObject("World").transform;
        BuildShell(world);
        var shopParts = BuildFurniture(world);

        // Bake walkable areas now, before doors, the shutter and characters exist.
        var surface = world.gameObject.AddComponent<NavMeshSurface>();
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        Save(surface.navMeshData, ArtDir + "/StoreNavMesh.asset");

        BuildOutside(world);
        DressOutside(world);
        var dir = new GameObject("Game").AddComponent<GameDirector>();
        new GameObject("HUD").AddComponent<HUD>();
        BuildDoors(world, dir);
        BuildLights(world, dir);
        BuildStory(dir, shopParts);
        BuildCharacters(dir);
        BuildPlayer(dir);
        BuildCctvAndCar(dir);
        dir.look = BuildVolume();

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.32f, 0.33f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.01f, 0.009f, 0.008f);
        RenderSettings.fogDensity = 0.012f;

        SaveMeshes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Night Shift: store built.");
    }

    // =====================================================================
    //  Structure
    // =====================================================================
    static readonly float[] DoorX = { 3f, 8.5f, 14f, 20.5f };
    const float Gap = 1.7f, DoorH = 2.25f;

    static void BuildShell(Transform w)
    {
        Box("Shop floor", new Vector3(W / 2, -0.05f, Back / 2), new Vector3(W, 0.1f, Back), Tiled(floor, 24, 22), w);
        Box("Ceiling", new Vector3(W / 2, H + 0.05f, Back / 2), new Vector3(W, 0.1f, Back), Tiled(ceiling, 20, 18), w);
        var side = wall;
        Box("West wall", new Vector3(-0.1f, H / 2, Back / 2), new Vector3(0.2f, H, Back), side, w);
        Box("East wall", new Vector3(W + 0.1f, H / 2, Back / 2), new Vector3(0.2f, H, Back), side, w);
        Box("North wall", new Vector3(W / 2, H / 2, Back + 0.1f), new Vector3(W, H, 0.2f), side, w);

        // Wall between shop and back rooms, with four doorways.
        float x = 0;
        foreach (float d in DoorX)
        {
            WallPiece(w, x, d - Gap / 2);
            Box("Lintel", new Vector3(d, (DoorH + H) / 2, D), new Vector3(Gap, H - DoorH, 0.2f), wall, w);
            x = d + Gap / 2;
        }
        WallPiece(w, x, W);
        foreach (float px in new[] { 6f, 11f, 17f })
            Box("Partition", new Vector3(px, H / 2, (D + Back) / 2), new Vector3(0.2f, H, Back - D), wall, w);

        // Glass front with an open entrance from x=3 to x=6.
        Front(w, 0, 3);
        Front(w, 6, W);
        Box("Header", new Vector3(W / 2, 3.05f, 0), new Vector3(W, 0.7f, 0.2f), darkMetal, w);
    }

    static void WallPiece(Transform w, float a, float b)
    {
        Box("Back wall", new Vector3((a + b) / 2, H / 2, D), new Vector3(b - a, H, 0.2f), wall, w);
    }

    static void Front(Transform w, float a, float b)
    {
        Box("Sill", new Vector3((a + b) / 2, 0.3f, 0), new Vector3(b - a, 0.6f, 0.2f), darkMetal, w);
        Box("Glass", new Vector3((a + b) / 2, 1.65f, 0), new Vector3(b - a, 2.1f, 0.03f), glass, w);
        for (float x = a; x <= b + 0.01f; x += 3f) Box("Mullion", new Vector3(x, 1.35f, 0), new Vector3(0.09f, 2.7f, 0.16f), darkMetal, w);
    }

    static void BuildOutside(Transform w)
    {
        Box("Car park", new Vector3(W / 2, -0.07f, -10), new Vector3(60, 0.1f, 20), Tiled(asphalt, 14, 5), w);
        Box("Facade", new Vector3(W / 2, 4.6f, -0.6f), new Vector3(W + 0.6f, 3.4f, 0.3f), facade, w);
        Box("Roof edge", new Vector3(W / 2, 6.3f, 0.2f), new Vector3(W + 0.6f, 0.15f, 1.8f), darkMetal, w);
        foreach (var b in new[] { new Vector4(W / 2, -12, 40, 0.2f), new Vector4(-1, -6, 0.2f, 12.5f), new Vector4(W + 1, -6, 0.2f, 12.5f) })
        {
            var go = new GameObject("Invisible edge");
            go.transform.SetParent(w);
            go.transform.position = new Vector3(b.x, 2, b.y);
            go.AddComponent<BoxCollider>().size = new Vector3(b.z, 4, b.w);
        }
        Car(w, new Vector3(9.5f, 0, -7.5f), 90);
        Cyl("Lamp post", new Vector3(16, 2.5f, -8), new Vector3(0.14f, 2.5f, 0.14f), darkMetal, w);
        Box("Lamp", new Vector3(16, 5, -7.6f), new Vector3(0.3f, 0.1f, 0.9f), tubeOn, w);
        Lamp(w, "Street light", new Vector3(16, 4.6f, -7.2f), new Color(1f, 0.72f, 0.42f), 45, 8);
    }

    static void Car(Transform w, Vector3 pos, float yaw)
    {
        var c = Group("Parked car", w);
        Box("Body", new Vector3(0, 0.62f, 0), new Vector3(1.8f, 0.6f, 4.3f), darkMetal, c);
        Box("Cabin", new Vector3(0, 1.15f, -0.2f), new Vector3(1.6f, 0.55f, 2.1f), rubber, c);
        foreach (float x in new[] { -0.85f, 0.85f })
            foreach (float z in new[] { -1.35f, 1.35f })
                Cyl("Wheel", new Vector3(x, 0.33f, z), new Vector3(0.66f, 0.1f, 0.66f), rubber, c).transform.localRotation = Quaternion.Euler(0, 0, 90);
        c.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
    }

    // =====================================================================
    //  Furniture
    // =====================================================================
    static readonly float[] ShelfX = { 4.2f, 8.2f, 12.2f, 16.2f, 20.2f };

    static Dictionary<string, Vector3> BuildFurniture(Transform w)
    {
        var spots = new Dictionary<string, Vector3>();
        for (int i = 0; i < ShelfX.Length; i++) Gondola(w, i, new Vector3(ShelfX[i], 0, 10f), 7f);
        Fridges(w);
        FruitStand(w, new Vector3(20.6f, 0, 4.4f));
        Dress(w);

        // Checkout.
        var k = Group("Checkout", w);
        Box("Counter", new Vector3(15, 0.48f, 3.4f), new Vector3(6, 0.96f, 0.8f), wood, k);
        Box("Counter top", new Vector3(15, 0.98f, 3.4f), new Vector3(6.1f, 0.05f, 0.9f), darkMetal, k);
        Box("Belt", new Vector3(13.6f, 1.01f, 3.5f), new Vector3(2, 0.02f, 0.5f), rubber, k, false);
        Box("Register", new Vector3(15.9f, 1.13f, 3.2f), new Vector3(0.45f, 0.25f, 0.42f), darkMetal, k, false);
        Box("Receipt printer", new Vector3(15.42f, 1.05f, 3.38f), new Vector3(0.17f, 0.11f, 0.2f), rubber, k, false);
        Box("Printer slot", new Vector3(15.42f, 1.1055f, 3.43f), new Vector3(0.1f, 0.003f, 0.016f), steel, k, false);
        Box("Screen", new Vector3(15.9f, 1.42f, 3.15f), new Vector3(0.36f, 0.26f, 0.04f), rubber, k, false);
        Box("Scanner", new Vector3(15f, 1.015f, 3.45f), new Vector3(0.3f, 0.02f, 0.3f), red, k, false);
        Box("Kiosk shelf", new Vector3(16.5f, 1.2f, 0.35f), new Vector3(5, 1.7f, 0.3f), shelf, k);
        var packs = new List<GroceryMaker.Placed>();
        for (int r = 0; r < 5; r++)
            for (float x = 14.25f; x < 18.85f; x += 0.125f)
                packs.Add(new GroceryMaker.Placed { product = shop.Catalog.IndexOf(new[] { "matches", "choc", "battery", "choc", "matches" }[r]), pos = new Vector3(x, 0.45f + r * 0.29f, 0.53f), yaw = 0 });
        shop.Stock(k, Solid("Kiosk aim", new Vector3(16.5f, 1.2f, 0.52f), new Vector3(5, 1.7f, 0.06f), k), packs);
        Box("Card reader", new Vector3(14.75f, 1.04f, 3.72f), new Vector3(0.09f, 0.05f, 0.16f), rubber, k, false);
        Box("Reader screen", new Vector3(14.75f, 1.07f, 3.75f), new Vector3(0.06f, 0.006f, 0.05f), screenGlow, k, false);
        Box("Bag stand", new Vector3(17.2f, 1.14f, 3.5f), new Vector3(0.3f, 0.28f, 0.2f), steel, k, false);

        // Promo table that holds the torch.
        Box("Promo table", new Vector3(10.2f, 0.4f, 5.1f), new Vector3(0.9f, 0.8f, 0.7f), red, w);
        Box("Table top", new Vector3(10.2f, 0.805f, 5.1f), new Vector3(0.96f, 0.03f, 0.76f), plasticWhite, w, false);
        Sheet(w, "Ad2", new Vector3(10.2f, 0.4f, 4.745f), 0.52f, 0.73f, 0);
        Sheet(w, "Ad2", new Vector3(10.2f, 0.4f, 5.455f), 0.52f, 0.73f, 180);

        // Pallets and boxes that break up the open floor.
        Boxes(w, new Vector3(1.2f, 0, 15f)); Boxes(w, new Vector3(23.2f, 0, 14.8f));

        // Staff room.
        var s = Group("Staff room", w);
        Box("Table", new Vector3(3.8f, 0.72f, 20), new Vector3(1.6f, 0.06f, 0.9f), wood, s);
        foreach (float x in new[] { 3.1f, 4.5f }) foreach (float z in new[] { 19.65f, 20.35f }) Box("Leg", new Vector3(x, 0.35f, z), new Vector3(0.06f, 0.7f, 0.06f), metal, s, false);
        Box("Chair", new Vector3(3.6f, 0.45f, 19.1f), new Vector3(0.45f, 0.05f, 0.45f), rubber, s);
        Box("Chair back", new Vector3(3.6f, 0.75f, 18.9f), new Vector3(0.45f, 0.55f, 0.05f), rubber, s, false);
        Box("Kitchen unit", new Vector3(5.5f, 0.45f, 18.6f), new Vector3(0.7f, 0.9f, 2.2f), white, s);

        // Security room.
        var v = Group("Security room", w);
        Box("Desk", new Vector3(8.5f, 0.38f, 21.4f), new Vector3(2.6f, 0.76f, 0.8f), darkMetal, v);
        Box("Rack", new Vector3(10.5f, 1, 20), new Vector3(0.7f, 2, 0.9f), darkMetal, v);

        // Cold room.
        var f = Group("Cold room", w);
        Box("Frosted wall", new Vector3(14, H / 2, Back - 0.06f), new Vector3(5.8f, H, 0.1f), frost, f);
        Box("Cold shelf", new Vector3(11.5f, 1, 19.8f), new Vector3(0.6f, 2, 3.6f), metal, f);
        var wrapped = shop.Wrapped();
        var wrapCloth = Mat("WrapCloth", Color.white, Tex("WrapCloth", 256, (x, y) =>
        {
            // Dirty sheet, with blood that ran down to the head.
            float v = 0.5f + 0.12f * Mathf.PerlinNoise(x * 0.05f, y * 0.4f) - 0.06f * Mathf.PerlinNoise(x * 0.2f, y * 0.03f);
            float stain = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.42f, 0.7f, Mathf.PerlinNoise(x * 0.045f + 3, y * 0.012f)));
            return Color.Lerp(new Color(v, v * 0.94f, v * 0.82f, 0.15f), new Color(0.2f, 0.02f, 0.015f, 0.6f), stain * 0.9f);
        }), 0, 1);
        for (int i = 0; i < 4; i++)
        {
            float x = 12.9f + i * 1.0f, z = 18.4f + (i % 2) * 1.1f;
            Cyl("Chain", new Vector3(x, 3f, z), new Vector3(0.025f, 0.45f, 0.025f), metal, f, false);
            // People, wrapped in cloth and hung by the feet.
            var h = Group("Hanging", f);
            var body = new GameObject("Wrapped body");
            body.transform.SetParent(h, false);
            body.AddComponent<MeshFilter>().sharedMesh = wrapped;
            body.AddComponent<MeshRenderer>().sharedMaterial = wrapCloth;
            h.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, R(0, 360), 0));
        }

        // Manager's office.
        var o = Group("Office", w);
        Box("Office desk", new Vector3(20.5f, 0.38f, 20.2f), new Vector3(2, 0.76f, 0.9f), wood, o);
        Box("Cabinet", new Vector3(23.5f, 0.7f, 19), new Vector3(0.7f, 1.4f, 1.6f), metal, o);
        Box("Safe", new Vector3(17.6f, 0.45f, 21.4f), new Vector3(0.8f, 0.9f, 0.8f), darkMetal, o);

        // Keypad pillar by the entrance.
        Box("Pillar", new Vector3(6.5f, H / 2, 0.35f), new Vector3(0.5f, H, 0.5f), plasticWhite, w);

        // Hiding lockers.
        Locker(w, new Vector3(0.6f, 0, 21.4f), 180);
        Locker(w, new Vector3(11.4f, 0, 15.5f), 180);
        Locker(w, new Vector3(17.5f, 0, 15.5f), 180);
        Locker(w, new Vector3(19.8f, 0, 0.65f), 0);
        Locker(w, new Vector3(22.9f, 0, 21.4f), 180);
        return spots;
    }

    static void Boxes(Transform w, Vector3 at)
    {
        Box("Crate", at + new Vector3(0, 0.3f, 0), new Vector3(0.7f, 0.6f, 0.7f), wood, w).transform.Rotate(0, R(-12, 12), 0);
        Box("Crate", at + new Vector3(0.05f, 0.8f, 0), new Vector3(0.5f, 0.4f, 0.5f), wood, w).transform.Rotate(0, R(-25, 25), 0);
    }

    static void Locker(Transform w, Vector3 at, float yaw)
    {
        var l = Group("Locker", w);
        var body = Box("Locker body", new Vector3(0, 1.02f, 0), new Vector3(0.8f, 2.04f, 0.75f), metal, l);
        for (int i = 0; i < 5; i++) Box("Vent", new Vector3(0, 1.45f + i * 0.06f, 0.38f), new Vector3(0.4f, 0.02f, 0.01f), rubber, l, false);
        Box("Handle", new Vector3(0.28f, 1.05f, 0.39f), new Vector3(0.03f, 0.18f, 0.03f), darkMetal, l, false);
        var inside = new GameObject("Inside").transform;
        inside.SetParent(l, false);
        var it = body.AddComponent<Interactable>();
        it.id = "hide"; it.prompt = "Hide"; it.insidePoint = inside;
        l.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
    }

    // =====================================================================
    //  Doors and shutter
    // =====================================================================
    static void BuildDoors(Transform w, GameDirector dir)
    {
        string[] ids = { "door_staff", "door_cctv", "door_cold", "door_office" };
        for (int i = 0; i < 4; i++)
        {
            var root = new GameObject(ids[i]).transform;
            root.SetParent(w);
            root.position = new Vector3(DoorX[i], 0, D);
            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(-Gap / 2, 0, 0);
            var leaf = Box("Leaf", new Vector3(Gap / 2, DoorH / 2, 0), new Vector3(Gap, DoorH, 0.07f), i == 2 ? frost : i == 3 ? wood : darkMetal, hinge);
            Box("Handle", new Vector3(Gap - 0.15f, 1.05f, -0.07f), new Vector3(0.14f, 0.03f, 0.06f), metal, hinge, false);
            var door = root.gameObject.AddComponent<Door>();
            door.hinge = hinge;
            door.leaf = leaf.GetComponent<Collider>();
            door.obstacle = root.gameObject.AddComponent<NavMeshObstacle>();
            door.obstacle.center = Vector3.up;
            door.obstacle.size = new Vector3(Gap + 0.1f, 2, 0.5f);
            door.obstacle.carving = true;
            var it = root.gameObject.AddComponent<Interactable>();
            it.id = ids[i]; it.door = door;
            if (i == 0) Box("Keypad", new Vector3(Gap / 2 + 0.25f, 1.3f, -0.12f), new Vector3(0.14f, 0.2f, 0.04f), rubber, root);
            if (i == 2) dir.coldDoor = door;
            if (i == 3) dir.officeDoor = door;
        }

        var sh = Group("Shutter", w);
        var slab = Box("Slab", Vector3.zero, new Vector3(W, 2.8f, 0.05f), metal, sh);
        for (int i = 0; i < 18; i++) Box("Slat", new Vector3(0, -1.35f + i * 0.158f, 0.03f), new Vector3(W, 0.03f, 0.03f), darkMetal, sh, false);
        sh.position = new Vector3(W / 2, 4.35f, -0.25f);
        dir.shutter = sh;
        dir.shutterCollider = slab.GetComponent<Collider>();
        var out1 = new GameObject("Outside the cold room").transform;
        out1.position = new Vector3(DoorX[2], 0, D - 1.2f);
        dir.coldDoorOutside = out1;
    }

    // =====================================================================
    //  Lighting
    // =====================================================================
    static void BuildLights(Transform w, GameDirector dir)
    {
        var g = Group("Lights", w);
        var lights = new List<Light>();
        var tubes = new List<Renderer>();
        void Fixture(Vector3 p)
        {
            Box("Housing", p + Vector3.up * 0.05f, new Vector3(0.68f, 0.06f, 1.3f), white, g, false);
            var t = Box("Tube", p, new Vector3(0.6f, 0.04f, 1.2f), tubeOn, g, false);
            t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            tubes.Add(t.GetComponent<Renderer>());
            lights.Add(Lamp(g, "Ceiling light", p - Vector3.up * 0.85f, new Color(0.97f, 0.99f, 0.95f), 6f, 9f));
        }
        foreach (float x in new[] { 2.4f, 6.2f, 10.2f, 14.2f, 18.2f, 22.2f })
            foreach (float z in new[] { 3f, 8f, 13f }) Fixture(new Vector3(x, H - 0.1f, z));
        foreach (float x in DoorX) Fixture(new Vector3(x, H - 0.1f, 19));
        var cooler = Box("Cooler strip", new Vector3(0.75f, 2.12f, 10), new Vector3(0.05f, 0.04f, 6.8f), tubeOn, g, false);
        foreach (float z in new[] { 7.6f, 10f, 12.4f }) lights.Add(Lamp(g, "Fridge light", new Vector3(0.62f, 1.9f, z), new Color(0.97f, 0.98f, 0.94f), 1.6f, 2.6f));
        var pr = new GameObject("Reflections").AddComponent<ReflectionProbe>();
        pr.transform.SetParent(g, false);
        pr.transform.position = new Vector3(12, 1.6f, 4.8f);
        pr.center = new Vector3(0, 0.1f, 6.2f);
        pr.size = new Vector3(24.2f, 3.6f, 22.2f);
        pr.boxProjection = true;
        pr.mode = ReflectionProbeMode.Realtime;
        pr.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        pr.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        pr.resolution = 256;
        pr.nearClipPlane = 0.1f;
        dir.probe = pr;
        tubes.Add(cooler.GetComponent<Renderer>());
        dir.mainLights = lights.ToArray();
        dir.tubes = tubes.ToArray();
        dir.tubeOn = tubeOn;
        dir.tubeOff = tubeOff;

        var em = new List<Light>();
        foreach (var p in new[] { new Vector3(4.5f, 3.1f, 1), new Vector3(10, 3.1f, 5), new Vector3(18.2f, 3.1f, 14.5f), new Vector3(2.3f, 3.1f, 14.5f), new Vector3(23, 3.1f, 8), new Vector3(20.5f, 3.1f, 19) })
            em.Add(Lamp(g, "Emergency light", p, new Color(1f, 0.07f, 0.04f), 5.5f, 9f));
        dir.emergencyLights = em.ToArray();
    }

    static Light Lamp(Transform parent, string name, Vector3 pos, Color c, float intensity, float range)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = pos;
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    // =====================================================================
    //  Story objects
    // =====================================================================
    static void BuildStory(GameDirector dir, Dictionary<string, Vector3> spots)
    {
        var story = new GameObject("Story").transform;

        Goal(story, "goal_milk", new Vector3(0.7f, 1.35f, 8.2f));
        Goal(story, "goal_bread", new Vector3(12.6f, 1.15f, 8.4f));
        Goal(story, "goal_battery", new Vector3(19.8f, 1.15f, 8.2f));
        Goal(story, "goal_exit", new Vector3(4.5f, 0.6f, 0));

        var pay = Solid("Pay here", new Vector3(15, 1.25f, 3.5f), new Vector3(3, 0.6f, 0.8f), story);
        pay.GetComponent<Collider>().isTrigger = true;
        Tag(pay, "checkout", "Pay");
        var rad = new GameObject("Radio point").transform;
        rad.SetParent(story); rad.position = new Vector3(12, 3, 8);
        dir.radioPoint = rad;

        var dark = Group("Appears in the dark", story);
        var torch = Item(dark, "torch", "Take the torch", new Vector3(10.2f, 0.87f, 5.1f), new Vector3(0.001f, 0.001f, 0.001f), yellow, 0.75f);
        var tt = torch.transform;
        Cyl("Handle", new Vector3(0, 0, -0.06f), new Vector3(0.062f, 0.12f, 0.062f), yellow, tt, false).transform.localRotation = Quaternion.Euler(90, 0, 0);
        Cyl("Grip", new Vector3(0, 0, -0.1f), new Vector3(0.067f, 0.05f, 0.067f), rubber, tt, false).transform.localRotation = Quaternion.Euler(90, 0, 0);
        Cyl("Head", new Vector3(0, 0.012f, 0.1f), new Vector3(0.11f, 0.05f, 0.11f), rubber, tt, false).transform.localRotation = Quaternion.Euler(90, 0, 0);
        Cyl("Lens", new Vector3(0, 0.012f, 0.152f), new Vector3(0.09f, 0.003f, 0.09f), tubeOn, tt, false).transform.localRotation = Quaternion.Euler(90, 0, 0);
        Sph("Blinker", new Vector3(0, 0.045f, 0.0f), Vector3.one * 0.02f, ledRed, tt);
        tt.localRotation = Quaternion.Euler(0, 130, 0);
        Lamp(tt, "Torch glow", new Vector3(0, 0.28f, 0), new Color(1, 0.12f, 0.06f), 0.7f, 2.4f);
        // The one light still on: a small night light in the ceiling between the checkout and the aisles.
        var night = new Color(1f, 0.74f, 0.45f);
        Cyl("Night light base", new Vector3(13.2f, 3.385f, 5.3f), new Vector3(0.26f, 0.015f, 0.26f), plasticWhite, dark, false);
        Sph("Night light", new Vector3(13.2f, 3.36f, 5.3f), new Vector3(0.2f, 0.12f, 0.2f), Glow("NightGlow", night, 2.2f), dark);
        Lamp(dark, "Night light glow", new Vector3(13.2f, 2.9f, 5.3f), night, 2.4f, 10f);

        // Small lit things that die with the power.
        var powered = new List<GameObject>();
        foreach (var t in GameObject.Find("World").GetComponentsInChildren<Transform>())
            if (t.name == "Exit sign" || t.name == "Cash screen" || t.name == "Reader screen" || t.name == "Machine light") powered.Add(t.gameObject);
        dir.powered = powered.ToArray();
        dir.torchItem = torch.GetComponent<Interactable>();

        // ---- After the reveal ----
        var r = Group("Appears after the reveal", story);
        // The receipt grows out of the printer while the game runs. This is only where it can be read from.
        var slip = Group("receipt", r);
        slip.position = new Vector3(15.42f, 1.06f, 3.66f);
        Halo(slip.gameObject, 0.42f);
        Tag(slip.gameObject, "receipt", "Read the receipt");
        var strip = new GameObject("Receipt paper");
        strip.transform.SetParent(r, false);
        strip.transform.localPosition = new Vector3(15.42f, 1.103f, 3.43f);
        strip.AddComponent<MeshFilter>();
        strip.AddComponent<MeshRenderer>().sharedMaterial = Picture("ReceiptStrip");
        dir.receiptPaper = strip.AddComponent<ReceiptPaper>();
        // A delivery order dated 1989, lying beside the till.
        var order = Group("order", r);
        order.position = new Vector3(16.5f, 1.01f, 3.52f);
        Halo(order.gameObject, 0.44f);
        Tag(order.gameObject, "order", "Read the delivery order");
        var form = Prim(PrimitiveType.Quad, "Delivery order", new Vector3(16.5f, 1.012f, 3.52f), new Vector3(0.27f, 0.35f, 1), Picture("DeliveryOrder"), r, false);
        form.transform.localRotation = Quaternion.Euler(90, 172, 0);
        Splat(r, new Vector3(14.6f, 1.013f, 3.4f), 0.9f);
        Splat(r, new Vector3(15f, 0.012f, 2f), 2.6f);
        // Drag trail from the checkout to the staff room.
        for (int i = 0; i < 12; i++)
        {
            float t = i / 11f;
            var p = Vector3.Lerp(new Vector3(11.5f, 0.012f + i * 0.0006f, 4.6f), new Vector3(6.2f, 0.012f + i * 0.0006f, 5f), Mathf.Min(1, t * 2.2f));
            if (t > 0.45f) p = Vector3.Lerp(new Vector3(6.2f, p.y, 5), new Vector3(3.2f + 2.2f * (1 - t), p.y, 15.3f), (t - 0.45f) / 0.55f);
            Splat(r, p, R(0.8f, 1.4f));
        }
        Splat(r, new Vector3(14, 0.013f, 14.6f), 2f);
        Splat(r, new Vector3(22, 0.013f, 8.6f), 1.8f);
        WallSplat(r, new Vector3(23.985f, 1.7f, 11.5f), 2.2f, 90);
        WallSplat(r, new Vector3(10f, 1.6f, 15.885f), 1.8f, 0);
        foreach (var p in new[] { new Vector3(16.8f, 1.12f, 11.2f), new Vector3(5.5f, 0.98f, 18.2f), new Vector3(9.2f, 0.84f, 21.3f), new Vector3(8.7f, 1.12f, 7.6f), new Vector3(20.8f, 0.82f, 20f) })
            Item(r, "battery", "Take batteries", p, new Vector3(0.12f, 0.07f, 0.09f), yellow, 0.4f);

        // Staff room
        var poster = Box("Poster", new Vector3(3, 1.6f, 21.97f), new Vector3(0.7f, 0.9f, 0.02f), paper, r);
        Sheet(r, "PosterWall", new Vector3(3, 1.6f, 21.955f), 0.7f, 0.9f, 0);
        Tag(poster, "poster", "Read the poster");
        Item(r, "key", "Take the key", new Vector3(3.7f, 0.775f, 19.95f), new Vector3(0.12f, 0.02f, 0.05f), yellow, 0.4f);
        WallSplat(r, new Vector3(0.015f, 1.5f, 18.5f), 1.8f, -90);
        Splat(r, new Vector3(2.5f, 0.012f, 18.6f), 2.2f);

        // Cold room body
        // The body, his blood, the fuse and his tag belong together, so that the game can lay him somewhere else every night.
        var man = new List<Transform>();
        void Keep() => man.Add(r.GetChild(r.childCount - 1));
        Corpse(r, new Vector3(15.6f, 0, 21.2f), 200, shirt); Keep();
        Splat(r, new Vector3(15.3f, 0.012f, 20.6f), 2.6f); Keep();
        Item(r, "fuse", "Take the fuse from his hand", new Vector3(14.85f, 0.12f, 20.35f), new Vector3(0.07f, 0.07f, 0.2f), yellow, 0.5f); Keep();
        Lamp(r, "Cold glow", new Vector3(14, 2.6f, 20), new Color(0.92f, 0.95f, 0.86f), 1.0f, 5.5f);
        WallSplat(r, new Vector3(13.2f, 1.2f, 21.88f), 1.6f, 0);
        // The way out once the door has slammed: a card on the shelf, the tag on his wrist, and a keypad beside the door.
        var card = Group("Cold card", r);
        card.position = new Vector3(11.812f, 1.45f, 20.7f);
        Sheet(card, "ColdCard", Vector3.zero, 0.26f, 0.335f, -90);
        Halo(card.gameObject, 0.5f);
        Tag(card.gameObject, "coldcard", "Read the card");
        // Three more numbers: on one of the wrapped bodies, on the end of the shelf, and low on the back wall.
        // The game writes a new digit on each of them every night.
        var ink = new Color(0.33f, 0.08f, 0.06f);
        var hang = Clue(r, "num_hang", "Look at the tag", "NumHang", new Vector3(13.9f, 1.3f, 19.85f), 0.13f, 0.18f, 180);
        var shelfNumber = Clue(r, "num_shelf", "Look at the cardboard", "NumShelf", new Vector3(11.5f, 0.85f, 17.985f), 0.17f, 0.17f, 0);
        var wall = Clue(r, "num_wall", "Look at the wall", null, new Vector3(12.5f, 0.55f, Back - 0.125f), 0.33f, 0.4f, 0);
        var tagPaper = hang.GetComponentInChildren<Renderer>().sharedMaterial;
        tagPaper.SetColor("_BaseColor", new Color(0.5f, 0.47f, 0.4f)); // dark enough to read in the torch
        EditorUtility.SetDirty(tagPaper);
        var digits = new List<Renderer>
        {
            Digit(hang.GetChild(0), "Hang", new Vector3(0f, -0.08f, -0.002f), new Vector2(0.75f, 0.53f), ink),
            Digit(shelfNumber.GetChild(0), "Shelf", new Vector3(0f, 0f, -0.002f), new Vector2(0.8f, 0.8f), ink),
            Digit(wall, "Wall", Vector3.zero, new Vector2(0.4f, 0.4f), new Color(0.3f, 0.02f, 0.02f)),
        };
        var label = Group("Repair tag", r);
        label.position = new Vector3(14.9f, 0.1f, 20.97f);
        var tagSheet = Sheet(label, "RepairTag", Vector3.zero, 0.2f, 0.106f, 0);
        tagSheet.transform.localRotation = Quaternion.Euler(78, 15, 0);
        digits.Add(Digit(tagSheet.transform, "Tag", new Vector3(0.18f, -0.13f, -0.002f), new Vector2(0.25f, 0.47f), ink));
        dir.coldDigits = digits.ToArray();
        Halo(label.gameObject, 0.42f);
        Tag(label.gameObject, "coldtag", "Read the tag on his wrist");
        man.Add(label);
        var repairMan = Group("Repair man", r);
        repairMan.position = new Vector3(15.6f, 0, 21.2f);
        foreach (var part in man) part.SetParent(repairMan, true);
        dir.repairMan = repairMan;
        dir.coldCard = card;
        dir.coldHang = hang;
        dir.coldShelf = shelfNumber;
        dir.coldWall = wall;
        var release = Group("Cold room keypad", r);
        release.position = new Vector3(DoorX[2] + Gap / 2 + 0.3f, 1.35f, D + 0.12f);
        Box("Pad", Vector3.zero, new Vector3(0.17f, 0.25f, 0.04f), rubber, release, false);
        for (int i = 0; i < 12; i++) Box("Pad key", new Vector3((i % 3 - 1) * 0.045f, 0.03f - i / 3 * 0.038f, 0.023f), new Vector3(0.032f, 0.026f, 0.01f), metal, release, false);
        Box("Pad light", new Vector3(0, 0.09f, 0.022f), new Vector3(0.1f, 0.016f, 0.01f), ledRed, release, false);
        Halo(release.gameObject, 0.45f);
        Tag(release.gameObject, "coldpad", "Use the keypad");

        var fb = Box("Fuse box", new Vector3(23.92f, 1.5f, 9), new Vector3(0.14f, 0.7f, 0.5f), metal, story);
        Box("Warning label", new Vector3(23.845f, 1.65f, 9), new Vector3(0.01f, 0.14f, 0.2f), yellow, story, false);
        Tag(fb, "fusebox", "Fit the fuse");
        Lamp(r, "Fuse box lamp", new Vector3(23.5f, 2.1f, 9), new Color(1, 0.7f, 0.2f), 0.35f, 2.5f);

        // Office
        Corpse(r, new Vector3(22f, 0, 18.3f), 60, white);
        Splat(r, new Vector3(21.7f, 0.012f, 18.2f), 2.8f);
        WallSplat(r, new Vector3(20.5f, 1.9f, 21.985f), 2.6f, 0);
        var conf = Box("Confession", new Vector3(20.4f, 0.775f, 20.05f), new Vector3(0.24f, 0.01f, 0.32f), paper, r);
        Tag(conf, "confession", "Read the letter");
        Halo(conf, 0.45f);

        var pad = Box("Shutter keypad", new Vector3(6.5f, 1.4f, 0.63f), new Vector3(0.22f, 0.32f, 0.05f), rubber, story);
        Tag(pad, "shutterpad", "Enter the code");

        // ---- Bloody hands, and bodies that are not there until they are ----
        handMat = Cutout("HandPrint", Print("HandPrint"));
        Hand(r, new Vector3(12.8f, 1.35f, D + 0.112f), 180, 12); Hand(r, new Vector3(12.55f, 1.1f, D + 0.112f), 180, -20); Hand(r, new Vector3(12.75f, 0.75f, D + 0.112f), 180, 6);
        Hand(r, new Vector3(12.8f, 1.2f, D - 0.112f), 0, -15); Hand(r, new Vector3(12.5f, 0.8f, D - 0.112f), 0, 10);
        Hand(r, new Vector3(4.15f, 1.1f, D - 0.112f), 0, 18); Hand(r, new Vector3(4.4f, 0.7f, D - 0.112f), 0, 35);
        Hand(r, new Vector3(23.985f, 1.35f, 8.3f), 90, -8); Hand(r, new Vector3(23.985f, 1.05f, 8.05f), 90, 14);
        Hand(r, new Vector3(11.35f, 1.15f, 15.115f), 0, 8); Hand(r, new Vector3(17.6f, 0.9f, 15.115f), 0, -12);
        // Dragged into the cold room.
        for (int i = 0; i < 9; i++) Splat(r, new Vector3(R(13.7f, 14.3f), 0.0125f + i * 0.0005f, 15.4f + i * 0.45f), R(0.5f, 0.9f));
        var hand = Prim(PrimitiveType.Quad, "Hand print", Vector3.zero, new Vector3(0.26f, 0.26f, 1), handMat, story, false);
        hand.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        dir.handPrint = hand;
        var bodies = new List<GameObject>();
        foreach (var at in new[] { new Vector4(6.7f, 0, 13.4f, 20), new Vector4(18.6f, 0, 7.4f, 200), new Vector4(21.8f, 0, 12.4f, 160), new Vector4(2.8f, 0, 8.6f, 340) })
        {
            var g = Group("Spare body", story);
            Corpse(g, Vector3.zero, at.w, white);
            Splat(g, new Vector3(0, 0.026f, 0), 2.1f);
            g.position = new Vector3(at.x, 0, at.z);
            bodies.Add(g.gameObject);
        }
        dir.spareBodies = bodies.ToArray();

        // ---- After power returns: much more blood ----
        var pw = Group("Appears after power", story);
        Box("Pad light", new Vector3(6.5f, 1.5f, 0.66f), new Vector3(0.12f, 0.03f, 0.01f), ledRed, pw, false);
        for (int i = 0; i < 16; i++) Splat(pw, new Vector3(R(2, 22), 0.02f + i * 0.0007f, R(1.5f, 6f)), R(0.8f, 2.4f));
        WallSplat(pw, new Vector3(23.984f, 1.6f, 6), 2.6f, 90);
        Corpse(pw, new Vector3(13.5f, 1.0f, 3.3f), 90, white);

        dir.showInDark = dark.gameObject;
        dir.showAfterReveal = r.gameObject;
        dir.showAfterPower = pw.gameObject;
    }

    static void Goal(Transform parent, string id, Vector3 at)
    {
        var t = Group(id, parent);
        t.position = at;
        Tag(t.gameObject, id, "");
    }

    static GameObject Item(Transform parent, string id, string prompt, Vector3 pos, Vector3 size, Material m, float reach)
    {
        var holder = Group(id, parent);
        holder.position = pos;
        if (id == "battery")
        {
            var pack = shop.Catalog.Make(shop.Catalog.IndexOf("battery"));
            pack.transform.SetParent(holder, false);
            pack.transform.localPosition = Vector3.up * (0.014f - size.y / 2);
            pack.transform.localRotation = Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 0, R(-40, 40));
        }
        else Box(id + " model", Vector3.zero, size, m, holder, false);
        Halo(holder.gameObject, reach);
        Tag(holder.gameObject, id, prompt);
        return holder.gameObject;
    }

    /// <summary>A generous invisible trigger, so small things are easy to aim at.</summary>
    static void Halo(GameObject go, float size)
    {
        var b = go.AddComponent<BoxCollider>();
        var s = go.transform.localScale;
        b.size = new Vector3(size / s.x, size * 0.8f / s.y, size / s.z);
        b.isTrigger = true;
    }

    static void Tag(GameObject go, string id, string prompt)
    {
        var i = go.AddComponent<Interactable>();
        i.id = id;
        i.prompt = prompt;
    }

    static void Splat(Transform p, Vector3 at, float size)
    {
        var q = Prim(PrimitiveType.Quad, "Blood", at, Vector3.one * size, bloodMat, p, false);
        q.transform.localRotation = Quaternion.Euler(90, R(0, 360), 0);
        q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static Material handMat;

    /// <summary>A bloody handprint on a wall. "yaw" is the direction you look in to see it.</summary>
    static void Hand(Transform p, Vector3 at, float yaw, float roll)
    {
        var q = Prim(PrimitiveType.Quad, "Hand print on wall", at, new Vector3(0.25f, 0.25f, 1), handMat, p, false);
        q.transform.localRotation = Quaternion.Euler(0, yaw, roll);
        q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static Transform Clue(Transform p, string id, string prompt, string picture, Vector3 at, float w, float h, float yaw)
    {
        var g = Group(id, p);
        g.position = at;
        if (picture != null) Sheet(g, picture, Vector3.zero, w, h, yaw);
        else g.localRotation = Quaternion.Euler(0, yaw, 0);
        Halo(g.gameObject, 0.42f);
        Tag(g.gameObject, id, prompt);
        return g;
    }

    /// <summary>A handwritten digit on top of a picture. The game chooses which digit.</summary>
    static Renderer Digit(Transform on, string name, Vector3 local, Vector2 size, Color ink)
    {
        var m = Cutout("Digit" + name, AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir.Replace("/Art", "") + "/Resources/Digits/8.png"));
        m.SetColor("_BaseColor", ink);
        m.SetFloat("_Smoothness", 0.2f);
        var q = Prim(PrimitiveType.Quad, "Digit " + name, Vector3.zero, Vector3.one, m, on, false);
        q.transform.localPosition = local;
        q.transform.localRotation = Quaternion.identity;
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = q.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    static void WallSplat(Transform p, Vector3 at, float size, float yaw)
    {
        var q = Prim(PrimitiveType.Quad, "Wall blood", at, Vector3.one * size, bloodWall, p, false);
        q.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static void Corpse(Transform parent, Vector3 at, float yaw, Material top)
    {
        var c = Group("Body", parent);
        var bag = Solid("BodyBag", new Color(0.035f, 0.037f, 0.04f), 0.72f, 0f);
        Sph("Bag legs", new Vector3(0, 0.1f, -0.5f), new Vector3(0.42f, 0.24f, 1.1f), bag, c);
        Sph("Bag chest", new Vector3(0, 0.14f, 0.12f), new Vector3(0.56f, 0.34f, 0.95f), bag, c);
        Sph("Bag head", new Vector3(0, 0.13f, 0.62f), new Vector3(0.3f, 0.27f, 0.42f), bag, c);
        Sph("Bag feet", new Vector3(0.02f, 0.13f, -0.98f), new Vector3(0.28f, 0.28f, 0.26f), bag, c);
        Sph("Open", new Vector3(0.05f, 0.24f, 0.2f), new Vector3(0.22f, 0.17f, 0.5f), gore, c);
        for (int i = 0; i < 4; i++) Limb(c, new Vector3(-0.06f, 0.315f - i * 0.003f, 0.08f + i * 0.08f), new Vector3(0.17f, 0.28f, 0.1f + i * 0.08f), 0.02f, tooth);
        // One arm has slipped out.
        Limb(c, new Vector3(0.2f, 0.14f, 0.3f), new Vector3(0.5f, 0.05f, 0.36f), 0.075f, deadSkin);
        Limb(c, new Vector3(0.5f, 0.05f, 0.36f), new Vector3(0.74f, 0.035f, 0.52f), 0.06f, deadSkin);
        Sph("Palm", new Vector3(0.79f, 0.03f, 0.55f), new Vector3(0.1f, 0.04f, 0.09f), deadSkin, c);
        for (int i = 0; i < 4; i++) Limb(c, new Vector3(0.81f, 0.03f, 0.585f - i * 0.022f), new Vector3(0.89f, 0.028f + i % 2 * 0.02f, 0.63f - i * 0.035f), 0.017f, deadSkin);
        c.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
    }

    // =====================================================================
    //  Characters
    // =====================================================================
    static void BuildCharacters(GameDirector dir)
    {
        dir.cashier = Person("Cashier", null, out var head);
        dir.cashierHead = head;
        dir.cashier.transform.position = new Vector3(15, 0, 2.2f);

        BuildCreature(dir);
    }

    static GameObject Person(string name, Transform parent, out Transform head)
    {
        var p = new GameObject(name);
        if (parent != null) p.transform.SetParent(parent, false);
        var t = p.transform;
        foreach (int s in new[] { -1, 1 })
        {
            Limb(t, new Vector3(s * 0.09f, 0.9f, 0), new Vector3(s * 0.1f, 0.08f, 0), 0.14f, trousers);
            Box("Shoe", new Vector3(s * 0.1f, 0.05f, 0.05f), new Vector3(0.1f, 0.09f, 0.26f), rubber, t, false);
            Limb(t, new Vector3(s * 0.2f, 1.36f, 0), new Vector3(s * 0.225f, 1.1f, -0.01f), 0.1f, shirt);
            Limb(t, new Vector3(s * 0.225f, 1.1f, -0.01f), new Vector3(s * 0.13f, 1.0f, 0.22f), 0.082f, shirt);
            for (int i = 0; i < 4; i++) Limb(t, new Vector3(s * (0.1f + i * 0.017f), 1.0f, 0.3f), new Vector3(s * (0.09f + i * 0.02f), 0.99f, 0.37f), 0.016f, skin);
            Sph("Hand", new Vector3(s * 0.125f, 1.0f, 0.275f), new Vector3(0.085f, 0.04f, 0.1f), skin, t);
        }
        Cap("Torso", new Vector3(0, 1.15f, 0), new Vector3(0.37f, 0.3f, 0.23f), shirt, t, false);
        Box("Name badge", new Vector3(0.09f, 1.28f, 0.115f), new Vector3(0.07f, 0.025f, 0.01f), white, t, false);
        Limb(t, new Vector3(0, 1.4f, 0), new Vector3(0, 1.53f, 0.01f), 0.095f, skin);
        head = Pivot(t, "Head", new Vector3(0, 1.52f, 0.01f));
        Sph("Face", new Vector3(0, 0.1f, 0.01f), new Vector3(0.17f, 0.24f, 0.2f), skin, head);
        Sph("Hair", new Vector3(0, 0.13f, -0.02f), new Vector3(0.195f, 0.235f, 0.2f), hair, head);
        Cap("Ponytail", new Vector3(0, 0.02f, -0.12f), new Vector3(0.07f, 0.12f, 0.06f), hair, head, false);
        for (int i = 0; i < 17; i++)
        {
            float a = Mathf.Lerp(-100, 100, i / 16f) * Mathf.Deg2Rad;
            var top = new Vector3(Mathf.Sin(a) * 0.088f, 0.17f, Mathf.Cos(a) * 0.1f);
            Limb(head, top, new Vector3(Mathf.Sin(a) * 0.098f + R(-0.008f, 0.008f), -0.1f - R(0, 0.1f), Mathf.Cos(a) * 0.118f), 0.026f, hair);
        }
        Sph("Cap", new Vector3(0, 0.185f, -0.005f), new Vector3(0.215f, 0.12f, 0.235f), shirt, head);
        Box("Cap peak", new Vector3(0, 0.17f, 0.14f), new Vector3(0.16f, 0.012f, 0.11f), shirt, head, false).transform.localRotation = Quaternion.Euler(12, 0, 0);
        Box("Apron", new Vector3(0, 1.02f, 0.105f), new Vector3(0.27f, 0.5f, 0.02f), rubber, t, false);
        head.localRotation = Quaternion.Euler(26, 0, 0);
        return p;
    }

    // =====================================================================
    //  Player, cameras, post-processing
    // =====================================================================
    static void BuildPlayer(GameDirector dir)
    {
        var p = new GameObject("Player") { tag = "Player", layer = 2 }; // Ignore Raycast, so aiming never hits yourself
        p.transform.position = new Vector3(4.5f, 0.05f, -5);
        var cc = p.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.28f; cc.center = Vector3.up * 0.9f; cc.stepOffset = 0.25f;

        var cam = Cam("Camera", p.transform, 66);
        cam.gameObject.tag = "MainCamera";
        cam.gameObject.AddComponent<AudioListener>();
        cam.transform.localPosition = Vector3.up * 1.65f;

        var t = new GameObject("Torch").AddComponent<Light>();
        t.transform.SetParent(cam.transform, false);
        t.transform.localPosition = new Vector3(0.18f, -0.16f, 0.1f);
        t.transform.localRotation = Quaternion.Euler(-1.5f, -1.5f, 0);
        t.type = LightType.Spot;
        t.color = new Color(1f, 0.93f, 0.8f);
        t.intensity = 34;
        t.range = 22;
        t.spotAngle = 70;
        t.innerSpotAngle = 16;
        t.shadows = LightShadows.Soft;
        t.shadowStrength = 1f;

        var pc = p.AddComponent<PlayerController>();
        pc.cam = cam;
        pc.torch = t;
        pc.carry = p.AddComponent<Carry>();
        pc.carry.catalog = dir.catalog = shop.Catalog;
        var basket = BasketModel(cam.transform, new Vector3(0.3f, -0.44f, 0.6f), Solid("BasketRed", new Color(0.62f, 0.06f, 0.05f), 0.5f, 0f), 0.85f, 0);
        foreach (var r in basket.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        pc.carry.basket = basket;
        dir.player = pc;
    }

    static Camera Cam(string name, Transform parent, float fov)
    {
        var c = new GameObject(name).AddComponent<Camera>();
        if (parent != null) c.transform.SetParent(parent, false);
        c.fieldOfView = fov;
        c.nearClipPlane = 0.04f;
        c.farClipPlane = 60;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.009f, 0.008f, 0.008f);
        var d = c.gameObject.AddComponent<UniversalAdditionalCameraData>();
        d.renderPostProcessing = true;
        return c;
    }

    static RenderTexture Screen(string name, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24) { name = name };
        return (RenderTexture)Save(rt, ArtDir + "/" + name + ".renderTexture");
    }

    static Material ScreenMat(string name, RenderTexture rt)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetTexture("_BaseMap", rt);
        return (Material)Save(m, ArtDir + "/" + name + ".mat");
    }

    static void BuildCctvAndCar(GameDirector dir)
    {
        // ---- Security monitor ----
        var rt = Screen("CctvFeed", 512, 384);
        var cam = Cam("CCTV camera", null, 75);
        cam.transform.position = new Vector3(14.2f, 3.05f, 13.4f);
        cam.transform.LookAt(new Vector3(14.2f, 0.7f, 9));
        cam.targetTexture = rt;
        var ir = Lamp(cam.transform, "Infra-red", new Vector3(0, 0.3f, 2f), new Color(0.5f, 1f, 0.6f), 5f, 9);
        ir.transform.SetParent(dir.showAfterReveal.transform, true);
        dir.cctvCamera = cam;

        var mon = Box("Monitor", new Vector3(8.5f, 1.2f, 21.5f), new Vector3(1.2f, 0.88f, 0.4f), rubber, dir.showAfterReveal.transform);
        var face = Prim(PrimitiveType.Quad, "Monitor screen", new Vector3(8.5f, 1.2f, 21.294f), new Vector3(1.04f, 0.74f, 1), ScreenMat("CctvScreen", rt), dir.showAfterReveal.transform, false);
        face.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        Tag(mon, "monitor", "Watch the tape");
        dir.tapeScreen = face.GetComponent<Renderer>();
        dir.tapeGlow = Lamp(dir.showAfterReveal.transform, "Monitor glow", new Vector3(8.5f, 1.2f, 20.7f), new Color(0.5f, 0.9f, 0.7f), 0.6f, 3.5f);

        var ghost = Person("Figure on camera", null, out var head);
        ghost.transform.SetPositionAndRotation(new Vector3(14.2f, 0, 10.2f), Quaternion.identity);
        head.localRotation = Quaternion.Euler(-32, 0, 14);
        ghost.SetActive(false);
        dir.cctvApparition = ghost.transform;

        // ---- Ending car, far away from the store. Forward is +Z. ----
        var car = new GameObject("Ending car").transform;
        Box("Dashboard", new Vector3(0.35f, 0.72f, 0.95f), new Vector3(1.7f, 0.3f, 0.45f), rubber, car, false);
        Box("Wheel hub", new Vector3(0, 0.83f, 0.62f), new Vector3(0.3f, 0.06f, 0.04f), darkMetal, car, false);
        for (int i = 0; i < 20; i++)
        {
            float a = i / 20f * Mathf.PI * 2, b = (i + 1) / 20f * Mathf.PI * 2;
            Limb(car, new Vector3(Mathf.Cos(a) * 0.19f, 0.83f + Mathf.Sin(a) * 0.18f, 0.6f), new Vector3(Mathf.Cos(b) * 0.19f, 0.83f + Mathf.Sin(b) * 0.18f, 0.6f), 0.03f, rubber);
        }
        Box("Roof", new Vector3(0.35f, 1.48f, -0.4f), new Vector3(1.7f, 0.05f, 2.4f), darkMetal, car, false);
        Box("Pillar L", new Vector3(-0.48f, 1.1f, 0.8f), new Vector3(0.07f, 0.8f, 0.07f), darkMetal, car, false);
        Box("Pillar R", new Vector3(1.2f, 1.1f, 0.8f), new Vector3(0.07f, 0.8f, 0.07f), darkMetal, car, false);
        Box("Back seat", new Vector3(0.35f, 0.65f, -1.45f), new Vector3(1.5f, 0.8f, 0.2f), trousers, car, false);
        Box("Back wall", new Vector3(0.35f, 1f, -1.75f), new Vector3(1.7f, 1.2f, 0.05f), rubber, car, false);
        Box("Road", new Vector3(0, -0.1f, 20), new Vector3(9, 0.1f, 46), Tiled(asphalt, 3, 14), car, false);
        for (int i = 0; i < 8; i++) Box("Line", new Vector3(1.8f, -0.04f, 4 + i * 5), new Vector3(0.12f, 0.02f, 2), white, car, false);
        var beam = new GameObject("Headlights").AddComponent<Light>();
        beam.transform.SetParent(car, false);
        beam.transform.localPosition = new Vector3(0.35f, 0.6f, 2);
        beam.transform.localRotation = Quaternion.Euler(7, 0, 0);
        beam.type = LightType.Spot; beam.spotAngle = 70; beam.range = 26; beam.intensity = 450; beam.color = new Color(1, 0.94f, 0.8f);
        Lamp(car, "Dash glow", new Vector3(0, 0.95f, 0.45f), new Color(0.3f, 0.9f, 0.6f), 0.12f, 1.6f);

        var mrt = Screen("MirrorFeed", 768, 256);
        var mcam = Cam("Mirror camera", car, 19);
        mcam.transform.localPosition = new Vector3(0.36f, 1.28f, 0.55f);
        mcam.transform.localRotation = Quaternion.Euler(5, 180, 0);
        mcam.aspect = 3f;
        mcam.targetTexture = mrt;
        Box("Mirror frame", new Vector3(0.36f, 1.32f, 0.79f), new Vector3(0.6f, 0.215f, 0.03f), rubber, car, false);
        var glassQ = Prim(PrimitiveType.Quad, "Mirror glass", new Vector3(0.36f, 1.32f, 0.772f), new Vector3(-0.56f, 0.187f, 1), ScreenMat("MirrorScreen", mrt), car, false);
        var mm = glassQ.GetComponent<Renderer>().sharedMaterial;
        mm.SetFloat("_Cull", 0); // the quad is flipped, like a real mirror
        dir.mirrorCamera = mcam;

        var ccam = Cam("Car camera", car, 52);
        ccam.transform.localPosition = new Vector3(0, 1.16f, 0.0f);
        ccam.transform.localRotation = Quaternion.Euler(0, 13, 0);
        dir.carCamera = ccam;

        var rider = Person("Passenger", car, out var rh);
        rider.transform.localPosition = new Vector3(0.36f, -0.45f, -1.15f);
        rh.localRotation = Quaternion.Euler(4, 0, 22);
        dir.carPassenger = rider;
        dir.carLight = Lamp(car, "Cabin light", new Vector3(0.36f, 1.38f, -0.65f), new Color(1, 0.75f, 0.5f), 1.1f, 2.5f);
        car.position = new Vector3(200, 0, 0);
    }

    static Volume BuildVolume()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile = (VolumeProfile)Save(profile, ArtDir + "/StoreLook.asset");
        T Add<T>() where T : VolumeComponent { var c = profile.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, profile); return c; }
        var tone = Add<Tonemapping>(); tone.mode.value = TonemappingMode.ACES;
        var bloom = Add<Bloom>(); bloom.SetAllOverridesTo(false);
        bloom.intensity.Override(0.5f); bloom.threshold.Override(1.1f);
        var vig = Add<Vignette>(); vig.SetAllOverridesTo(false);
        vig.intensity.Override(0.32f); vig.smoothness.Override(0.5f);
        var grain = Add<FilmGrain>(); grain.SetAllOverridesTo(false);
        grain.type.Override(FilmGrainLookup.Medium3); grain.intensity.Override(0.3f); grain.response.Override(0.6f);
        var ca = Add<ChromaticAberration>(); ca.intensity.value = 0.12f;
        var col = Add<ColorAdjustments>(); col.SetAllOverridesTo(false);
        col.saturation.Override(-6f); col.contrast.Override(8f); col.postExposure.Override(0.25f);
        EditorUtility.SetDirty(profile);
        var v = new GameObject("Post-processing").AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = profile;
        return v;
    }

    // =====================================================================
    //  Materials and textures
    // =====================================================================
    static void MakeMaterials()
    {
        float N(int x, int y, float s, float o = 0) => Mathf.PerlinNoise(x * s + o, y * s + o);
        Color G(float v) => new Color(v, v, v, 1);

        var floorT = Tex("Floor", 512, (x, y) =>
        {
            bool grout = x % 256 < 2 || y % 256 < 2;
            float v = 0.74f + 0.035f * (((x / 256) + (y / 256)) % 2) - 0.09f * Mathf.Pow(N(x, y, 0.011f, 40), 2) + R(-0.015f, 0.015f);
            return grout ? G(0.42f) : new Color(v, v * 0.985f, v * 0.94f, 0.86f - 0.25f * N(x, y, 0.016f, 9));
        });
        var wallT = Tex("Wall", 512, (x, y) =>
        {
            float t = y / 512f, grime = 0.05f * N(x, y, 0.01f, 7) + R(-0.008f, 0.008f) + (t < 0.06f ? (0.06f - t) * 2.2f : 0);
            var c = t < 0.3f ? new Color(0.1f, 0.31f, 0.28f) : t < 0.325f ? new Color(0.72f, 0.55f, 0.2f) : new Color(0.82f, 0.8f, 0.72f);
            return new Color(c.r - grime, c.g - grime, c.b - grime, t < 0.325f ? 0.55f : 0.28f);
        });
        var ceilT = Tex("Ceiling", 256, (x, y) =>
        {
            bool bar = x < 5 || y < 5;
            float damp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.8f, N(x, y, 0.012f, 3))) * 0.04f;
            float v = bar ? 0.5f : 0.66f - (rng.NextDouble() < 0.04 ? 0.22f : 0) - damp;
            return new Color(v, v - damp * 0.15f, v - damp * 0.4f, 0.1f);
        });
        var metalT = Tex("Metal", 256, (x, y) =>
        {
            float rust = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.85f, N(x, y, 0.03f, 21)));
            float v = 0.6f + 0.1f * N(x, y * 12, 0.04f) + R(-0.02f, 0.02f);
            return Color.Lerp(new Color(v, v, v * 1.02f, 0.6f), new Color(0.28f, 0.15f, 0.08f, 0.15f), rust * 0.1f);
        });
        var woodT = Tex("Wood", 512, (x, y) =>
        {
            // Horizontal boards with fine, straight grain.
            int board = y / 128;
            float grain = Mathf.PerlinNoise(x * 0.006f + board * 17f, y * 0.16f) * 0.6f + Mathf.PerlinNoise(x * 0.02f + board * 5f, y * 0.5f) * 0.4f;
            float v = (0.82f + 0.36f * grain) * (0.92f + 0.05f * (board * 7 % 3)) * (y % 128 < 2 ? 0.45f : 1f);
            return new Color(0.4f * v, 0.28f * v, 0.18f * v, 0.45f);
        });
        var asphaltT = Tex("Asphalt", 256, (x, y) => { float v = 0.1f + R(0, 0.09f); return new Color(v, v, v * 1.05f, 0.35f + 0.5f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.7f, N(x, y, 0.02f, 5)))); });
        var fleshT = Tex("Flesh", 256, (x, y) =>
        {
            float n = N(x, y, 0.06f), vein = Mathf.Pow(1 - Mathf.Abs(N(x, y, 0.035f, 11) * 2 - 1), 9);
            return new Color(0.64f - 0.15f * n - 0.2f * vein, 0.6f - 0.2f * n - 0.28f * vein, 0.55f - 0.18f * n - 0.16f * vein, 0.55f);
        });
        var goreT = Tex("Gore", 256, (x, y) => { float n = N(x, y, 0.07f) * N(x, y, 0.19f, 4); return new Color(0.16f + 0.5f * n, 0.012f + 0.06f * n, 0.012f + 0.04f * n, 0.92f); });
        var clothT = Tex("Cloth", 256, (x, y) =>
        {
            float weave = ((x + y) % 4 < 2 ? 0.03f : 0) + 0.08f * N(x, y, 0.03f);
            float dirt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.75f, N(x, y, 0.025f, 33)));
            return Color.Lerp(new Color(0.11f + weave, 0.32f + weave, 0.3f + weave, 0.15f), new Color(0.14f, 0.06f, 0.05f, 0.4f), dirt * 0.3f);
        });
        var paperT = Tex("Paper", 256, (x, y) =>
        {
            float v = 0.78f - 0.16f * N(x, y, 0.02f);
            bool text = y % 14 < 4 && x > 24 && x < 60 + (y / 14 * 73) % 170 && y > 30 && y < 226;
            return text ? new Color(0.25f, 0.2f, 0.18f, 0.1f) : new Color(v, v * 0.95f, v * 0.82f, 0.1f);
        });
        var bloodT = BloodTex("Blood", false);
        var bloodWT = BloodTex("BloodWall", true);

        Directory.CreateDirectory(ArtDir + "/Print");
        floor = Mat("Floor", Color.white, floorT, 0, 0.95f);
        wall = Mat("Wall", Color.white, wallT, 0, 1);
        Relief(floor, "Floor", 512, 0.02f, (x, y) => (x % 256 < 3 || y % 256 < 3 ? 0.2f : 0.8f) + 0.04f * N(x, y, 0.05f));
        Relief(wall, "Wall", 512, 0.008f, (x, y) => 0.5f + 0.1f * N(x, y, 0.3f) + (y > 154 && y < 167 ? 0.3f : 0));
        ceiling = Mat("Ceiling", Color.white, ceilT, 0, 1);
        metal = Mat("Metal", new Color(0.75f, 0.77f, 0.78f), metalT, 0.25f, 0.8f);
        darkMetal = Mat("DarkMetal", new Color(0.2f, 0.21f, 0.23f), metalT, 0.4f, 0.9f);
        shelf = Mat("Shelf", new Color(0.72f, 0.72f, 0.68f), metalT, 0.1f, 0.6f);
        wood = Mat("Wood", Color.white, woodT, 0, 1);
        asphalt = Mat("Asphalt", Color.white, asphaltT, 0, 1);
        skin = Mat("Skin", new Color(0.78f, 0.6f, 0.5f), null, 0, 0.38f);
        deadSkin = Mat("DeadSkin", new Color(0.62f, 0.64f, 0.56f), fleshT, 0, 1);
        gore = Mat("Gore", Color.white, goreT, 0, 1);
        rags = Mat("Rags", new Color(0.42f, 0.3f, 0.28f), clothT, 0, 1);
        shirt = Mat("Uniform", Color.white, clothT, 0, 1);
        trousers = Mat("Trousers", new Color(0.12f, 0.12f, 0.15f), null, 0, 0.2f);
        hair = Mat("Hair", new Color(0.035f, 0.025f, 0.02f), null, 0, 0.55f);
        paper = Mat("Paper", Color.white, paperT, 0, 1);
        white = Mat("White", new Color(0.82f, 0.83f, 0.82f), null, 0, 0.5f);
        rubber = Mat("Black", new Color(0.02f, 0.02f, 0.022f), null, 0, 0.45f);
        red = Mat("Red", new Color(0.45f, 0.05f, 0.04f), null, 0, 0.5f);
        yellow = Mat("Yellow", new Color(0.8f, 0.58f, 0.08f), null, 0.2f, 0.6f);
        frost = Mat("Frost", new Color(0.62f, 0.72f, 0.78f), metalT, 0.1f, 1);
        facade = Mat("Facade", new Color(0.12f, 0.2f, 0.19f), null, 0, 0.3f);
        tooth = Mat("Tooth", new Color(0.72f, 0.64f, 0.46f), null, 0, 0.7f);
        eye = Glow("Eye", new Color(0.9f, 0.95f, 0.85f), 2.5f);
        tubeOn = Glow("TubeOn", new Color(0.88f, 0.98f, 0.95f), 3f);
        tubeOff = Mat("TubeOff", new Color(0.35f, 0.36f, 0.36f), null, 0, 0.6f);
        ledRed = Glow("LedRed", new Color(1, 0.05f, 0.03f), 5f);
        bloodMat = Cutout("Blood", bloodT);
        bloodWall = Cutout("BloodWall", bloodWT);

        glass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        glass.SetColor("_BaseColor", new Color(0.5f, 0.62f, 0.62f, 0.1f));
        glass.SetFloat("_Smoothness", 0.95f);
        glass.SetFloat("_Surface", 1);
        glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_ZWrite", 0);
        glass.SetOverrideTag("RenderType", "Transparent");
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.renderQueue = (int)RenderQueue.Transparent;
        glass = (Material)Save(glass, ArtDir + "/Glass.mat");
    }

    static Material Mat(string name, Color c, Texture2D t, float metallic, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (t != null)
        {
            m.SetTexture("_BaseMap", t);
            m.SetFloat("_SmoothnessTextureChannel", 1); // gloss lives in the texture's alpha
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }
        return (Material)Save(m, ArtDir + "/" + name + ".mat");
    }

    static Material Glow(string name, Color c, float power)
    {
        var m = Mat(name, c, null, 0, 0.5f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * power);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Cutout(string name, Texture2D t)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", t);
        m.SetFloat("_Smoothness", 0.93f);
        m.SetFloat("_AlphaClip", 1);
        m.SetFloat("_Cutoff", 0.5f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        return (Material)Save(m, ArtDir + "/" + name + ".mat");
    }

    static Material Tiled(Material m, float x, float y)
    {
        var c = new Material(m);
        c.SetTextureScale("_BaseMap", new Vector2(x, y));
        return (Material)Save(c, ArtDir + "/" + m.name + "_" + x.ToString("0.0") + "x" + y.ToString("0.0") + ".mat");
    }

    static Texture2D BloodTex(string name, bool drips)
    {
        const int n = 512;
        var field = new float[n, n];
        for (int d = 0; d < 90; d++)
        {
            float ang = R(0, Mathf.PI * 2), far = Mathf.Pow(R(0, 1), 1.6f) * 0.42f;
            float rad = Mathf.Lerp(62, 5, Mathf.Clamp01(far / 0.36f)) * R(0.5f, 1.1f);
            float cx = n / 2 + Mathf.Cos(ang) * far * n, cy = n * (drips ? 0.62f : 0.5f) + Mathf.Sin(ang) * far * n * (drips ? 0.7f : 1);
            float drip = drips && rng.NextDouble() < 0.45 ? R(30, 210) : 0;
            for (int y = (int)Mathf.Max(0, cy - rad - drip); y < Mathf.Min(n, cy + rad); y++)
                for (int x = (int)Mathf.Max(0, cx - rad); x < Mathf.Min(n, cx + rad); x++)
                {
                    float a = 1 - new Vector2(x - cx, y - cy).magnitude / rad;
                    if (y < cy && y > cy - drip) a = Mathf.Max(a, 1 - Mathf.Abs(x - cx) / Mathf.Max(3.5f, rad * 0.16f));
                    if (a > 0) field[x, y] += a;
                }
        }
        return Tex(name, n, (x, y) =>
        {
            float f = field[x, y] + 0.16f * (Mathf.PerlinNoise(x * 0.05f, y * 0.05f) - 0.5f);
            float thick = Mathf.Clamp01(f);
            return new Color(0.36f - 0.22f * thick, 0.008f, 0.008f, Mathf.Clamp01(0.5f + (f - 0.28f) * 5f));
        });
    }

    static Texture2D Tex(string name, int size, Func<int, int, Color> f)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, f(x, y));
        string path = ArtDir + "/" + name + ".png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.anisoLevel = 8;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Creates or overwrites an asset, keeping its GUID so scene links survive a rebuild.</summary>
    static UnityEngine.Object Save(UnityEngine.Object o, string path)
    {
        var old = AssetDatabase.LoadMainAssetAtPath(path);
        if (old != null && old.GetType() == o.GetType() && !(o is VolumeProfile) && !(o is NavMeshData) && !(o is RenderTexture))
        {
            EditorUtility.CopySerialized(o, old);
            old.name = Path.GetFileNameWithoutExtension(path);
            return old;
        }
        if (old != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(o, path);
        return o;
    }

    // =====================================================================
    //  Shape helpers
    // =====================================================================
    static float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static Transform Pivot(Transform parent, string name, Vector3 at)
    {
        var t = Group(name, parent);
        t.localPosition = at;
        return t;
    }

    static GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m, Transform parent, bool solid)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (!solid) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static GameObject Box(string n, Vector3 p, Vector3 s, Material m, Transform t, bool solid = true)
    {
        var go = Prim(PrimitiveType.Cube, n, p, s, m, t, solid);
        if (m == wall || m == wood) WorldUV(go, m == wall);
        return go;
    }

    /// <summary>Lays the texture out in real metres, so paint bands line up and wood grain is never stretched.</summary>
    static void WorldUV(GameObject go, bool isWall)
    {
        var filter = go.GetComponent<MeshFilter>();
        var m = UnityEngine.Object.Instantiate(filter.sharedMesh);
        m.name = go.name;
        var v = m.vertices; var n = m.normals; var uv = new Vector2[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var p = Vector3.Scale(v[i], go.transform.localScale);
            float a = Mathf.Abs(n[i].x) > 0.5f ? p.z : p.x, b = Mathf.Abs(n[i].y) > 0.5f ? p.z : p.y;
            uv[i] = isWall ? new Vector2(a / 2.4f, Mathf.Clamp((go.transform.localPosition.y + p.y) / H, 0.004f, 0.996f)) : new Vector2(a / 1.6f, b / 0.8f);
        }
        m.uv = uv;
        m.RecalculateTangents();
        meshes.Add(m);
        filter.sharedMesh = m;
    }
    static GameObject Cyl(string n, Vector3 p, Vector3 s, Material m, Transform t, bool solid = true) { return Prim(PrimitiveType.Cylinder, n, p, s, m, t, solid); }
    static GameObject Cap(string n, Vector3 p, Vector3 s, Material m, Transform t, bool solid = true) { return Prim(PrimitiveType.Capsule, n, p, s, m, t, solid); }
    static GameObject Sph(string n, Vector3 p, Vector3 s, Material m, Transform t) { return Prim(PrimitiveType.Sphere, n, p, s, m, t, false); }

    static void Limb(Transform parent, Vector3 a, Vector3 b, float thick, Material m)
    {
        var c = Cap("Limb", (a + b) / 2, new Vector3(thick, (b - a).magnitude / 2 + thick * 0.25f, thick), m, parent, false);
        c.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
    }

    static GameObject Solid(string name, Vector3 pos, Vector3 size, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    static void SaveMeshes()
    {
        string path = ArtDir + "/Products.asset";
        AssetDatabase.DeleteAsset(path);
        EditorUtility.SetDirty(shop.Catalog);
        for (int i = 0; i < meshes.Count; i++)
            if (i == 0) AssetDatabase.CreateAsset(meshes[0], path);
            else AssetDatabase.AddObjectToAsset(meshes[i], path);
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Runs the story: shopping, blackout, clues, scares, deaths and the ending.</summary>
public class GameDirector : MonoBehaviour
{
    public enum Phase { Title, Shopping, Blackout, Hunt, FinalChase, Ended }
    public static GameDirector I { get; private set; }

    public const string StaffCode = "0317";   // the time on the receipt, and the number of the delivery order
    /// <summary>New every night: one digit each on the hanging tag, the shelf, the wall and the repair tag, in that order.</summary>
    string ColdCode;
    public const int MaxLives = 3;
    public const string ShutterCode = "1411"; // 14 November, the date that keeps coming back

    [Header("Cast")]
    public PlayerController player;
    public Monster monster;
    public GameObject cashier;
    public Transform cashierHead;
    public ProductCatalog catalog;
    public ReflectionProbe probe;
    public UnityEngine.Rendering.Volume look;

    [Header("Store")]
    public Transform shutter;
    public Collider shutterCollider;
    public float shutterOpenY = 4.35f;
    public float shutterClosedY = 1.4f;
    public Light[] mainLights;
    public Renderer[] tubes;
    public Material tubeOn, tubeOff;
    public Light[] emergencyLights;
    public GameObject showInDark, showAfterReveal, showAfterPower;
    public Interactable torchItem;
    public ReceiptPaper receiptPaper;
    public GameObject[] powered;
    public Door coldDoor, officeDoor;
    public Transform radioPoint, coldDoorOutside;
    public Renderer tapeScreen;
    public Light tapeGlow;
    public GameObject handPrint;
    public GameObject[] spareBodies;
    [Tooltip("Where the cold room digits are written: hanging tag, shelf, wall, repair tag.")] public Renderer[] coldDigits;
    public Transform repairMan, coldCard, coldHang, coldShelf, coldWall;

    [Header("CCTV and ending")]
    public Camera cctvCamera;
    public Transform cctvApparition;
    public Camera carCamera, mirrorCamera;
    public GameObject carPassenger;
    public Light carLight;

    public Phase Now { get; private set; } = Phase.Title;
    public bool HasKey { get; private set; }
    public bool HasFuse { get; private set; }
    public bool PowerOn { get; private set; }
    public int Deaths { get; private set; }
    public int Lives => Mathf.Max(0, MaxLives - Deaths);

    readonly HashSet<string> done = new HashSet<string>();
    Dictionary<string, Interactable> byId;
    int itemsLeft = 3;
    GameObject basketPile;
    bool dying;
    AudioSource hum, radio, heart, drone;
    Vector3 checkpoint;
    float checkpointYaw;

    void Awake()
    {
        I = this;
        QualitySettings.vSyncCount = 1; // no need to run hotter than the screen can show
        Time.timeScale = 1f;
        AudioListener.pause = false;
        showInDark.SetActive(false);
        showAfterReveal.SetActive(false);
        showAfterPower.SetActive(false);
        SetShutter(shutterOpenY);
        foreach (var l in emergencyLights) l.enabled = false;
        handPrint.SetActive(false);
        ColdCode = "";
        for (int n = 0; n < coldDigits.Length; n++)
        {
            int digit = Random.Range(0, 10);
            ColdCode += digit;
            coldDigits[n].material.SetTexture("_BaseMap", Resources.Load<Texture2D>("Digits/" + digit));
        }
        foreach (var b in spareBodies) b.SetActive(false);
        cctvCamera.enabled = carCamera.enabled = mirrorCamera.enabled = false;
        carPassenger.SetActive(false);
        carLight.enabled = false;
        // The stack of baskets by the door can be picked from.
        basketPile = GameObject.Find("Basket pile");
        if (basketPile != null)
        {
            var take = basketPile.AddComponent<Interactable>();
            take.id = "basket";
            take.prompt = "Take a basket";
        }
        byId = new Dictionary<string, Interactable>();
        foreach (var i in FindObjectsByType<Interactable>(FindObjectsInactive.Include)) byId[i.id] = i;
        var lockers = System.Array.FindAll(FindObjectsByType<Interactable>(FindObjectsInactive.Include), i => i.id == "hide");
        scareLocker = lockers[Random.Range(0, lockers.Length)];
        // A private copy, so changing brightness never edits the saved asset.
        look.profile.TryGet(out exposure);
        baseExposure = exposure.postExposure.value;
        SetMainPower(true);
    }

    UnityEngine.Rendering.Universal.ColorAdjustments exposure;
    float baseExposure;

    public void ApplySettings()
    {
        if (exposure != null) exposure.postExposure.Override(baseExposure + Mathf.Lerp(-1f, 1.6f, GameMenu.Bright));
    }

    IEnumerator Start()
    {
        PlaceColdClues();
        player.Frozen = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        hum = Sfx.Loop("hum", transform, 0.12f, false);
        radio = Sfx.Loop("radio", radioPoint, 0.3f, true, 22f);
        heart = Sfx.Loop("heart", transform, 0f, false);
        drone = Sfx.Loop("drone", transform, 0f, false);

        player.carry.ShowBasket(false);
        ApplySettings();
        probe.RenderProbe();
        HUD.I.Fade(0f, 1.5f);
        player.Teleport(new Vector3(3.2f, 0, -6.2f), 14f);
        GameMenu.I.OpenTitle(Begin);
        yield break;
    }

    public void Begin()
    {
        if (Now != Phase.Title) return;
        Now = Phase.Shopping;
        HUD.I.Centre("");
        HUD.I.Fade(1f, 0f);
        HUD.I.Fade(0f, 2.5f);
        player.Teleport(new Vector3(4.5f, 0, -5f), 0f);
        player.Frozen = false;
        HUD.I.Say("14 November 2026, 11:52 p.m. They close at midnight. Three things, then home.", 6f);
        Objective("Take a basket.\n<size=26>They are just inside the door, on the left</size>", "basket");
    }

    void TakeBasket()
    {
        done.Add("basket");
        // The top one leaves the stack.
        Transform top = null;
        foreach (Transform b in basketPile.transform.parent)
            if (b.name == "Basket" && (top == null || b.position.y > top.position.y)) top = b;
        if (top != null) top.gameObject.SetActive(false);
        player.carry.ShowBasket(true);
        Sfx.Flat("pickup", 0.7f);
        ShowShoppingList();
        StartCoroutine(After(6f, () => { if (Now == Phase.Shopping) Announce("pa_welcome", "Good evening, shoppers. Corner Mart will be closing in eight minutes. Please take your items to the checkout.", 9f); }));
    }

    /// <summary>The store speakers: a chime, a voice, and the music turned down under it.</summary>
    void Announce(string clip, string words, float seconds)
    {
        Sfx.Flat(clip, 0.75f);
        HUD.I.Say("<i>Store speakers: \"" + words + "\"</i>", seconds);
        StartCoroutine(Duck(seconds));
    }

    IEnumerator Duck(float seconds)
    {
        radio.volume = 0.06f;
        yield return new WaitForSeconds(seconds);
        radio.volume = 0.3f;
    }

    void Update()
    {
        if (Now != Phase.Hunt && Now != Phase.FinalChase) return;
        float d = Vector3.Distance(player.transform.position, monster.transform.position);
        bool chased = monster.Now == Monster.State.Chase;
        float fear = chased ? 1f : monster.Now == Monster.State.Dormant ? 0.15f : Mathf.InverseLerp(13f, 3f, d);
        heart.volume = Mathf.MoveTowards(heart.volume, fear * 0.8f, Time.deltaTime);
        heart.pitch = Mathf.Lerp(1f, 1.9f, fear) + (chased ? 0.5f * monster.Closeness : 0f);

        // The live feed only renders while the player is close enough to look at it.
        if (!taping) cctvCamera.enabled = done.Contains("key") && player.transform.position.z > 13f;

        if (Now == Phase.FinalChase && player.transform.position.z < -1.4f) StartCoroutine(Ending());
    }

    public bool ShopFloor(Vector3 p) { return p.z > 0f && p.z < 16f; }

    // =====================================================================
    //  Interaction
    // =====================================================================
    public string PromptFor(Interactable i)
    {
        bool dark = Now == Phase.Hunt || Now == Phase.FinalChase;
        switch (i.id)
        {
            case "goal_milk": case "goal_bread": case "goal_battery": case "goal_exit": return null;
            case "battery":
                return !dark ? null : player.Batteries >= PlayerController.MaxBatteries ? "You can't carry more batteries" : "E   " + i.prompt;
            case "basket": return Now == Phase.Shopping && !done.Contains("basket") ? "E   " + i.prompt : null;
            case "stock":
                if (!i.Stock.HasAim) return null;
                if (dark && player.HasTorch)
                {
                    if (i.Stock.Aimed.id == "battery") return player.Batteries >= PlayerController.MaxBatteries ? "You can't carry more batteries" : "E   Take batteries";
                    return player.carry.PocketsFull ? "Your pockets are full.  Throw something first" : "E   Take " + i.Stock.Aimed.label;
                }
                if (Now != Phase.Shopping) return null;
                if (!done.Contains("basket")) return "Take a basket first.  They are by the door";
                if (player.carry.Full) return "Your basket is full";
                var item = i.Stock.Aimed;
                return "E   " + item.label + "   <color=#e8b45a>$" + item.price.ToString("0.00") + "</color>";
            case "checkout":
                if (Now != Phase.Shopping) return null;
                return itemsLeft > 0 ? "Finish your shopping first" : "E   " + i.prompt;
            case "door_staff":
                return i.door.IsOpen ? null : dark ? "E   Use keypad" : "Staff only";
            case "door_cctv":
                return i.door.IsOpen ? null : dark && HasKey ? "E   Unlock" : "Locked.  SECURITY";
            case "door_cold":
                return i.door.IsOpen ? null : trapped ? "It won't open.  There is a keypad beside it" : "Locked.  COLD ROOM, released from Security";
            case "coldpad":
                return trapped ? "E   " + i.prompt : null;
            case "coldcard": case "coldtag": case "num_hang": case "num_shelf": case "num_wall":
                return trapped && !done.Contains(i.id) ? "E   " + i.prompt : null;
            case "door_office":
                return i.door.IsOpen ? null : PowerOn ? "E   Open the manager's office" : "Magnetic lock. No power.";
            case "fusebox":
                if (!dark || PowerOn) return null;
                return HasFuse ? "E   Fit the fuse" : "A fuse is missing";
            case "shutterpad":
                if (Now == Phase.FinalChase || Now == Phase.Title) return null;
                if (!dark) return Now == Phase.Blackout ? "Dead. No power." : null;
                return PowerOn ? "E   Enter the shutter code" : "Shutter control. No power.";
            case "receipt":
                return done.Contains("receipt") || !done.Contains("printed") ? null : "E   " + i.prompt;
            case "can":
                return "E   Put it back on the shelf";
            case "hide":
                return dark ? "E   Hide" : null;
            default:
                return done.Contains(i.id) ? null : "E   " + i.prompt;
        }
    }

    public void Use(Interactable i)
    {
        string p = PromptFor(i);
        if (p == null) return;
        if (!p.StartsWith("E ")) { Sfx.Flat("click", 0.4f, 0.7f); return; }

        switch (i.id)
        {
            case "basket": TakeBasket(); break;
            case "stock": TakeProduct(i.Stock); break;
            case "checkout":
                i.gameObject.SetActive(false); // otherwise its trigger would cover the receipt later
                StartCoroutine(Checkout());
                break;
            case "torch": StartCoroutine(TakeTorch(i)); break;
            case "receipt":
                Once(i, false);
                HUD.I.ShowNote("CORNER MART",
                    "    THANK YOU FOR STAYING\n\n      <b>14 NOVEMBER 1989</b>\n\n" +
                    "MILK ............... 03:17\nBREAD .............. 03:17\nBATTERIES .......... 03:17\n" +
                    "YOU ................ 03:17\n\nTOTAL .............. 03:17\n\n\nScratched below,\nwith a fingernail:\n\n" +
                    "<b>WHY DOES IT ALWAYS\nSTOP THERE</b>",
                    true, () => StartCoroutine(BehindTheTill()), "receipt");
                break;
            case "order":
                Once(i, false);
                HUD.I.ShowNote("Delivery order, 1989", "", true, () =>
                {
                    HUD.I.Say("1989. Thirty-seven years ago... and the ink is still wet. I've seen one of these numbers already.", 6.5f);
                    Sfx.At("g_stay", player.Eye - player.cam.transform.forward * 0.8f, 1f);
                    AfterCounter();
                }, "order");
                break;
            case "can": StartCoroutine(PutBack(i)); break;
            case "door_staff":
                HUD.I.Keypad("STAFF ROOM", StaffCode, () =>
                {
                    i.door.Set(true);
                    Checkpoint();
                    Objective("Search the staff room for a key", "key");
                });
                break;
            case "poster":
                Once(i, false);
                HUD.I.ShowNote("DENISE PRUITT, 24",
                    "Night cashier, Corner Mart\n\nLast seen at work on <b>14 November 1989</b>.\nShe did not clock out.\n\n" +
                    "The photograph is thirty-seven years old.\n" +
                    "It is the woman who was about to serve you.", true, null, "poster");
                break;
            case "key":
                Once(i, true);
                HasKey = true;
                Sfx.Flat("pickup");
                HUD.I.Say("A key. The tag says SECURITY.");
                Objective("Unlock the security room", "door_cctv");
                Checkpoint();
                StartCoroutine(After(2.5f, () => { Sfx.Flat("g_mine", 1f); HUD.I.Say("<i>that is mine</i>", 2.5f); }));
                break;
            case "door_cctv":
                i.door.Set(true);
                Checkpoint();
                Objective("Watch the security tape", "monitor");
                break;
            case "monitor": WatchTape(i); break;
            case "fuse": StartCoroutine(TakeFuse(i)); break;
            case "coldcard":
                Once(i, false);
                HUD.I.ShowNote("There were four of us",
                    "We each kept one number, so that nobody could leave without the others.\n\n" +
                    "The man on the floor came last.\n\nThe shelf was marked before I got to the wall.\n\nThe one who hangs was here before us all.",
                    true, ColdGoal);
                break;
            case "coldtag":
                Once(i, false);
                HUD.I.ShowNote("REPAIRS", "Tied round his wrist:\n\nmy number is\n\n<size=90><b>" + ColdCode[3] + "</b></size>", true, () =>
                {
                    Sfx.At("breath", i.transform.position, 1f, 0.8f);
                    HUD.I.Say("...Did he just breathe?", 3f);
                    ColdGoal();
                });
                break;
            case "num_hang": ColdNumber(i, "A tag on a string", "It is tied to one of the wrapped ones, where nobody would look.", ColdCode[0]); break;
            case "num_shelf": ColdNumber(i, "Torn cardboard", "Stuck to the shelf.", ColdCode[1]); break;
            case "num_wall": ColdNumber(i, "On the wall", "Written with a finger, by someone whose hand was shaking.", ColdCode[2]); break;
            case "coldpad":
                HUD.I.Keypad("COLD ROOM RELEASE", ColdCode, () => trapped = false);
                break;
            case "fusebox": StartCoroutine(FitFuse()); break;
            case "door_office":
                i.door.Set(true);
                Checkpoint();
                Objective("Search the manager's desk", "confession");
                break;
            case "confession":
                Once(i, false);
                HUD.I.ShowNote("To whoever is still inside",
                    "Denise found out about the money. I only wanted to frighten her.\n\n" +
                    "I put her in the cold room and I turned the key and I went home. She hit that door until 03:17. " +
                    "I know because I listened to the tape.\n\n" +
                    "She still works here. She still tries to close up.\n\n" +
                    "I set the shutter to that night. " +
                    "I thought if I had to type it every evening it would count as being sorry.\n\nIt does not.",
                    true, () =>
                    {
                        Objective("Open the front shutter", "shutterpad");
                        Checkpoint();
                        Sfx.Flat("g_know", 1f);
                        HUD.I.Say("<i>now you know</i>", 3f);
                    });
                break;
            case "shutterpad": HUD.I.Keypad("FRONT SHUTTER", ShutterCode, () => StartCoroutine(FinalChase())); break;
            case "hide": TryHide(i); break;
            case "battery":
                i.gameObject.SetActive(false);
                player.AddBattery();
                Sfx.Flat("pickup");
                break;
        }
    }

    void Once(Interactable i, bool removeObject)
    {
        done.Add(i.id);
        if (removeObject) i.gameObject.SetActive(false);
    }

    /// <summary>Shows a goal, with a marker in the world on the thing it is about.</summary>
    void Objective(string s, string at = null) { HUD.I.Objective(s, at != null && byId.TryGetValue(at, out var i) ? i : null); }
    void Checkpoint() { checkpoint = player.transform.position; checkpointYaw = player.transform.eulerAngles.y; }
    IEnumerator After(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }

    // =====================================================================
    //  Act 1: shopping
    // =====================================================================
    void ShowShoppingList()
    {
        string Line(string id, string label) => done.Contains(id) ? "<color=#8a8478>" + label + "   done</color>" : label;
        string next = !done.Contains("milk") ? "goal_milk" : !done.Contains("bread") ? "goal_bread" : "goal_battery";
        HUD.I.Objective(Line("milk", "Milk  -  fridges, aisle 1") + "\n" + Line("bread", "Bread  -  aisle 4") + "\n" + Line("battery", "Batteries  -  aisle 5") +
                        (player.carry.Count > 0 ? "\n<size=25>Basket  " + player.carry.Count + "/" + Carry.BasketSize + "     $" + player.carry.Total.ToString("0.00") + "</size>" : ""),
                        byId[next], "SHOPPING LIST");
    }

    void TakeProduct(ShelfStock shelf)
    {
        string id = shelf.Aimed.id;
        if (Now != Phase.Shopping)
        {
            // After dark: batteries go to the torch, and everything else in a pocket, to be thrown.
            int taken = shelf.Take();
            Sfx.Flat("pickup", 0.6f);
            if (id == "battery") player.AddBattery();
            else if (player.carry.Pocket(taken) && done.Add("throwhint")) HUD.I.Say("Right click to throw it. It will make a noise where it lands.", 5f);
            return;
        }
        int n = shelf.Take();
        Sfx.Flat("pickup", 0.6f);
        player.carry.AddToBasket(n);
        if (id == "milkg") id = "milk";
        if ((id == "milk" || id == "bread" || id == "battery") && done.Add(id)) ShoppingStep();
        else if (itemsLeft > 0) ShowShoppingList();
    }

    void ShoppingStep()
    {
        itemsLeft--;
        ShowShoppingList();
        if (itemsLeft == 2) StartCoroutine(RadioGlitch());
        else if (itemsLeft == 1)
        {
            DropCan(player.transform.position - player.transform.forward * 3f);
            HUD.I.Say("...Hello?", 2.5f);
        }
        else if (itemsLeft == 0)
        {
            StartCoroutine(FlickerRoom(0.8f));
            StartCoroutine(StareAtPlayer());
            Objective("Pay at the checkout", "checkout");
            HUD.I.Say("That's everything. The cashier hasn't looked up once since I came in.", 5f);
            StartCoroutine(After(5.5f, () => { if (Now == Phase.Shopping) Announce("pa_closing", "Attention, shoppers. The store is now closing. Please make your way to the checkout.", 8f); }));
        }
    }

    /// <summary>If the player is lost in the dark, help more and more.</summary>
    IEnumerator TorchHint(int aisle)
    {
        yield return new WaitForSeconds(25f);
        if (!player.HasTorch) HUD.I.Say("Something is beeping. One of the aisles.", 5f);
        yield return new WaitForSeconds(25f);
        if (!player.HasTorch) HUD.I.Say(aisle < 3 ? "It's coming from one of the first three aisles." : "It's coming from one of the last three aisles.", 5f);
        yield return new WaitForSeconds(40f);
        if (!player.HasTorch) Objective("Find the torch in aisle " + (aisle + 1));
    }

    IEnumerator RadioGlitch()
    {
        yield return new WaitForSeconds(1.5f);
        Sfx.At("static", radioPoint.position, 0.8f);
        for (float t = 0; t < 1.6f; t += Time.deltaTime) { radio.pitch = Mathf.Lerp(1f, 0.45f, t / 1.6f); yield return null; }
        Announce("pa_nobody", "Shoppers, the store is now closing. Nobody is leaving.", 7f);
        yield return new WaitForSeconds(7f);
        radio.pitch = 0.94f;
    }

    IEnumerator StareAtPlayer()
    {
        while (Now == Phase.Shopping)
        {
            var d = player.Eye - cashierHead.position;
            cashierHead.rotation = Quaternion.Slerp(cashierHead.rotation, Quaternion.LookRotation(d), Time.deltaTime * 3f);
            yield return null;
        }
    }

    void DropCan(Vector3 near)
    {
        near.x = Mathf.Clamp(near.x, 1.5f, 22.5f);
        near.z = Mathf.Clamp(near.z, 1.5f, 15f);
        for (int n = 0; n < 3; n++)
            player.carry.Loose(catalog.IndexOf(n == 1 ? "beans" : "soup"), near + new Vector3(Random.Range(-0.3f, 0.3f), 2.1f, Random.Range(-0.3f, 0.3f)));
        StartCoroutine(After(0.6f, () => { Sfx.At("clatter", near, 1f); }));
    }

    // =====================================================================
    //  Act 2: checkout and blackout
    // =====================================================================
    IEnumerator Checkout()
    {
        Now = Phase.Blackout;
        player.Frozen = true;
        Objective("");
        HUD.I.Say("\"Did you find everything you were looking for?\"", 3f);
        Sfx.At("c_find", cashierHead.position, 1f, 1f, 30f);
        yield return StepUpToCounter();

        // Hand the shopping over.
        var basket = player.carry.PutDown(new Vector3(14.25f, 1.03f, 3.5f));
        yield return new WaitForSeconds(1.1f);

        for (int i = 0; i < 3; i++) { Sfx.Flat("beep", 0.5f); yield return new WaitForSeconds(0.3f); }
        radio.Stop();
        hum.Stop();

        yield return ClosingTime();
        Destroy(basket);
        yield return new WaitForSeconds(0.5f);
        HUD.I.Say("<i>We're closed.</i>", 2.5f);
        Sfx.At("g_closed", player.Eye - player.transform.forward * 0.7f, 1f);
        yield return new WaitForSeconds(2.2f);

        // One night light comes on. It is the only light in the store until the torch is found.
        int aisle = HideTorch();
        showInDark.SetActive(true);
        RenderSettings.ambientLight = new Color(0.03f, 0.027f, 0.023f);
        Sfx.Flat("click", 0.6f, 0.6f);
        probe.RenderProbe();
        drone.volume = 0.45f;
        yield return new WaitForSeconds(1f);
        player.Frozen = false;
        HUD.I.Say("Hello? ...I can't see a thing. They must sell torches here.", 5f);
        Objective("Find a torch.\n<size=26>It is somewhere in the aisles. Look for a red blink</size>");
        StartCoroutine(TorchBlink());
        StartCoroutine(TorchHint(aisle));
    }

    static readonly float[] AisleX = { 2.3f, 6.2f, 10.2f, 14.2f, 18.2f, 22.2f };

    /// <summary>Drops the torch on the floor of a random aisle and returns which one, counting from zero.</summary>
    int HideTorch()
    {
        int aisle = Random.Range(0, AisleX.Length);
        torchItem.transform.SetPositionAndRotation(
            new Vector3(AisleX[aisle] + (Random.value < 0.5f ? -0.8f : 0.8f), 0.05f, Random.Range(7.6f, 12.8f)),
            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        return aisle;
    }

    IEnumerator TorchBlink()
    {
        var glow = torchItem.GetComponentInChildren<Light>(true);
        float full = glow.intensity;
        while (!player.HasTorch)
        {
            glow.intensity = full;
            Sfx.At("beep", torchItem.transform.position, 0.12f, 1.7f, 9f);
            yield return new WaitForSeconds(0.35f);
            glow.intensity = 0f;
            yield return new WaitForSeconds(1.15f);
        }
    }

    /// <summary>Brings the player in front of the till, facing the cashier.</summary>
    IEnumerator StepUpToCounter()
    {
        var cam = player.cam.transform;
        Vector3 from = player.transform.position, to = new Vector3(15f, 0f, 4.75f);
        float yaw = player.transform.eulerAngles.y;
        var look = cam.localRotation;
        if (from.z < 3.95f)
        {
            // Behind or beside the counter: cut, rather than slide through it.
            HUD.I.Fade(1f, 0.25f);
            yield return new WaitForSeconds(0.3f);
            player.Teleport(to, 180f);
            HUD.I.Fade(0f, 0.35f);
            yield return new WaitForSeconds(0.35f);
            yield break;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            player.Teleport(Vector3.Lerp(from, to, e), Mathf.LerpAngle(yaw, 180f, e));
            cam.localRotation = Quaternion.Slerp(look, Quaternion.identity, e);
            yield return null;
        }
        player.Teleport(to, 180f);
    }

    /// <summary>Two seconds of flicker: the cashier looks up, is gone, the shutter drops, and the power dies.</summary>
    IEnumerator ClosingTime()
    {
        const float length = 2f;
        var human = cashier.transform;
        human.rotation = Quaternion.LookRotation(new Vector3(player.transform.position.x - human.position.x, 0f, player.transform.position.z - human.position.z));
        Sfx.Flat("static", 0.5f);
        float began = Time.time, age = 0f;
        bool closing = false;
        for (int n = 0; age < length; n++)
        {
            SetMainPower(false);
            Sfx.Flat("click", 0.4f, Random.Range(0.6f, 1.2f));
            drone.volume = age / length * 0.7f;
            cashierHead.localRotation = Quaternion.Euler(Mathf.Lerp(26f, -6f, age / 0.6f), 0f, age * 18f);
            bool vanish = cashier.activeSelf && age > 0.9f;
            if (vanish) cashier.SetActive(false);
            yield return new WaitForSeconds(vanish ? 0.2f : Random.Range(0.04f, 0.1f));
            SetMainPower(true, n % 2 == 1 || vanish); // every other flash is weak and amber
            yield return new WaitForSeconds(vanish ? 0.24f : Random.Range(0.06f, 0.14f));
            age = Time.time - began;
            if (!closing && age > 1.3f) { closing = true; StartCoroutine(DropShutter()); }
        }
        cashier.SetActive(false);
        SetMainPower(false);
        RenderSettings.ambientLight = Color.black;
        Sfx.Flat("slam", 0.8f, 0.5f);
    }

    IEnumerator DropShutter()
    {
        yield return MoveShutter(shutterClosedY, 0.35f);
        Sfx.Flat("slam", 1f);
        yield return Shake(0.25f, 0.05f);
    }

    IEnumerator TakeTorch(Interactable i)
    {
        Once(i, true);
        player.GiveTorch();
        showAfterReveal.SetActive(true);
        Now = Phase.Hunt;
        Checkpoint();
        Objective("");
        yield return new WaitForSeconds(0.9f);
        HUD.I.Say("That's better. ...Where did the cashier go?", 4f);
        yield return new WaitForSeconds(2.5f);
        if (!done.Contains("receipt")) Objective("Look around the store");
        StartCoroutine(Explore());
    }

    // =====================================================================
    //  Exploring: nothing is there, but things happen
    // =====================================================================
    /// <summary>True until the story moves on to the part where something is really in the store.</summary>
    bool Alone => Now == Phase.Hunt && !dying && !monster.Visible && !done.Contains("monitor");
    bool Busy => player.Frozen || player.Hidden || HUD.I.NoteOpen || HUD.I.PadOpen || GameMenu.I.Open || !ShopFloor(player.transform.position);

    IEnumerator Explore()
    {
        // Quiet first, counted only while the player is walking the shop floor.
        for (float wait = 5f; wait > 0f && Alone; wait -= Busy ? 0f : Time.deltaTime) yield return null;
        if (!Alone) yield break;
        yield return CansFall();

        // While the cans are being put back, a trolley comes down the aisle.
        for (float wait = 25f; wait > 0f && cansBack < 2 && Alone; wait -= Busy ? 0f : Time.deltaTime) yield return null;
        while (Busy && Alone) yield return null;
        if (Alone) yield return CartComes();

        // Then the till wakes up.
        for (float wait = 30f; wait > 0f && cansBack < 4 && cans.Count > 0 && Alone; wait -= Busy ? 0f : Time.deltaTime) yield return null;
        yield return TillPrints();
    }

    /// <summary>
    /// While the player is busy with the tins, a trolley rolls out of the dark by itself, finds its way round the shelves
    /// and stops dead beside them.
    /// </summary>
    IEnumerator CartComes()
    {
        Transform parked = null;
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            if (r.name == "Cart part") { parked = r.transform.parent; break; }
        if (parked == null) yield break;

        // It starts out of sight, about ten metres away by foot.
        var path = new UnityEngine.AI.NavMeshPath();
        Vector3 from = Vector3.zero;
        float best = float.MaxValue;
        foreach (float x in AisleX)
            foreach (float z in new[] { 5.95f, 10f, 14.4f })
            {
                var spot = new Vector3(x, 0f, z);
                if (InView(spot) || !PathToPlayer(spot, path)) continue;
                float off = Mathf.Abs(PathLength(path) - 10f);
                if (off < best) { best = off; from = spot; }
            }
        if (best == float.MaxValue || !PathToPlayer(from, path)) yield break;

        var cart = Instantiate(parked.gameObject, from, Quaternion.LookRotation(Flat(path.corners[1] - from))).transform;
        cart.name = "Haunted cart";
        var box = cart.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.5f, -0.03f);
        box.size = new Vector3(0.52f, 1f, 0.95f);
        box.enabled = false;
        cart.gameObject.layer = 2; // blocks walking, but never the aim at a tin lying under it

        // One wheel turns slowly in the dark. Then it comes.
        var slow = Sfx.Loop("cartslow", cart, 0.9f, true, 26f);
        var fast = Sfx.Loop("cartroll", cart, 0f, true, 26f);
        float speed = 0f, nextLook = 0f;
        int corner = 1;
        for (float t = 0f; t < 16f && Alone; t += Time.deltaTime)
        {
            if (FlatDistance(cart.position, player.transform.position) < 1.35f || player.Hidden) break;
            if (Time.time > nextLook)
            {
                // Follow the player if they walk away.
                nextLook = Time.time + 0.25f;
                if (PathToPlayer(cart.position, path)) corner = 1;
            }
            while (corner < path.corners.Length - 1 && FlatDistance(cart.position, path.corners[corner]) < 0.15f) corner++;
            if (corner >= path.corners.Length) break;
            var to = Flat(path.corners[corner] - cart.position);
            if (to.magnitude < 0.02f) break;
            speed = Mathf.MoveTowards(speed, t < 2.2f ? 0.5f : 3.2f, Time.deltaTime * 2f);
            cart.position += to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
            var facing = Quaternion.RotateTowards(Quaternion.Euler(0f, cart.eulerAngles.y, 0f), Quaternion.LookRotation(to), 260f * Time.deltaTime);
            // A loose wheel makes the whole thing shiver.
            cart.rotation = facing * Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(Time.time * 14f, 3f) - 0.5f) * speed * 0.5f);
            float k = Mathf.InverseLerp(0.4f, 2.4f, speed);
            slow.volume = 0.9f * (1f - k);
            fast.volume = k;
            slow.pitch = 0.85f + speed * 0.1f;
            fast.pitch = 0.8f + speed * 0.09f;
            yield return null;
        }

        // Dead stop. Then nothing at all.
        Destroy(slow.gameObject);
        Destroy(fast.gameObject);
        cart.rotation = Quaternion.Euler(0f, cart.eulerAngles.y, 0f);
        Sfx.At("cartstop", cart.position + Vector3.up * 0.6f, 1f, 1f, 30f);
        player.FlickerTorch(0.6f);
        StartCoroutine(SolidWhenClear(cart, box));
        yield return new WaitForSeconds(1.8f);
        if (Alone) HUD.I.Say("...Who pushed that?", 3f);
        yield return new WaitForSeconds(2f);
    }

    /// <summary>The trolley only becomes solid once the player is clear of it, so it can never trap them.</summary>
    IEnumerator SolidWhenClear(Transform cart, Collider box)
    {
        while (FlatDistance(cart.position, player.transform.position) < 1f) yield return null;
        box.enabled = true;
    }

    static float FlatDistance(Vector3 a, Vector3 b) { return Flat(a - b).magnitude; }

    bool InView(Vector3 spot)
    {
        spot.y = 0.8f;
        var v = player.cam.WorldToViewportPoint(spot);
        return v.z > 0f && v.x > -0.1f && v.x < 1.1f && !Physics.Linecast(player.Eye, spot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    bool PathToPlayer(Vector3 spot, UnityEngine.AI.NavMeshPath path)
    {
        const int all = UnityEngine.AI.NavMesh.AllAreas;
        return UnityEngine.AI.NavMesh.SamplePosition(spot, out var a, 1f, all)
               && UnityEngine.AI.NavMesh.SamplePosition(player.transform.position, out var b, 1f, all)
               && UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, all, path)
               && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete && path.corners.Length > 1;
    }

    static float PathLength(UnityEngine.AI.NavMeshPath path)
    {
        float sum = 0f;
        for (int i = 1; i < path.corners.Length; i++) sum += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        return sum;
    }

    class FallenCan { public Interactable thing; public Vector3 home; public Quaternion facing; }
    readonly List<FallenCan> cans = new List<FallenCan>();
    int cansBack, cansTotal;
    bool printing;

    /// <summary>Tins come off a shelf in aisle 2, at the end furthest from the player. They can be put back.</summary>
    IEnumerator CansFall()
    {
        // Find the tins that stand at hand height on either side of the aisle.
        var found = new List<(ShelfStock shelf, int index, Vector3 at)>();
        foreach (var s in FindObjectsByType<ShelfStock>(FindObjectsInactive.Exclude))
        {
            if (Mathf.Abs(s.GetComponent<Collider>().bounds.center.x - AisleX[1]) > 2.2f) continue;
            for (int i = 0; i < s.items.Count; i++)
            {
                var it = s.items[i];
                string id = catalog.products[it.product].id;
                if (it.taken || id != "soup" && id != "beans" && id != "corn" || it.bounds.min.y < 0.5f || it.bounds.min.y > 1.2f) continue;
                found.Add((s, i, it.bounds.center));
            }
        }
        if (found.Count == 0) yield break;
        float far = player.transform.position.z < 10f ? 11.5f : 8.5f;
        found.Sort((a, b) => Mathf.Abs(a.at.z - far).CompareTo(Mathf.Abs(b.at.z - far)));
        var first = found[0];
        found.RemoveAll(x => x.shelf != first.shelf);
        found.Sort((a, b) => (a.at - first.at).sqrMagnitude.CompareTo((b.at - first.at).sqrMagnitude));

        float edge = first.shelf.GetComponent<Collider>().bounds.center.x < AisleX[1] ? 1f : -1f;
        Sfx.At("creak", first.at, 1f, 0.7f, 30f);
        yield return new WaitForSeconds(0.9f);
        cansTotal = Mathf.Min(6, found.Count);
        for (int n = 0; n < cansTotal; n++)
        {
            var (shelf, index, _) = found[n];
            var was = shelf.items[index].bounds;
            int product = shelf.TakeItem(index);
            var block = shelf.GetComponent<Collider>().bounds;
            var at = new Vector3(edge > 0f ? block.max.x + 0.1f : block.min.x - 0.1f, was.min.y + 0.02f, was.center.z);
            var go = player.carry.Loose(product, at, true);
            var body = go.GetComponent<Rigidbody>();
            body.linearVelocity = new Vector3(edge * Random.Range(0.5f, 1.3f), Random.Range(0f, 0.5f), Random.Range(-0.5f, 0.5f));
            body.angularVelocity = Random.insideUnitSphere * 7f;
            body.angularDamping = 3f;
            cans.Add(new FallenCan { thing = go.AddComponent<Interactable>(), home = new Vector3(was.center.x, was.min.y, was.center.z), facing = Quaternion.Euler(0f, edge * 90f, 0f) });
            StartCoroutine(After(0.45f, () => Sfx.At("clatter", at, 1f, Random.Range(0.8f, 1.3f), 32f)));
            yield return new WaitForSeconds(Mathf.Lerp(0.45f, 0.12f, n / 4f));
        }
        HUD.I.Say("Something just fell. Aisle 2.", 4f);
        yield return new WaitForSeconds(2f);

        // Once they lie still they can be picked up, with room around each one so it is easy to aim at.
        foreach (var c in cans)
        {
            c.thing.id = "can";
            c.thing.gameObject.layer = 0;
            c.thing.GetComponent<Rigidbody>().isKinematic = true;
            var box = c.thing.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.one * 0.26f;
        }
        CounterGoal();
    }

    IEnumerator PutBack(Interactable i)
    {
        var can = cans.Find(c => c.thing == i);
        if (can == null) yield break;
        cans.Remove(can);
        cansBack++;
        i.GetComponent<Collider>().enabled = false;
        Sfx.Flat("pickup", 0.5f);
        CounterGoal();
        var t = i.transform;
        Vector3 from = t.position;
        var turn = t.rotation;
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.55f)
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            t.SetPositionAndRotation(Vector3.Lerp(from, can.home, e) + Vector3.up * 0.18f * Mathf.Sin(e * Mathf.PI), Quaternion.Slerp(turn, can.facing, e));
            yield return null;
        }
        t.SetPositionAndRotation(can.home, can.facing);
        Sfx.At("clatter", can.home, 0.25f, 1.5f);
    }

    /// <summary>The goal while there are tins on the floor, a till printing, or both.</summary>
    void CounterGoal()
    {
        if (done.Contains("receipt")) return;
        string tidy = cans.Count > 0 ? "Put the cans back    " + cansBack + " of " + cansTotal : "";
        if (!printing) { HUD.I.Objective(tidy != "" ? tidy : "Look around the store", cans.Count > 0 ? Nearest() : null); return; }
        bool go = cans.Count == 0 || player.transform.position.z < 6f;
        HUD.I.Objective(cans.Count == 0 ? "Something is printing at the checkout" : tidy + "\nSomething is printing at the checkout", go ? byId["receipt"] : Nearest());
    }

    Interactable Nearest()
    {
        Interactable best = null;
        foreach (var c in cans)
            if (best == null || (c.thing.transform.position - player.transform.position).sqrMagnitude < (best.transform.position - player.transform.position).sqrMagnitude) best = c.thing;
        return best;
    }

    /// <summary>With no power and nobody there, the till rings and starts to print. It only stops when the player is standing at it.</summary>
    IEnumerator TillPrints()
    {
        var till = new Vector3(15.42f, 1.15f, 3.4f);
        Sfx.At("till", till, 1f, 0.9f, 40f);
        yield return new WaitForSeconds(1.3f);
        var sound = Sfx.Loop("printer", receiptPaper.transform, 1f, true, 34f);
        printing = true;
        CounterGoal();
        HUD.I.Say(cans.Count > 0 ? "That's the till. There's no power... who's using it?" : "The till is printing. There's no power.", 5f);

        float paper = 0f, next = 0f;
        for (float t = 0f; ; t += Time.deltaTime)
        {
            if (t > next)
            {
                // One line at a time, in step with the sound.
                next += 0.3f;
                paper = Mathf.Min(paper + 0.032f, ReceiptPaper.Longest);
                receiptPaper.Show(paper);
                CounterGoal();
            }
            var away = player.transform.position - till; away.y = 0f;
            if (paper > 0.6f && away.magnitude < 2.6f) break;
            yield return null;
        }
        Destroy(sound.gameObject);
        Sfx.At("click", till, 1f, 0.5f);
        player.FlickerTorch(0.4f);
        yield return new WaitForSeconds(0.5f);
        done.Add("printed");
        if (!done.Contains("receipt")) Objective("Read the receipt", "receipt");
    }

    /// <summary>The receipt comes down, and she is standing on the other side of the counter. Then she is not.</summary>
    IEnumerator BehindTheTill()
    {
        player.Frozen = true;
        Objective("");
        float droneWas = drone.volume;
        drone.volume = 0f;

        // The torch goes out for a moment. That is when she arrives.
        player.TorchCut = true;
        Sfx.Flat("click", 0.5f, 0.7f);
        yield return new WaitForSeconds(0.7f);
        var me = player.transform.position;
        var spot = me.z > 3.9f ? new Vector3(Mathf.Clamp(me.x, 13f, 17.5f), 0f, 2.35f) : me + Flat(player.transform.forward).normalized * 1.9f;
        var toHer = Flat(spot - me).normalized;
        monster.Appear(spot, me);
        monster.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(-toHer));
        player.Teleport(me, Quaternion.LookRotation(toHer).eulerAngles.y);
        monster.faceLight.transform.position = spot - toHer * 0.75f + Vector3.up * 1.35f;
        Sfx.At("breath", spot + Vector3.up * 1.6f, 0.5f);
        yield return new WaitForSeconds(0.6f);

        // She only stands there, watching. Then she talks, in the thin shaking voice of an old woman.
        monster.Hush();
        player.TorchCut = false;
        monster.faceLight.intensity = 0.35f;
        var sting = Sfx.Flat("appear", 0.8f);
        yield return new WaitForSeconds(1.1f);
        for (float t = 0f; t < 1f && sting != null; t += Time.deltaTime / 0.5f) { sting.volume = Mathf.Lerp(0.8f, 0.12f, t); yield return null; }
        yield return Speak("gr_1", "Oh... hello, dearie.", 0.35f);
        yield return Speak("gr_2", "You are very late. We closed... in nineteen eighty-nine.", 0.45f);
        yield return Speak("gr_3", "Come closer. I cannot see you, dearie. But I can hear you.", 0.6f);
        yield return new WaitForSeconds(0.5f);
        for (int n = 0; n < 4; n++)
        {
            player.TorchCut = n % 2 == 0;
            monster.faceLight.intensity = player.TorchCut ? 0f : 0.35f;
            Sfx.Flat("click", 0.3f);
            yield return new WaitForSeconds(0.07f);
        }

        // And then she is across the counter.
        yield return JumpScare(1.1f, 0.25f, "j_never", "You will never leave");
        player.TorchCut = true;
        monster.Vanish();
        HUD.I.Splash(0f, 0f);
        yield return new WaitForSeconds(0.9f);

        // Nobody there.
        player.TorchCut = false;
        player.FlickerTorch(0.8f);
        drone.volume = droneWas;
        player.Frozen = false;
        yield return new WaitForSeconds(1.2f);
        Sfx.Flat("g_hear", 1f);
        HUD.I.Say("...She was right there. And that receipt said 1989. It's 2026.", 5.5f);
        AfterCounter();
    }

    /// <summary>She says one line to your face. Her mouth follows the sound, and the light on her creeps up.</summary>
    IEnumerator Speak(string clip, string words, float light)
    {
        var voice = Sfx.At(clip, monster.head.position, 1f, 1f, 40f);
        float length = voice.clip.length, from = monster.faceLight.intensity;
        HUD.I.Say("<i>" + words + "</i>", length);
        var wave = new float[256];
        for (float t = 0f; t < length - 0.3f; t += Time.deltaTime)
        {
            float loud = 0f;
            if (voice != null) { voice.GetOutputData(wave, 0); foreach (float v in wave) loud += v * v; }
            monster.Talk = Mathf.Lerp(monster.Talk, Mathf.Clamp01(Mathf.Sqrt(loud / wave.Length) * 4f), 1f - Mathf.Exp(-22f * Time.deltaTime));
            monster.faceLight.intensity = Mathf.Lerp(from, light, t / length);
            yield return null;
        }
        monster.Talk = 0f;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Both papers at the till matter: the receipt has the code, and the order shows what is wrong with this place.</summary>
    void AfterCounter()
    {
        if (!done.Contains("receipt")) { if (done.Contains("printed")) Objective("Read the receipt", "receipt"); else CounterGoal(); }
        else if (!done.Contains("order")) Objective("There is another paper beside the till", "order");
        else Objective("Get into the staff room", "door_staff");
    }

    /// <summary>A scrape, and then the shelf beside you throws its things on the floor one after another.</summary>
    IEnumerator ShelfEmpties()
    {
        var ahead = player.cam.transform.forward; ahead.y = 0f;
        var point = player.transform.position + ahead.normalized * 2.2f + Vector3.up * 1.3f;
        ShelfStock shelf = null;
        float best = 2.6f;
        foreach (var s in FindObjectsByType<ShelfStock>(FindObjectsInactive.Exclude))
        {
            var b = s.GetComponent<Collider>().bounds;
            float d = Mathf.Sqrt(b.SqrDistance(point));
            if (b.size.z > 5f && d < best) { best = d; shelf = s; } // long shelves only
        }
        if (shelf == null) { DropCan(player.transform.position - player.transform.forward * 2.5f); yield break; }

        var block = shelf.GetComponent<Collider>().bounds;
        float side = player.transform.position.x > block.center.x ? 1f : -1f;
        point = block.ClosestPoint(point);
        Sfx.At("creak", point, 0.9f, 0.7f);
        yield return new WaitForSeconds(1.5f);
        for (int n = 0; n < 9; n++)
        {
            int product = shelf.TakeNear(point, 1.1f, out var was);
            if (product < 0) break;
            var at = new Vector3(side > 0f ? block.max.x + 0.16f : block.min.x - 0.16f, was.min.y + 0.03f, was.center.z);
            var body = player.carry.Loose(product, at).GetComponent<Rigidbody>();
            body.linearVelocity = new Vector3(side * Random.Range(0.8f, 2.4f), Random.Range(0f, 0.8f), Random.Range(-0.5f, 0.5f));
            body.angularVelocity = Random.insideUnitSphere * 8f;
            StartCoroutine(After(0.5f, () => Sfx.At("clatter", at, 0.7f, Random.Range(0.8f, 1.3f))));
            yield return new WaitForSeconds(Mathf.Lerp(0.5f, 0.07f, n / 5f));
        }
    }

    IEnumerator RadioVoice()
    {
        radio.pitch = 0.5f;
        radio.Play();
        yield return new WaitForSeconds(3.5f);
        radio.Stop();
        Sfx.At("static", radioPoint.position, 0.7f);
        Announce("pa_last", "Would the last customer please come to the checkout.", 5f);
    }

    // =====================================================================
    //  Act 3: clues
    // =====================================================================
    /// <summary>Something waits behind the player. It goes off when they turn round, or never.</summary>
    IEnumerator BehindYou(Vector3 spot)
    {
        yield return new WaitForSeconds(0.4f);
        monster.Appear(spot, player.transform.position);
        monster.Hush();
        float t = 0f;
        while (t < 14f)
        {
            t += Time.deltaTime;
            if (dying || trapped || Now != Phase.Hunt) yield break;
            var v = player.cam.WorldToViewportPoint(monster.head.position);
            bool seen = v.z > 0f && v.x > 0.12f && v.x < 0.88f && v.y > 0f && v.y < 1f
                        && !Physics.Linecast(player.Eye, monster.head.position, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (seen)
            {
                GhostSpeaks("j_look", "Look at me", Sfx.Flat("stinger", 0.9f));
                StartCoroutine(Shake(0.3f, 0.04f));
                yield return new WaitForSeconds(0.45f);
                player.TorchCut = true;
                yield return new WaitForSeconds(0.55f);
                monster.SendAway();
                player.TorchCut = false;
                player.FlickerTorch(0.8f);
                yield break;
            }
            yield return null;
        }
        monster.SendAway();
    }

    bool taping;

    void WatchTape(Interactable i)
    {
        Once(i, false);
        HUD.I.ShowNote("Security log",
            "Tape 3 of 3.  <b>14 November 1989.</b>\n\nSomebody has written on the box:\n\n<b>Spare fuse is in the cold room. He still has it.</b>\n\n" +
            "Under the desk there is a switch marked COLD ROOM RELEASE.\n\nYou press play.",
            true, () => StartCoroutine(TheTape()), "log");
    }

    /// <summary>
    /// The night camera from 1989: Denise carries a box into the cold room, a man shuts her in, and the door shakes until 03:17.
    /// Then her face is against the lens, and she is halfway out of the screen.
    /// </summary>
    IEnumerator TheTape()
    {
        player.Frozen = true;
        Objective("");
        player.Teleport(new Vector3(8.5f, 0f, 18.75f), 0f);
        Checkpoint();
        var cam = player.cam.transform;
        cam.localRotation = Quaternion.Euler(9f, 0f, 0f);
        float fov = player.cam.fieldOfView, droneWas = drone.volume, glowWas = tapeGlow.intensity;
        StartCoroutine(Zoom(fov * 0.6f, 1.5f));
        drone.volume = 0.1f;
        coldDoor.Set(false);

        // The camera is turned on the cold room door, and only draws eight pictures a second, like an old tape.
        taping = true;
        var lens = cctvCamera.transform;
        Vector3 lensWas = lens.position;
        var lensTurn = lens.rotation;
        lens.position = new Vector3(12.6f, 2.45f, 13.4f);
        lens.LookAt(new Vector3(13.8f, 1.1f, 15.9f));
        cctvCamera.enabled = false;
        var lamp = new GameObject("Tape light").AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(0.75f, 1f, 0.7f);
        lamp.range = 9f;
        lamp.intensity = 4f;
        lamp.transform.position = new Vector3(13.2f, 2.3f, 14.2f);
        lamp.cullingMask = 1 << 0; // the shop floor, not the security room

        var denise = cashier.transform;
        var man = cctvApparition;
        cashier.SetActive(true);
        cashierHead.localRotation = Quaternion.identity;
        man.gameObject.SetActive(true);
        var dark = new MaterialPropertyBlock();
        dark.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
        foreach (var r in man.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(dark);
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(box.GetComponent<Collider>());
        box.transform.SetParent(denise, false);
        box.transform.localPosition = new Vector3(0f, 1.05f, 0.36f);
        box.transform.localScale = new Vector3(0.42f, 0.3f, 0.32f);
        box.GetComponent<Renderer>().material.color = new Color(0.45f, 0.33f, 0.2f);

        bool rolling = true;
        IEnumerator Frames()
        {
            while (rolling) { cctvCamera.Render(); yield return new WaitForSeconds(0.125f); }
        }
        StartCoroutine(Frames());
        void Walk(Transform who, Vector3 a, Vector3 b, float t) { var p = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t)); who.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(b - a))); }
        IEnumerator Both(float seconds, Transform w1, Vector3 a1, Vector3 b1, Transform w2, Vector3 a2, Vector3 b2)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                if (w1 != null) Walk(w1, a1, b1, t);
                if (w2 != null) Walk(w2, a2, b2, t);
                yield return null;
            }
        }

        Sfx.Flat("static", 0.35f, 0.7f);
        HUD.I.Say("<i>TAPE 3     14 NOV 1989     03:02</i>", 4f);
        Walk(man, new Vector3(11.2f, 0f, 14.4f), new Vector3(11.3f, 0f, 14.4f), 0f);
        yield return Both(3.6f, denise, new Vector3(11.4f, 0f, 15.1f), new Vector3(13.7f, 0f, 15.3f), null, default, default);
        Sfx.Flat("creak", 0.25f, 0.8f);
        coldDoor.Set(true);
        yield return Both(2.2f, denise, new Vector3(13.7f, 0f, 15.3f), new Vector3(14f, 0f, 17.6f), man, new Vector3(11.3f, 0f, 14.4f), new Vector3(13.2f, 0f, 14.9f));
        cashier.SetActive(false);
        yield return Both(0.8f, man, new Vector3(13.2f, 0f, 14.9f), new Vector3(13.4f, 0f, 15.25f), null, default, default);
        coldDoor.Set(false, true);
        Sfx.Flat("slam", 0.4f, 0.8f);
        HUD.I.Say("<i>03:09</i>", 2.5f);
        yield return new WaitForSeconds(1f);
        yield return Both(2.8f, man, new Vector3(13.4f, 0f, 15.25f), new Vector3(10.2f, 0f, 14.2f), null, default, default);
        man.gameObject.SetActive(false);

        // She hits the door from inside. It gets slower, and then it stops.
        HUD.I.Say("<i>03:14</i>", 2.5f);
        float gap = 0.32f;
        for (int n = 0; n < 12; n++)
        {
            coldDoor.hinge.localRotation = Quaternion.Euler(0f, Random.Range(-2.5f, 0f), 0f);
            Sfx.Flat("slam", Mathf.Lerp(0.35f, 0.12f, n / 11f), 0.75f);
            yield return new WaitForSeconds(0.07f);
            coldDoor.hinge.localRotation = Quaternion.identity;
            yield return new WaitForSeconds(gap);
            gap *= 1.15f;
            if (n == 7) HUD.I.Say("<i>03:17</i>", 3f);
        }
        drone.volume = 0f;
        yield return new WaitForSeconds(2.2f);

        // Nothing moves. Then she is against the lens.
        monster.Appear(lens.position + lens.forward * 1.2f - Vector3.up * 1.6f, lens.position);
        monster.Hush();
        monster.rig.headAt = lens.position + lens.forward * 0.3f;
        monster.faceLight.transform.position = lens.position + lens.forward * 0.12f;
        monster.faceLight.intensity = 0.55f;
        rolling = false;
        yield return null;
        yield return null; // her face is in place once she has been posed
        cctvCamera.Render();
        Sfx.Flat("stinger", 0.8f);
        Sfx.Flat("breath", 1f, 0.8f);
        yield return new WaitForSeconds(1.6f);
        monster.rig.headAt = null;
        monster.faceLight.intensity = 0f;
        monster.Vanish();
        Destroy(lamp.gameObject);
        Destroy(box);
        lens.SetPositionAndRotation(lensWas, lensTurn);
        taping = false;
        coldDoor.Set(true);

        // Snow, and she comes up through it.
        var snow = new Texture2D(96, 72, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var screenWas = tapeScreen.material.GetTexture("_BaseMap");
        tapeScreen.material.SetTexture("_BaseMap", snow);
        var snowing = StartCoroutine(Snow(snow, glowWas));
        var hiss = Sfx.At("static", tapeScreen.transform.position, 1f, 0.8f);
        yield return new WaitForSeconds(0.8f);
        monster.Appear(new Vector3(8.5f, 0f, 19f), player.transform.position);
        monster.rig.crawl = 1f;
        monster.Hush();
        Sfx.At("creak", tapeScreen.transform.position, 1f, 0.5f);
        StartCoroutine(After(1.2f, () => Sfx.At("crack", tapeScreen.transform.position, 1f, 0.8f)));
        yield return Crawl(3.2f, 1.02f, 23.2f, 1.02f, 22.05f);

        // Halfway out. The player can move now.
        GhostSpeaks("j_found", "I found you", Sfx.Flat("stinger", 1f), Sfx.Flat("scream", 1f, 0.9f));
        StartCoroutine(Shake(0.35f, 0.04f));
        StartCoroutine(Zoom(fov, 0.4f));
        player.Frozen = false;
        HUD.I.Say("Get out of the room. Now.", 3f);
        Objective("Take the fuse from the cold room.\n<size=26>She is blind. She goes to every sound</size>", "fuse");
        for (float t = 0f; t < 5f && !dying; t += Time.deltaTime)
        {
            // Stuck in the glass, reaching.
            monster.transform.position = new Vector3(8.5f, 1.02f, 22.05f + Mathf.Sin(t * 9f) * 0.03f * Mathf.PerlinNoise(t * 3f, 0f));
            yield return null;
        }
        StopCoroutine(snowing);
        if (hiss != null) hiss.Stop();
        bool inRoom = player.transform.position.z > 16.3f && player.transform.position.x > 6.8f && player.transform.position.x < 10.4f;
        if (!dying && inRoom)
        {
            // Still here. She pulls herself out, drops to the floor and comes for you.
            yield return Crawl(0.28f, 1.02f, 22.05f, 0.14f, 21.5f, false);
            Sfx.At("slam", monster.head.position, 1f, 0.7f);
            Sfx.At("splat", monster.head.position, 1f);
            StartCoroutine(Shake(0.3f, 0.05f));
            yield return monster.GetUp(1.6f);
            Monster.Hear(player.transform.position, 100f);
        }
        else
        {
            // Gone. She slides back into the glass and the screen dies.
            yield return Crawl(0.6f, 1.02f, 22.05f, 1.02f, 23.2f, false);
            monster.Vanish();
            Sfx.At("g_hear", tapeScreen.transform.position, 1f);
            yield return new WaitForSeconds(3f);
            if (!dying) monster.SendAway();
        }
        tapeScreen.material.SetTexture("_BaseMap", Texture2D.blackTexture);
        tapeGlow.enabled = false;
        drone.volume = droneWas;
        StartCoroutine(After(14f, () => { if (!dying) HUD.I.Say("She can't see me. But the longer I run, the faster she gets. If I throw something, she'll go there.", 7f); }));
        StartCoroutine(Haunt());
    }

    IEnumerator Zoom(float to, float seconds)
    {
        float from = player.cam.fieldOfView;
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds) { player.cam.fieldOfView = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        player.cam.fieldOfView = to;
    }

    IEnumerator Snow(Texture2D snow, float glow)
    {
        var dots = new Color32[snow.width * snow.height];
        while (true)
        {
            for (int n = 0; n < dots.Length; n++) { byte v = (byte)(Random.value * Random.value * 235f); dots[n] = new Color32(v, v, (byte)(v * 0.9f), 255); }
            snow.SetPixels32(dots);
            snow.Apply();
            tapeGlow.intensity = glow * Random.Range(1.4f, 3.2f);
            yield return new WaitForSeconds(0.045f);
        }
    }

    /// <summary>She drags herself from one height and depth to another, in pulls and not smoothly. The player cannot look away.</summary>
    IEnumerator Crawl(float seconds, float y0, float z0, float y1, float z1, bool watch = true)
    {
        var cam = player.cam.transform;
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            float pulls = t * 4f, e = (Mathf.Floor(pulls) + Mathf.SmoothStep(0f, 1f, pulls % 1f * 2.2f)) / 4f;
            monster.transform.SetPositionAndRotation(new Vector3(8.5f, Mathf.Lerp(y0, y1, e), Mathf.Lerp(z0, z1, e)), Quaternion.Euler(0f, 180f, 0f));
            if (watch) cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(monster.head.position - cam.position), 1f - Mathf.Exp(-4f * Time.deltaTime));
            yield return null;
        }
        monster.transform.position = new Vector3(8.5f, y1, z1);
    }

    IEnumerator TakeFuse(Interactable i)
    {
        Once(i, true);
        HasFuse = true;
        Sfx.Flat("splat", 0.7f);
        Checkpoint();
        coldDoor.Set(false, true);
        monster.Appear(coldDoorOutside.position, player.transform.position);
        trapped = true;
        Objective("");
        HUD.I.Say("His fingers are frozen round it. You have to break them.", 4f);
        yield return new WaitForSeconds(3f);
        for (int n = 0; n < 7 && trapped; n++)
        {
            Sfx.At("slam", coldDoor.transform.position, 0.9f, Random.Range(0.8f, 1.2f));
            StartCoroutine(Shake(0.15f, 0.025f));
            player.FlickerTorch(0.5f);
            if (n == 1) { HUD.I.Say("<i>let me out let me out let me out</i>", 6f); Sfx.At("g_letmeout", coldDoor.transform.position, 1f, 1f, 30f); }
            yield return new WaitForSeconds(Mathf.Lerp(1.2f, 0.45f, n / 6f));
        }
        if (trapped) ColdGoal();

        // She stays outside and the door stays shut until the player finds the number.
        float next = 2.5f;
        int said = 0;
        for (float t = 0f; trapped; t += Time.deltaTime)
        {
            if (t > next)
            {
                next = t + Random.Range(8f, 14f);
                if (said++ % 2 == 0) Sfx.At(said % 4 == 1 ? "g_cold" : "g_hear", player.Eye - player.cam.transform.forward, 1f);
                else
                {
                    for (int n = 0; n < 3 && trapped; n++)
                    {
                        Sfx.At("slam", coldDoor.transform.position, 0.8f, Random.Range(0.8f, 1.2f));
                        StartCoroutine(Shake(0.12f, 0.02f));
                        yield return new WaitForSeconds(0.4f);
                        t += 0.4f;
                    }
                }
            }
            // Help, but only for a player who is stuck.
            if (t > 120f && done.Add("coldhint1")) HUD.I.Say(done.Contains("coldcard") ? "Who was here first? Who came last?" : "I'm not the first one locked in here. Somebody must have left something.", 5f);
            yield return null;
        }

        // The knocking stops the moment the lock lets go. There is nobody behind it.
        Objective("");
        Sfx.At("beep", coldDoor.transform.position, 0.8f, 1.3f);
        monster.SendAway();
        yield return new WaitForSeconds(1.2f);
        coldDoor.Set(true);
        yield return new WaitForSeconds(1.2f);
        HUD.I.Say("Nobody there.", 3f);
        Checkpoint();
        Objective("Fit the fuse in the fuse box", "fusebox");
    }

    bool trapped;

    /// <summary>
    /// Every night the clues are somewhere else. Each stays on the kind of thing the riddle names: a hanging body,
    /// the shelf, a wall and the man on the floor.
    /// </summary>
    void PlaceColdClues()
    {
        // The man on the floor, with the fuse and his tag: in the corner, by the right wall, or along the back wall.
        var (place, turn) = Random.Range(0, 3) switch
        {
            0 => (new Vector3(15.6f, 0f, 21.2f), 0f),
            1 => (new Vector3(16.2f, 0f, 18.1f), -20f),
            _ => (new Vector3(13.7f, 0f, 21.1f), -110f),
        };
        repairMan.SetPositionAndRotation(place, Quaternion.Euler(0f, turn, 0f));

        // Any of the four wrapped bodies, on the side towards the door or the side away from it.
        int body = Random.Range(0, 4);
        bool away = Random.value < 0.5f;
        coldHang.SetPositionAndRotation(new Vector3(12.9f + body, Random.Range(1.45f, 1.52f), 18.4f + body % 2 * 1.1f + (away ? 0.22f : -0.22f)), Quaternion.Euler(0f, away ? 0f : 180f, 0f));

        // The card and the number share the shelf, one on each half. The number can also be on the end of it.
        bool near = Random.value < 0.5f;
        float Half(bool first) => first ? Random.Range(18.35f, 19.4f) : Random.Range(20.1f, 21.2f);
        coldCard.position = new Vector3(11.812f, Random.Range(0.8f, 1.6f), Half(near));
        if (Random.value < 0.3f) coldShelf.SetPositionAndRotation(new Vector3(11.5f, Random.Range(0.5f, 1.6f), 17.985f), Quaternion.identity);
        else coldShelf.SetPositionAndRotation(new Vector3(11.815f, Random.Range(0.45f, 1.6f), Half(!near)), Quaternion.Euler(0f, -90f, 0f));

        // On the back wall, the right wall, or beside the door.
        float y = Random.Range(0.95f, 1.65f);
        var (from, way) = Random.Range(0, 3) switch
        {
            0 => (new Vector3(Random.value < 0.5f ? 12.2f : Random.Range(14.3f, 16.3f), y, 20.8f), Vector3.forward),
            1 => (new Vector3(15.9f, y, Random.Range(17f, 20.4f)), Vector3.right),
            _ => (new Vector3(Random.Range(16f, 16.4f), y, 17.2f), Vector3.back),
        };
        if (Physics.Raycast(from, way, out var wall, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            coldWall.SetPositionAndRotation(wall.point + wall.normal * 0.012f, Quaternion.LookRotation(-wall.normal));
    }

    static readonly string[] ColdNumbers = { "num_hang", "num_shelf", "num_wall", "coldtag" };

    void ColdNumber(Interactable i, string title, string where, char digit)
    {
        Once(i, false);
        HUD.I.ShowNote(title, where + "\n\n<size=90><b>" + digit + "</b></size>", true, ColdGoal);
    }

    /// <summary>What to do while locked in the cold room. It never says where anything is.</summary>
    void ColdGoal()
    {
        if (!trapped) return;
        int found = 0;
        foreach (var n in ColdNumbers) if (done.Contains(n)) found++;
        if (found == 0 && !done.Contains("coldcard")) Objective("The door is locked.\n<size=26>Search the cold room for a way out</size>");
        else if (found < 4) Objective("Find a way out.\n<size=26>Numbers found: " + found + " of 4</size>");
        else Objective(done.Contains("coldcard") ? "Open the door.\n<size=26>Who was here first?</size>" : "Open the door.\n<size=26>The order must matter</size>", "coldpad");
    }

    IEnumerator FitFuse()
    {
        PowerOn = true;
        Checkpoint();
        Sfx.Flat("slam", 0.7f, 1.4f);
        yield return new WaitForSeconds(0.5f);
        foreach (var l in emergencyLights) l.enabled = true;
        RenderSettings.ambientLight = new Color(0.035f, 0.008f, 0.008f);
        showAfterPower.SetActive(true);
        hum.Play();
        hum.pitch = 0.7f;
        HUD.I.Say("Emergency power. And she heard that.", 4f);
        Objective("Get into the manager's office", "door_office");
        Monster.Hear(player.transform.position, 100f);
    }

    IEnumerator FinalChase()
    {
        Now = Phase.FinalChase;
        Checkpoint();
        Objective("The shutter is loud, and she is coming to it.\n<size=26>Throw something far away, then run out when it is open</size>", "goal_exit");
        monster.SendAway();
        monster.chaseFar = 4f;
        GhostSpeaks("j_never", "You will never leave", Sfx.Flat("scream", 0.9f, 0.7f));
        StartCoroutine(After(3.2f, () => { if (!dying && Now == Phase.FinalChase) Announce("pa_thanks", "Thank you for shopping at Corner Mart. The doors are closing. You are staying with us.", 9f); }));
        yield return MoveShutter(shutterOpenY, 14f);
    }

    /// <summary>Random scares between clues, so the store never feels safe. None comes back until all the others have been used.</summary>
    IEnumerator Haunt()
    {
        var deck = new List<int>();
        while (Now == Phase.Hunt || Now == Phase.FinalChase)
        {
            yield return new WaitForSeconds(Random.Range(12f, 24f));
            if (dying || trapped || Busy || monster.Now != Monster.State.Patrol || Now == Phase.Ended) continue;
            if (deck.Count == 0) for (int n = 0; n < 10; n++) deck.Add(n);
            int pick = deck[Random.Range(0, deck.Count)];
            deck.Remove(pick);
            switch (pick)
            {
                case 0:
                    Sfx.At(Random.value < 0.5f ? "g_behind" : "g_dontleave", player.Eye - player.cam.transform.right * 0.8f, 1f);
                    break;
                case 1:
                    DropCan(player.transform.position - player.transform.forward * 2.5f);
                    break;
                case 2:
                    yield return RadioVoice();
                    break;
                case 3:
                    yield return Apparition();
                    break;
                case 4:
                    player.FlickerTorch(2f);
                    for (int n = 0; n < 5; n++)
                    {
                        // Somebody walks up behind you, and stops.
                        Sfx.At("walk" + (n * 3 + 1) % 10, player.transform.position - player.transform.forward * (3.6f - n * 0.65f) + player.transform.right * (n % 2 == 0 ? 0.2f : -0.2f), 1f, 0.9f);
                        yield return new WaitForSeconds(0.62f);
                    }
                    break;
                case 5:
                    yield return ShelfEmpties();
                    break;
                case 6:
                    // She is not where you thought she was.
                    var back = player.transform.position - Flat(player.cam.transform.forward).normalized * 1.7f;
                    if (Now == Phase.Hunt && Vector3.Distance(monster.transform.position, player.transform.position) > 9f
                        && UnityEngine.AI.NavMesh.SamplePosition(back, out var spot, 0.4f, UnityEngine.AI.NavMesh.AllAreas)) yield return BehindYou(spot.position);
                    break;
                case 7:
                    yield return HandsComing();
                    break;
                case 8:
                    yield return BodyFalls();
                    break;
                case 9:
                    BodyAppears();
                    break;
            }
        }
    }

    /// <summary>How much free floor there is in front of the player, up to a length.</summary>
    float ClearAhead(float length, out Vector3 way)
    {
        way = Flat(player.cam.transform.forward).normalized;
        var from = player.transform.position; from.y = 0f;
        return UnityEngine.AI.NavMesh.Raycast(from, from + way * length, out var hit, UnityEngine.AI.NavMesh.AllAreas) ? hit.distance : length;
    }

    /// <summary>Wet handprints come towards the player over the floor, one after another, with nobody making them.</summary>
    IEnumerator HandsComing()
    {
        float far = ClearAhead(6f, out var way) - 0.3f;
        if (far < 2.5f) yield break;
        var feet = player.transform.position; feet.y = 0f;
        var side = Vector3.Cross(Vector3.up, way);
        float turn = Quaternion.LookRotation(-way).eulerAngles.y;
        int n = 0;
        for (float at = far; at > 0.7f; at -= 0.42f, n++)
        {
            if (dying) yield break;
            var p = feet + way * at + side * (n % 2 == 0 ? 0.17f : -0.17f) + Vector3.up * (0.034f + n * 0.0004f);
            var print = Instantiate(handPrint, p, Quaternion.Euler(90f, turn + Random.Range(-14f, 14f), 0f));
            print.SetActive(true);
            Destroy(print, 90f);
            Sfx.At("wetstep", p, 1f, Random.Range(0.85f, 1.1f));
            yield return new WaitForSeconds(Mathf.Lerp(0.16f, 0.6f, at / far));
        }
        yield return new WaitForSeconds(0.5f);
        Sfx.At("breath", player.Eye + way * 0.4f, 1f, 0.8f);
        player.FlickerTorch(1f);
    }

    /// <summary>One of the wrapped bodies drops out of the ceiling and stops in the player's face.</summary>
    IEnumerator BodyFalls()
    {
        if (ClearAhead(2.6f, out var way) < 2.5f) yield break;
        var model = GameObject.Find("Hanging");
        if (model == null) yield break;
        var foot = player.transform.position + way * 1.7f; foot.y = 0f;
        var top = foot + Vector3.up * 3.4f;
        var face = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        var body = Instantiate(model, foot + Vector3.up * 2.8f, face).transform;
        Sfx.At("creak", top, 1f, 0.6f);
        yield return new WaitForSeconds(0.8f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.16f) { body.position = foot + Vector3.up * 2.8f * (1f - t * t); yield return null; }
        Sfx.Flat("stinger", 0.9f);
        Sfx.At("crack", foot + Vector3.up * 1.6f, 1f);
        Sfx.At("g_letmeout", foot + Vector3.up * 1.6f, 1f);
        StartCoroutine(Shake(0.3f, 0.04f));
        var across = Vector3.Cross(Vector3.up, way);
        for (float t = 0f; t < 5f && !dying; t += Time.deltaTime)
        {
            // It swings from the ceiling until it comes to rest.
            var swing = Quaternion.AngleAxis(13f * Mathf.Exp(-0.7f * t) * Mathf.Sin(t * 4.2f), across);
            body.SetPositionAndRotation(top - swing * Vector3.up * 3.4f, swing * Quaternion.Euler(0f, t * 25f, 0f) * face);
            yield return null;
        }
        if (dying) { Destroy(body.gameObject); yield break; }
        player.TorchCut = true;
        Sfx.Flat("click", 0.5f, 0.7f);
        yield return new WaitForSeconds(0.45f);
        Destroy(body.gameObject);
        if (!dying) player.TorchCut = false;
    }

    /// <summary>A body lies in an aisle that was empty before. It is never put down where the player is looking.</summary>
    void BodyAppears()
    {
        foreach (var b in spareBodies)
        {
            var at = b.transform.position;
            if (b.activeSelf || InView(at) || Vector3.Distance(at, player.transform.position) < 5f) continue;
            b.SetActive(true);
            Sfx.At("splat", at, 1f, 0.7f, 30f);
            return;
        }
    }

    /// <summary>The cashier, human again, standing in the torch beam for a moment.</summary>
    IEnumerator Apparition()
    {
        var f = player.cam.transform.forward; f.y = 0;
        var spot = player.transform.position + f.normalized * 5f;
        if (!ShopFloor(spot) || Physics.Linecast(player.Eye, spot + Vector3.up * 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) yield break;
        spot.y = 0;
        cashier.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(player.transform.position - spot));
        cashierHead.localRotation = Quaternion.identity;
        cashier.SetActive(true);
        player.FlickerTorch(0.9f);
        Sfx.Flat("static", 0.3f);
        Sfx.Flat("g_dontleave", 1f);
        yield return new WaitForSeconds(0.75f);
        cashier.SetActive(false);
    }

    // =====================================================================
    //  Hiding and dying
    // =====================================================================
    Interactable scareLocker;

    /// <summary>A locker is safe, unless she is close behind you. And one of them, once, is not empty.</summary>
    void TryHide(Interactable spot)
    {
        bool close = monster.Now == Monster.State.Chase && Vector3.Distance(monster.transform.position, player.transform.position) < 6f;
        if (!close && spot == scareLocker && (monster.Now != Monster.State.Dormant || !monster.Visible)) { scareLocker = null; StartCoroutine(NotEmpty(spot)); return; }
        player.Hide(spot);
        if (!close) return;
        HUD.I.Say("She heard you get in.", 2f);
        StartCoroutine(After(1.4f, () => { if (player.HidingIn == spot) Caught(); }));
    }

    IEnumerator NotEmpty(Interactable spot)
    {
        bool hunting = monster.Now != Monster.State.Dormant;
        if (hunting) monster.Vanish();
        player.Frozen = true;
        player.Teleport(player.transform.position, Quaternion.LookRotation(Flat(spot.transform.position - player.transform.position)).eulerAngles.y);
        Sfx.At("creak", spot.transform.position, 1f, 0.8f);
        yield return new WaitForSeconds(0.7f);
        yield return JumpScare(0.9f, 0.25f, "j_look", "Look at me");
        player.TorchCut = true;
        HUD.I.Splash(0f, 0f);
        if (hunting) monster.SendAway(); else monster.Vanish();
        yield return new WaitForSeconds(0.7f);
        player.TorchCut = false;
        player.FlickerTorch(0.8f);
        player.Frozen = false;
        HUD.I.Say("It's empty. ...It's empty.", 3f);
    }

    public void Caught()
    {
        if (dying || Now == Phase.Ended || Now == Phase.Title) return;
        StartCoroutine(Die());
    }

    IEnumerator Die()
    {
        dying = true;
        Deaths++;
        HUD.I.CloseKeypad();
        player.Frozen = true;
        HUD.I.Slits(false);
        var start = player.transform.position;
        bool inBack = start.z > 16f, atFront = start.z < 5.5f;

        var f = player.cam.transform.forward; f.y = 0;
        if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
        if (Vector3.Distance(monster.transform.position, start) > 1.6f) monster.Appear(start + f.normalized * 1.1f, start);
        else monster.Appear(monster.transform.position, start);

        bool mine = Deaths % 2 == 0;
        yield return JumpScare(1.4f, 0.25f, mine ? "j_mine" : "j_got", mine ? "You are mine" : "I have got you");
        HUD.I.Splash(1f, 0.8f);
        Sfx.Flat("splat", 1f);
        yield return new WaitForSeconds(0.25f);

        var cam = player.cam.transform;
        string epitaph;
        if (inBack)
        {
            // Lifted off the floor and hung up.
            epitaph = "Nobody can hear you back here.";
            var from = cam.position;
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.8f)
            {
                cam.position = Vector3.Lerp(from, new Vector3(from.x, 2.75f, from.z), t * t);
                cam.rotation *= Quaternion.Euler(0, 0, Mathf.Sin(t * 22f) * 1.2f);
                yield return null;
            }
            Sfx.Flat("crack", 1f);
            HUD.I.Splash(1f, 1f);
            yield return new WaitForSeconds(1f);
        }
        else if (atFront)
        {
            // Head down on the counter, scanned like everything else.
            epitaph = "One customer. No refunds.";
            cam.position = new Vector3(15f, 1.2f, 3.4f);
            cam.rotation = Quaternion.Euler(-12, 150, 82);
            monster.Appear(new Vector3(15.4f, 0, 2.1f), new Vector3(15f, 0, 3.4f));
            for (int n = 0; n < 4; n++)
            {
                Sfx.Flat("beep", 0.7f, 0.8f);
                HUD.I.Splash(1f, n * 0.3f);
                if (n > 1) Sfx.Flat("splat", 1f);
                yield return new WaitForSeconds(0.55f);
            }
        }
        else
        {
            // Pulled down and dragged along the aisle by the ankles.
            epitaph = "Clean-up in the aisles.";
            var from = cam.position;
            var dir = monster.transform.position - start; dir.y = 0; dir = dir.normalized;
            var down = new Vector3(from.x, 0.25f, from.z);
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.35f) { cam.position = Vector3.Lerp(from, down, t * t); yield return null; }
            Sfx.Flat("slam", 0.8f, 1.5f);
            for (float t = 0; t < 1f; t += Time.deltaTime / 2.2f)
            {
                var step = dir * Time.deltaTime * 1.3f;
                monster.transform.position += step;
                cam.position += step;
                cam.rotation = Quaternion.LookRotation(dir + Vector3.up * 0.55f) * Quaternion.Euler(0, 0, Mathf.Sin(t * 30f) * 7f);
                if (Random.value < Time.deltaTime * 3f) Sfx.Flat("splat", 0.7f);
                yield return null;
            }
            HUD.I.Splash(1f, 1f);
        }

        Sfx.Flat("splat", 1f, 0.7f);
        HUD.I.Fade(1f, 0.15f);
        yield return new WaitForSeconds(0.6f);
        if (Lives == 0) { yield return HungUp(); yield break; }
        HUD.I.Centre("<color=#8a1410>" + epitaph + "</color>" + (Lives > 0 ? "\n\n<size=30>" + (Lives == 1 ? "One life left" : Lives + " lives left") + "</size>" : ""));
        yield return new WaitForSeconds(3f);

        HUD.I.Centre("");
        HUD.I.Splash(0f, 0f);
        player.TorchCut = false;
        player.Teleport(checkpoint, checkpointYaw);
        if (player.Batteries == 0) player.AddBattery();
        monster.SendAway();
        player.Frozen = false;
        dying = false;
        HUD.I.Fade(0f, 1.5f);
        HUD.I.Say("11:52 p.m. No. You've done this already.", 4f);
    }

    /// <summary>The last life is gone. The player wakes up hanging in the cold room with the others, and she finishes the job.</summary>
    IEnumerator HungUp()
    {
        Now = Phase.Ended;
        monster.Vanish();
        heart.volume = 0.5f;
        heart.pitch = 1.2f;
        drone.volume = 0.2f;
        HUD.I.Centre("");
        HUD.I.Splash(0f, 0f);
        Objective("");
        player.TorchCut = true;
        coldDoor.Set(false);

        // Being dragged there, in the dark.
        for (int n = 0; n < 4; n++)
        {
            Sfx.Flat("swish", 0.8f, 0.5f);
            if (n == 2) Sfx.Flat("splat", 0.5f, 0.7f);
            yield return new WaitForSeconds(0.75f);
        }
        Sfx.Flat("creak", 1f, 0.6f);
        yield return new WaitForSeconds(0.8f);
        Sfx.Flat("crack", 1f, 0.8f);
        yield return new WaitForSeconds(1f);

        var spot = new Vector3(14.4f, 0f, 20.6f);
        player.Teleport(spot, 180f);
        var cam = player.cam.transform;
        var lamp = new GameObject("Cold room light").AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.93f, 0.8f);
        lamp.range = 8f;
        lamp.intensity = 1.5f;
        lamp.transform.position = new Vector3(14.4f, 2.9f, 19f);
        var behind = new GameObject("Light behind the door").AddComponent<Light>();
        behind.type = LightType.Point;
        behind.color = new Color(1f, 0.25f, 0.15f);
        behind.range = 7f;
        behind.intensity = 3f;
        behind.transform.position = new Vector3(14f, 2.2f, 14.2f);

        // Upside down, swinging from the ceiling. She is a point in front of the eyes, or nowhere.
        float t = 0f;
        void Hang(float struggle)
        {
            t += Time.deltaTime;
            float sway = 7f * Mathf.Sin(t * 1.7f) * Mathf.Exp(-0.05f * t) + struggle * 5f * (Mathf.PerlinNoise(t * 5f, 3f) - 0.5f);
            var swing = Quaternion.Euler(0.4f * sway, 0f, sway);
            var top = spot + Vector3.up * 3.4f;
            cam.SetPositionAndRotation(top - swing * Vector3.up * 2.2f, Quaternion.Euler(3f, 180f + 6f * Mathf.Sin(t * 0.8f), 180f) * Quaternion.Euler(0f, 0f, sway));
            lamp.intensity = 1.5f * (Mathf.PerlinNoise(t * 9f, 0f) > 0.28f ? 1f : 0.25f);
        }

        HUD.I.Fade(0f, 2.5f);
        Sfx.At("breath", spot + Vector3.up, 0.8f, 1.1f);
        HUD.I.Say("It's cold. ...Why is the floor up there?", 4f);
        for (float e = 0f; e < 5.5f; e += Time.deltaTime) { Hang(1f); yield return null; }

        // The door. She comes in between the others.
        coldDoor.Set(true);
        Vector3 from = new Vector3(14f, 0f, 15.4f), to = new Vector3(14.4f, 0f, 19.5f);
        monster.Appear(from, spot);
        monster.Hush();
        bool said = false;
        for (float e = 0f; e < 1f; e += Time.deltaTime / 6f)
        {
            Hang(1.6f);
            monster.transform.SetPositionAndRotation(Vector3.Lerp(from, to, e), Quaternion.LookRotation(Flat(spot - from)));
            if (e > 0.35f && !said) { said = true; Sfx.At("g_stay", monster.head.position, 1f); HUD.I.Say("<i>stay</i>", 2.5f); }
            heart.pitch = 1.2f + e;
            yield return null;
        }

        // Her face, the right way up, in front of yours.
        for (float e = 0f; e < 2.6f; e += Time.deltaTime)
        {
            Hang(0.5f);
            monster.rig.headAt = cam.position + cam.forward * Mathf.Lerp(0.95f, 0.42f, Mathf.SmoothStep(0f, 1f, e / 1.6f));
            monster.faceLight.transform.position = cam.position + cam.forward * 0.05f;
            monster.faceLight.intensity = 0.4f;
            yield return null;
        }
        GhostSpeaks("j_mine", "You are mine");

        // Round and round goes the cloth.
        for (int n = 0; n < 5; n++)
        {
            Sfx.Flat("swish", 1f, Random.Range(0.7f, 0.9f));
            HUD.I.Fade(Mathf.Min(1f, 0.28f + n * 0.2f), 0.35f);
            for (float e = 0f; e < 0.62f; e += Time.deltaTime)
            {
                Hang(2f);
                monster.rig.headAt = cam.position + cam.forward * 0.42f;
                yield return null;
            }
        }
        HUD.I.Fade(1f, 0.2f);
        monster.rig.headAt = null;
        monster.faceLight.intensity = 0f;
        heart.volume = 0.25f;
        yield return new WaitForSeconds(1.6f);

        // Seen from outside. There were four.
        var model = GameObject.Find("Hanging");
        var mine = Instantiate(model, spot, Quaternion.Euler(0f, 40f, 0f)).transform;
        cam.position = new Vector3(14f, 1.6f, 16.6f);
        cam.rotation = Quaternion.LookRotation(new Vector3(14.4f, 1.55f, 20.6f) - cam.position);
        lamp.transform.position = new Vector3(14.3f, 2.9f, 18.3f);
        lamp.intensity = 1.9f;
        from = new Vector3(15.1f, 0f, 20.1f);
        to = new Vector3(14.05f, 0f, 17.1f); // out of the door, which is where we are looking from
        monster.Appear(from, spot);
        monster.Hush();
        monster.transform.SetPositionAndRotation(from, Quaternion.LookRotation(Flat(spot - from)));
        HUD.I.Fade(0f, 1.2f);
        for (float e = 0f; e < 8.5f; e += Time.deltaTime)
        {
            // It kicks, then less, then not at all.
            float life = Mathf.Clamp01(1f - e / 6.5f);
            var swing = Quaternion.Euler(9f * life * Mathf.Sin(e * 6.5f), 0f, 11f * life * Mathf.Sin(e * 4.7f) + 4f * Mathf.Sin(e * 1.6f) * Mathf.Exp(-0.2f * e));
            mine.SetPositionAndRotation(spot + Vector3.up * 3.4f - swing * Vector3.up * 3.4f, swing * Quaternion.Euler(0f, 40f, 0f));
            heart.volume = 0.5f * life;
            heart.pitch = Mathf.Lerp(0.6f, 1.5f, life);
            if (e > 2.5f)
            {
                float go = Mathf.Clamp01((e - 2.5f) / 4.5f);
                monster.transform.SetPositionAndRotation(Vector3.Lerp(from, to, go), Quaternion.Slerp(monster.transform.rotation, Quaternion.LookRotation(Flat(to - from)), 3f * Time.deltaTime));
                if (go >= 1f) break;
            }
            yield return null;
        }
        heart.volume = 0f;
        drone.volume = 0f;
        HUD.I.Fade(1f, 0f);
        monster.Vanish();
        Sfx.Flat("slam", 1f, 0.7f);
        Destroy(lamp.gameObject);
        Destroy(behind.gameObject);
        yield return new WaitForSeconds(1.5f);
        HUD.I.Centre("<size=76><color=#8a1410><b>NOW THERE ARE FIVE</b></color></size>\n\n<size=30>No lives left.</size>\n\n\n<size=28>Enter or A   start the night again          Q or B   quit</size>");
        yield return AgainOrQuit();
    }

    IEnumerator AgainOrQuit()
    {
        while (true)
        {
            var k = Keyboard.current;
            if (k != null && k.enterKey.wasPressedThisFrame || Pad.Use)
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            if (k != null && k.qKey.wasPressedThisFrame || Pad.Back) Application.Quit();
            yield return null;
        }
    }

    /// <summary>Her voice in a jumpscare. The bang and scream hit first, then drop so the words are heard over them.</summary>
    public void GhostSpeaks(string voice, string words, params AudioSource[] under) { StartCoroutine(SpeakOver(voice, words, under)); }

    IEnumerator SpeakOver(string voice, string words, AudioSource[] under)
    {
        yield return new WaitForSeconds(0.35f);
        Sfx.Flat(voice, 1f);
        HUD.I.Say("<i>" + words.ToLower() + "</i>", 2f);
        var full = System.Array.ConvertAll(under, s => s != null ? s.volume : 0f);
        for (float t = 0f; t < 1f;)
        {
            t += Time.deltaTime / 0.12f;
            for (int n = 0; n < under.Length; n++) if (under[n] != null) under[n].volume = full[n] * Mathf.Lerp(1f, 0.1f, t);
            yield return null;
        }
    }

    /// <summary>Her face, from nowhere, filling the screen.</summary>
    IEnumerator JumpScare(float seconds, float distance, string voice, string words)
    {
        var cam = player.cam.transform;
        var home = cam.localPosition;
        var f = cam.forward; f.y = 0;
        if (f.sqrMagnitude < 0.01f) f = player.transform.forward;
        f.Normalize();
        player.transform.rotation = Quaternion.LookRotation(f);
        cam.localRotation = Quaternion.identity;
        monster.Appear(player.transform.position + f * 1.9f, player.transform.position);
        monster.transform.SetPositionAndRotation(new Vector3(player.transform.position.x, 0, player.transform.position.z) + f * 1.9f, Quaternion.LookRotation(-f));
        player.TorchCut = false;
        GhostSpeaks(voice, words, Sfx.Flat("stinger", 1f), Sfx.Flat("scream", 1f, 0.85f));
        HUD.I.Splash(0.45f, 0.35f);

        float fov = player.cam.fieldOfView;
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            // Arrives in a tenth of a second, then pushes closer.
            float d = Mathf.Lerp(2.4f, distance + 0.12f, Mathf.Clamp01(t / 0.1f)) - 0.12f * t / seconds;
            float rattle = 0.045f * Mathf.Exp(-1.3f * t);
            var eye = cam.parent.TransformPoint(home);
            monster.rig.headAt = eye + f * d + Vector3.up * 0.005f + Random.insideUnitSphere * rattle * 0.7f;
            monster.faceLight.transform.position = eye + f * 0.05f - Vector3.up * 0.22f;
            monster.faceLight.intensity = Random.value > 0.25f ? 0.55f : 0.1f;
            cam.localPosition = home + Random.insideUnitSphere * rattle;
            cam.localRotation = Quaternion.Euler(0, 0, Random.Range(-70f, 70f) * rattle);
            player.cam.fieldOfView = Mathf.Lerp(fov - 12f, fov, Mathf.Clamp01(t / 0.35f));
            yield return null;
        }
        player.cam.fieldOfView = fov;
        cam.localPosition = home;
        cam.localRotation = Quaternion.identity;
        monster.rig.headAt = null;
        monster.faceLight.intensity = 0f;
    }

    // =====================================================================
    //  Ending
    // =====================================================================
    IEnumerator Ending()
    {
        if (Now == Phase.Ended) yield break;
        Now = Phase.Ended;
        player.Frozen = true;
        monster.Vanish();
        Objective("");
        heart.volume = 0f;
        HUD.I.Fade(1f, 1.2f);
        yield return new WaitForSeconds(1.8f);

        drone.volume = 0f;
        player.torch.enabled = false;
        player.cam.enabled = false;
        carCamera.enabled = mirrorCamera.enabled = true;
        RenderSettings.ambientLight = new Color(0.06f, 0.056f, 0.05f);
        hum.pitch = 0.55f;
        hum.volume = 0.25f;
        HUD.I.Fade(0f, 2f);
        HUD.I.Say("You drive until the store is gone.", 4f);
        yield return new WaitForSeconds(6f);
        HUD.I.Say("The seat belt light comes on. Back seat.", 4f);
        Sfx.Flat("beep", 0.3f, 0.7f);
        yield return new WaitForSeconds(3.5f);
        carPassenger.SetActive(true);
        carLight.enabled = true;
        Sfx.Flat("g_receipt", 1f);
        HUD.I.Say("<i>you forgot your receipt</i>", 3f);
        yield return new WaitForSeconds(2.6f);
        GhostSpeaks("j_mine", "You are mine", Sfx.Flat("scream", 1f));
        HUD.I.Splash(1f, 1f);
        yield return new WaitForSeconds(0.5f);
        hum.Stop();
        HUD.I.Fade(1f, 0f);
        yield return new WaitForSeconds(1.5f);
        HUD.I.Centre("<size=110><b>NIGHT SHIFT</b></size>\n\n<size=34>Deaths  " + Deaths + "</size>\n\n<size=28>Enter or A   play again          Q or B   quit</size>\n\n\n" +
                     "<size=21><color=#8a8478>Ghost based on \"Ghost Girl Slendrina\" by DemonKun (sketchfab.com/demonkun222), CC BY 4.0</color></size>");
        yield return AgainOrQuit();
    }

    // =====================================================================
    //  Store effects
    // =====================================================================
    Color[] lampColours;
    float[] lampPower;
    Material tubeDim;

    /// <summary>Switches the store lights. "brownout" makes them dim and amber, as if the power is failing.</summary>
    void SetMainPower(bool on, bool brownout = false)
    {
        if (lampColours == null)
        {
            lampColours = System.Array.ConvertAll(mainLights, l => l.color);
            lampPower = System.Array.ConvertAll(mainLights, l => l.intensity);
            tubeDim = new Material(tubeOn);
            tubeDim.SetColor("_BaseColor", new Color(0.3f, 0.17f, 0.08f));
            tubeDim.SetColor("_EmissionColor", new Color(1f, 0.5f, 0.2f) * 0.9f);
        }
        for (int i = 0; i < mainLights.Length; i++)
        {
            mainLights[i].enabled = on;
            mainLights[i].color = brownout ? new Color(1f, 0.6f, 0.28f) : lampColours[i];
            mainLights[i].intensity = lampPower[i] * (brownout ? 0.3f : 1f);
        }
        foreach (var t in tubes) t.sharedMaterial = !on ? tubeOff : brownout ? tubeDim : tubeOn;
        RenderSettings.ambientLight = on ? new Color(0.40f, 0.42f, 0.42f) : new Color(0.024f, 0.022f, 0.02f);
        RenderSettings.reflectionIntensity = on ? 0.5f : 0.02f;
        probe.intensity = on ? 0.9f : 0.12f;
        RenderSettings.fogDensity = on ? 0.012f : 0.05f;
        foreach (var p in powered) p.SetActive(on);
        if (on && brownout)
        {
            RenderSettings.ambientLight = new Color(0.06f, 0.042f, 0.026f);
            RenderSettings.reflectionIntensity = 0.1f;
            probe.intensity = 0.15f;
        }
    }

    IEnumerator FlickerRoom(float seconds)
    {
        for (float t = 0; t < seconds;)
        {
            SetMainPower(Random.value > 0.5f);
            Sfx.Flat("click", 0.25f);
            float wait = Random.Range(0.04f, 0.14f);
            t += wait;
            yield return new WaitForSeconds(wait);
        }
        SetMainPower(true);
    }

    IEnumerator Shake(float seconds, float amount)
    {
        var cam = player.cam.transform;
        var home = cam.localPosition;
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            cam.localPosition = home + Random.insideUnitSphere * amount;
            yield return null;
        }
        cam.localPosition = home;
    }

    void SetShutter(float y)
    {
        var p = shutter.position;
        p.y = y;
        shutter.position = p;
    }

    IEnumerator MoveShutter(float y, float seconds)
    {
        float from = shutter.position.y;
        var sound = Sfx.Loop("shutter", transform, 0.8f, false);
        float next = 0f;
        for (float t = 0; t < 1f; t += Time.deltaTime / seconds)
        {
            if (dying && Lives == 0) break;
            SetShutter(Mathf.Lerp(from, y, t));
            // The motor calls her to the way out. Only a thrown thing keeps her off it for a while.
            if (Now == Phase.FinalChase && !dying && Time.time > next) { next = Time.time + 1f; Monster.Hear(new Vector3(4.5f, 0f, 2.2f), 100f, false, true); }
            yield return null;
        }
        SetShutter(y);
        Destroy(sound.gameObject);
    }
}

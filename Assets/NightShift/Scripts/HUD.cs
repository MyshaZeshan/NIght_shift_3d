using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Everything drawn on screen during play. Builds its own canvas. Menus are in GameMenu.</summary>
public class HUD : MonoBehaviour
{
    public static HUD I { get; private set; }
    public static readonly Color Bone = new Color(0.93f, 0.91f, 0.85f), Dim = new Color(0.93f, 0.91f, 0.85f, 0.55f), Blood = new Color(0.72f, 0.08f, 0.06f);

    class Page { public string title, body, paper; }

    public Font Main { get; private set; }
    new Font print, hand;
    Transform play; // hidden behind menus
    CanvasGroup playGroup, goalGroup, promptGroup, statusGroup;
    RectTransform goal, promptBox;
    Text promptText, promptKey, goalHead, goalText, speech, noteTitle, noteBody, noteHint, padText, padTitle, centre, markerText;
    Image fade, red, reticle, ring, marker, stamina, staminaBack, speechBack;
    RawImage blood, paper;
    readonly Image[] cells = new Image[5];
    Text batteryText;
    readonly Image[] slots = new Image[Carry.PocketSize];
    readonly Text[] slotText = new Text[Carry.PocketSize];
    Text throwText, noiseText, livesText;
    readonly Image[] lives = new Image[GameDirector.MaxLives];
    GameObject notePanel, padPanel, slits;
    readonly List<Image> dots = new List<Image>();
    Interactable[] things = new Interactable[0];
    Interactable goalThing;
    Sprite ringSprite, dotSprite, diamondSprite;

    readonly List<Page> notebook = new List<Page>();
    int page, openedFrame;
    float speechUntil, fadeNow, fadeTarget, fadeSpeed = 1f, bloodLevel, redLevel, goalShown = -99f, nextScan;
    Action onNoteClosed, onCode;
    string code, typed;

    public bool NoteOpen => notePanel.activeSelf;
    public bool PadOpen => padPanel.activeSelf;
    /// <summary>True on the frame a panel opened or closed, so one key press is never used twice.</summary>
    public bool KeyUsed => Time.frameCount == openedFrame;
    public void UseKey() { openedFrame = Time.frameCount; }

    void Awake()
    {
        I = this;
        // These fonts ship with Windows 10 and 11. The last name in each list is the fallback.
        Main = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Arial" }, 32);
        print = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 32);
        hand = Font.CreateDynamicFontFromOSFont(new[] { "Ink Free", "Segoe Print", "Georgia" }, 32);
        ringSprite = Load("ring"); dotSprite = Load("dot"); diamondSprite = Load("diamond");

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        play = Box("Play", transform).transform;
        Stretch((RectTransform)play);
        playGroup = play.gameObject.AddComponent<CanvasGroup>();

        slits = Box("Slits", play);
        Stretch((RectTransform)slits.transform);
        for (int i = 0; i < 7; i++)
        {
            var bar = Img("Slat", slits.transform, new Color(0.008f, 0.008f, 0.01f));
            bar.rectTransform.anchorMin = new Vector2(0, i / 7f);
            bar.rectTransform.anchorMax = new Vector2(1, i / 7f + (i == 0 || i == 6 ? 0.143f : 0.075f));
            bar.rectTransform.offsetMin = bar.rectTransform.offsetMax = Vector2.zero;
        }
        slits.SetActive(false);

        blood = new GameObject("Blood", typeof(RectTransform)).AddComponent<RawImage>();
        blood.transform.SetParent(play, false);
        blood.raycastTarget = false;
        Stretch(blood.rectTransform);
        blood.texture = BloodTexture();
        red = Img("Red", play, Color.clear);
        Stretch(red.rectTransform);

        BuildCentre();
        BuildGoal();
        BuildStatus();

        speechBack = Img("Speech back", play, new Color(0.02f, 0.02f, 0.025f, 0.75f));
        Place(speechBack.rectTransform, 0.5f, 0, 0, 150, 1200, 74);
        speech = Txt("Speech", speechBack.transform, Main, 34, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0, 0, 1400, 140);

        BuildNote();
        BuildKeypad();

        fade = Img("Fade", transform, Color.black);
        Stretch(fade.rectTransform);
        centre = Txt("Centre", transform, Main, 44, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0, 0, 1400, 800);
        fadeNow = fadeTarget = 1f;

        gameObject.AddComponent<GameMenu>();
    }

    // =====================================================================
    //  Layout
    // =====================================================================
    void BuildCentre()
    {
        for (int i = 0; i < 8; i++)
        {
            var d = Img("Item dot", play, Bone, dotSprite);
            Place(d.rectTransform, 0, 0, 0, 0, 13, 13);
            d.enabled = false;
            dots.Add(d);
        }
        marker = Img("Goal marker", play, new Color(0.95f, 0.75f, 0.35f, 0.9f), diamondSprite);
        Place(marker.rectTransform, 0, 0, 0, 0, 30, 30);
        markerText = Txt("Distance", marker.transform, Main, 20, TextAnchor.MiddleCenter, 0.5f, 0, 0, -16, 120, 26);
        marker.gameObject.SetActive(false);

        reticle = Img("Reticle", play, new Color(1, 1, 1, 0.6f), dotSprite);
        Place(reticle.rectTransform, 0.5f, 0.5f, 0, 0, 7, 7);
        ring = Img("Ring", play, Bone, ringSprite);
        Place(ring.rectTransform, 0.5f, 0.5f, 0, 0, 34, 34);

        var box = Img("Prompt", play, new Color(0.02f, 0.02f, 0.025f, 0.85f));
        promptBox = box.rectTransform;
        Place(promptBox, 0.5f, 0.5f, 0, -88, 360, 62);
        promptGroup = box.gameObject.AddComponent<CanvasGroup>();
        var key = Img("Key", promptBox, Bone);
        Place(key.rectTransform, 0, 0.5f, 34, 0, 42, 42);
        promptKey = Txt("E", key.transform, Main, 28, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0, 0, 42, 42, new Color(0.06f, 0.06f, 0.06f), false);
        promptKey.text = "E"; // left click works too
        promptText = Txt("Text", promptBox, Main, 29, TextAnchor.MiddleLeft, 0, 0.5f, 520, 0, 900, 50);
    }

    void BuildGoal()
    {
        var back = new GameObject("Goal", typeof(RectTransform)).AddComponent<RawImage>();
        back.transform.SetParent(play, false);
        back.texture = Resources.Load<Texture2D>("UI/fade_left");
        back.raycastTarget = false;
        goal = back.rectTransform;
        var dark = Img("Dark", goal, new Color(0.02f, 0.02f, 0.025f, 0.72f));
        Stretch(dark.rectTransform);
        goal.pivot = new Vector2(0, 1);
        goal.anchorMin = goal.anchorMax = new Vector2(0, 1);
        goalGroup = back.gameObject.AddComponent<CanvasGroup>();
        var bar = Img("Bar", goal, Blood);
        bar.rectTransform.anchorMin = Vector2.zero;
        bar.rectTransform.anchorMax = new Vector2(0, 1);
        bar.rectTransform.pivot = new Vector2(0, 0.5f);
        bar.rectTransform.offsetMin = Vector2.zero;
        bar.rectTransform.offsetMax = new Vector2(7, 0);
        goalHead = Txt("Head", goal, Main, 21, TextAnchor.UpperLeft, 0, 1, 30, -14, 700, 30, new Color(0.9f, 0.32f, 0.26f));
        goalText = Txt("Text", goal, Main, 33, TextAnchor.UpperLeft, 0, 1, 30, -44, 800, 240);
        goalHead.rectTransform.pivot = goalText.rectTransform.pivot = new Vector2(0, 1);
        goal.gameObject.SetActive(false);
    }

    void BuildStatus()
    {
        var s = Box("Status", play);
        var r = (RectTransform)s.transform;
        Place(r, 0, 0, 190, 74, 280, 60);
        statusGroup = s.AddComponent<CanvasGroup>();
        var key = Img("Key", r, Bone);
        Place(key.rectTransform, 0, 0.5f, 22, 0, 36, 36);
        Txt("F", key.transform, Main, 24, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0, 0, 36, 36, new Color(0.06f, 0.06f, 0.06f), false).text = "F";
        var shell = Img("Battery", r, new Color(1, 1, 1, 0.8f));
        Place(shell.rectTransform, 0, 0.5f, 108, 0, 104, 36);
        var inner = Img("Inner", shell.transform, new Color(0.04f, 0.04f, 0.04f));
        Place(inner.rectTransform, 0.5f, 0.5f, 0, 0, 98, 30);
        var nub = Img("Nub", shell.transform, new Color(1, 1, 1, 0.8f));
        Place(nub.rectTransform, 1, 0.5f, 4, 0, 7, 16);
        for (int i = 0; i < 5; i++)
        {
            cells[i] = Img("Cell", inner.transform, Bone);
            Place(cells[i].rectTransform, 0, 0.5f, 12 + i * 18.5f, 0, 15, 22);
        }
        batteryText = Txt("Batteries", r, Main, 27, TextAnchor.MiddleLeft, 0, 0.5f, 225, 0, 100, 40);

        livesText = Txt("Lives", play, Main, 25, TextAnchor.MiddleRight, 1, 1, -(170 + lives.Length * 40), -62, 200, 36);
        for (int i = 0; i < lives.Length; i++)
        {
            lives[i] = Img("Life", play, Blood, dotSprite);
            Place(lives[i].rectTransform, 1, 1, -70 - (lives.Length - 1 - i) * 40, -62, 28, 28);
        }

        // What is left to throw, and how much noise the player is making.
        for (int i = 0; i < Carry.PocketSize; i++)
        {
            var slot = Img("Pocket", play, new Color(0.02f, 0.02f, 0.025f, 0.88f));
            Place(slot.rectTransform, 1, 0, -150 - (Carry.PocketSize - 1 - i) * 178, 90, 170, 64);
            slots[i] = slot;
            slotText[i] = Txt("Thing", slot.transform, Main, 27, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0, 0, 166, 60);
        }
        throwText = Txt("Throw hint", play, Main, 26, TextAnchor.MiddleRight, 1, 0, -325, 146, 520, 36, Bone);
        noiseText = Txt("Noise", play, Main, 27, TextAnchor.MiddleCenter, 0.5f, 0, 0, 84, 500, 32);

        staminaBack = Img("Stamina back", play, new Color(0, 0, 0, 0.5f));
        Place(staminaBack.rectTransform, 0.5f, 0, 0, 52, 364, 10);
        stamina = Img("Stamina", staminaBack.transform, Bone);
        Place(stamina.rectTransform, 0.5f, 0.5f, 0, 0, 360, 6);
    }

    void BuildNote()
    {
        var shade = Img("Note", play, new Color(0, 0, 0, 0.8f));
        Stretch(shade.rectTransform);
        notePanel = shade.gameObject;
        paper = new GameObject("Paper", typeof(RectTransform)).AddComponent<RawImage>();
        paper.transform.SetParent(notePanel.transform, false);
        paper.raycastTarget = false;
        Place(paper.rectTransform, 0.5f, 0.5f, 0, 24, 760, 940);
        paper.rectTransform.localRotation = Quaternion.Euler(0, 0, 1.1f);
        noteTitle = Txt("Title", paper.transform, Main, 40, TextAnchor.UpperLeft, 0.5f, 1, 0, 0, 600, 60, Color.black, false);
        noteBody = Txt("Body", paper.transform, Main, 30, TextAnchor.UpperLeft, 0.5f, 1, 0, 0, 600, 700, Color.black, false);
        noteTitle.rectTransform.pivot = noteBody.rectTransform.pivot = new Vector2(0.5f, 1);
        noteHint = Txt("Hint", notePanel.transform, Main, 25, TextAnchor.MiddleCenter, 0.5f, 0, 0, 34, 1200, 40, Dim);
        notePanel.SetActive(false);
    }

    void BuildKeypad()
    {
        var shade = Img("Keypad", play, new Color(0, 0, 0, 0.55f));
        Stretch(shade.rectTransform);
        padPanel = shade.gameObject;
        var body = Img("Body", padPanel.transform, new Color(0.1f, 0.11f, 0.12f));
        Place(body.rectTransform, 0.5f, 0.5f, 0, 0, 440, 640);
        padTitle = Txt("Title", body.transform, Main, 27, TextAnchor.MiddleCenter, 0.5f, 1, 0, -42, 420, 40);
        var screen = Img("Screen", body.transform, new Color(0.03f, 0.06f, 0.045f));
        Place(screen.rectTransform, 0.5f, 1, 0, -122, 370, 92);
        padText = Txt("Code", screen.transform, print, 62, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0, 0, 370, 92, new Color(0.45f, 1f, 0.6f), false);
        for (int i = 0; i < 10; i++)
        {
            int n = i == 9 ? 0 : i + 1, col = i == 9 ? 1 : i % 3, row = i == 9 ? 3 : i / 3;
            var b = Img("Button", body.transform, new Color(0.2f, 0.22f, 0.23f));
            padButtons.Add(b);
            Place(b.rectTransform, 0.5f, 1, (col - 1) * 122, -232 - row * 88, 110, 76);
            Txt("N", b.transform, Main, 38, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0, 0, 100, 70, Bone, false).text = n.ToString();
        }
        Txt("Hint", body.transform, Main, 22, TextAnchor.MiddleCenter, 0.5f, 0, 0, 34, 420, 40, Dim).text = "Number keys to type     Esc  step back";
        padPanel.SetActive(false);
    }

    // =====================================================================
    //  Every frame
    // =====================================================================
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fadeNow = Mathf.MoveTowards(fadeNow, fadeTarget, dt * fadeSpeed);
        fade.color = new Color(0, 0, 0, fadeNow);
        bloodLevel = Mathf.MoveTowards(bloodLevel, 0, Time.deltaTime * 0.12f);
        blood.color = new Color(1, 1, 1, bloodLevel);
        redLevel = Mathf.MoveTowards(redLevel, 0, Time.deltaTime * 0.6f);
        red.color = new Color(0.3f, 0, 0, redLevel);
        if (Time.time > speechUntil) speech.text = "";
        speechBack.enabled = speech.text.Length > 0;
        speechBack.rectTransform.sizeDelta = new Vector2(Mathf.Min(1500, speech.preferredWidth + 60), 70);

        var G = GameDirector.I;
        var p = G.player;
        bool running = G.Now != GameDirector.Phase.Title && G.Now != GameDirector.Phase.Ended;
        playGroup.alpha = GameMenu.I.Open ? 0f : 1f;
        bool clean = !running || p.Frozen;
        reticle.enabled = !clean;
        ring.enabled = !clean && promptGroup.alpha > 0.1f;

        staminaBack.gameObject.SetActive(running && p.Stamina < 0.99f);
        stamina.rectTransform.sizeDelta = new Vector2(360f * p.Stamina, 6);
        stamina.color = p.Stamina < 0.3f ? Blood : Bone;
        statusGroup.alpha = p.HasTorch && running ? p.TorchOn ? 1f : 0.5f : 0f;
        batteryText.text = p.Batteries == 0 ? "empty" : "x " + p.Batteries;
        bool low = p.Battery < 20f && p.Batteries <= 1;
        bool hunting = p.HasTorch && running;
        var pockets = p.carry.Pockets;
        livesText.text = hunting ? "LIVES" : "";
        for (int i = 0; i < lives.Length; i++)
        {
            lives[i].enabled = hunting;
            lives[i].color = i < G.Lives ? new Color(0.8f, 0.12f, 0.08f) : new Color(1f, 1f, 1f, 0.14f);
        }
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].gameObject.SetActive(hunting);
            slotText[i].text = i < pockets.Count ? p.carry.catalog.products[pockets[i]].label : "-";
            slotText[i].color = i == pockets.Count - 1 ? new Color(0.95f, 0.75f, 0.35f) : Bone;
        }
        throwText.text = !hunting ? "" : pockets.Count > 0 ? (Pad.Used ? "RT" : "Right click") + "   throw" : p.Batteries > 1 ? (Pad.Used ? "RT" : "Right click") + "   throw a battery" : p.Batteries == 1 ? (Pad.Used ? "RT" : "Right click") + "   throw your LAST battery" : "Nothing left to throw";
        throwText.color = hunting && pockets.Count == 0 && p.Batteries <= 1 ? new Color(0.9f, 0.32f, 0.26f) : Bone;
        noiseText.text = !hunting || p.Hidden || speech.text.Length > 0 ? "" : p.Noise > 10f ? "LOUD   heard from 14 m" : p.Noise > 0f ? "Footsteps   heard from 6 m" : "Silent";
        noiseText.color = p.Noise > 10f ? new Color(0.9f, 0.32f, 0.26f) : p.Noise > 0f ? Bone : Dim;
        for (int i = 0; i < 5; i++)
        {
            cells[i].enabled = p.Battery > i * 20f && (!low || Mathf.Repeat(Time.time, 0.8f) > 0.3f);
            cells[i].color = low ? Blood : Bone;
        }

        AnimateGoal(running);
        Markers(G, p, clean);

        var k = Keyboard.current;
        if (KeyUsed || GameMenu.I.Open) return;
        if (NoteOpen) NoteInput(k);
        else if (PadOpen) PadInput(k);
        else if (running && !p.Frozen)
        {
            if (Pressed(k, Key.Escape) || Pad.Pause) { UseKey(); GameMenu.I.OpenPause(); }
            if ((Pressed(k, Key.Tab) || Pad.Notes) && notebook.Count > 0) { page = notebook.Count - 1; ShowPage(); }
        }
    }

    /// <summary>New goals appear large in the middle, then settle in the corner.</summary>
    void AnimateGoal(bool running)
    {
        goal.gameObject.SetActive(running && goalText.text.Length > 0);
        float age = Time.time - goalShown;
        float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.3f, 3f, age));
        goal.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, settle);
        goal.anchoredPosition = Vector2.Lerp(new Vector2(120, -250), new Vector2(44, -44), settle);
        goalGroup.alpha = Mathf.Clamp01(age * 3f) * Mathf.Lerp(1f, 0.88f, settle);
        goal.sizeDelta = new Vector2(Mathf.Min(goalText.preferredWidth, 800) + 62, goalText.preferredHeight + 66);
    }

    /// <summary>Small dots on things you can use, and a diamond on the current goal.</summary>
    void Markers(GameDirector G, PlayerController p, bool clean)
    {
        if (Time.time > nextScan)
        {
            nextScan = Time.time + 0.4f;
            things = FindObjectsByType<Interactable>(FindObjectsInactive.Exclude);
        }
        int used = 0;
        if (!clean && !p.Hidden)
            foreach (var t in things)
            {
                if (t == null || !t.gameObject.activeInHierarchy || used >= dots.Count || t == goalThing) continue;
                var at = t.MarkerPoint;
                float d = Vector3.Distance(p.Eye, at);
                if (d > 4f || !OnScreen(p.cam, at, out var s)) continue;
                var text = G.PromptFor(t);
                if (text == null || !text.StartsWith("E ")) continue;
                if (Physics.Linecast(p.Eye, at, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<Interactable>() != t) continue;
                dots[used].enabled = true;
                dots[used].rectTransform.anchoredPosition = s;
                dots[used].color = new Color(Bone.r, Bone.g, Bone.b, Mathf.InverseLerp(4f, 2.5f, d) * 0.8f);
                used++;
            }
        for (int i = used; i < dots.Count; i++) dots[i].enabled = false;

        bool show = !clean && !p.Hidden && goalThing != null && goalThing.gameObject.activeInHierarchy;
        Vector2 gs = Vector2.zero;
        if (show && !OnScreen(p.cam, goalThing.MarkerPoint, out gs))
        {
            // Out of view: pin it to the edge of the screen, on the side to turn towards.
            var local = p.cam.transform.InverseTransformPoint(goalThing.MarkerPoint);
            var size = ((RectTransform)transform).rect.size;
            bool ahead = local.z > 0.2f;
            float x = ahead ? Mathf.Clamp(gs.x, 60f, size.x - 60f) : local.x >= 0f ? size.x - 60f : 60f;
            gs = new Vector2(x, ahead ? Mathf.Clamp(gs.y, 160f, size.y - 60f) : size.y * 0.5f);
        }
        marker.gameObject.SetActive(show);
        if (!show) return;
        marker.rectTransform.anchoredPosition = gs;
        float far = Vector3.Distance(p.Eye, goalThing.MarkerPoint);
        float a = far < 2.2f ? 0.25f : 0.65f + 0.3f * Mathf.Sin(Time.time * 3f);
        marker.color = new Color(0.95f, 0.75f, 0.35f, a);
        markerText.text = far > 3f ? Mathf.RoundToInt(far) + " m" : "";
    }

    bool OnScreen(Camera cam, Vector3 world, out Vector2 canvasPoint)
    {
        var v = cam.WorldToViewportPoint(world);
        var size = ((RectTransform)transform).rect.size;
        canvasPoint = new Vector2(v.x * size.x, v.y * size.y);
        return v.z > 0.2f && v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 0.98f;
    }

    // =====================================================================
    //  Simple setters
    // =====================================================================
    public void Prompt(string s)
    {
        promptGroup.alpha = s == null ? 0f : 1f;
        if (s == null) return;
        bool usable = s.StartsWith("E ");
        promptKey.transform.parent.gameObject.SetActive(usable);
        promptKey.text = Pad.Used ? "A" : "E";
        promptText.text = usable ? s.Substring(1).Trim() : s;
        promptText.color = usable ? Bone : new Color(0.9f, 0.62f, 0.5f);
        float left = usable ? 70f : 22f;
        promptText.rectTransform.anchoredPosition = new Vector2(left + 450f, 0);
        promptBox.sizeDelta = new Vector2(left + promptText.preferredWidth + 24f, 62);
    }

    public void Objective(string s, Interactable target = null, string head = "OBJECTIVE")
    {
        if (s != goalText.text && s.Length > 0) goalShown = Time.time;
        goalHead.text = head;
        goalText.text = s;
        goalThing = target;
    }

    public void Say(string s, float seconds = 4f) { speech.text = s; speechUntil = Time.time + seconds; }
    public void Centre(string s) { centre.text = s; }
    public void Slits(bool on) { slits.SetActive(on); }
    public void Splash(float bloodAmount, float redAmount) { bloodLevel = bloodAmount; redLevel = redAmount; }
    public void Fade(float target, float seconds)
    {
        fadeTarget = target;
        fadeSpeed = 1f / Mathf.Max(0.001f, seconds);
        if (seconds <= 0f) { fadeNow = target; fade.color = new Color(0, 0, 0, target); }
    }

    // =====================================================================
    //  Notes
    // =====================================================================
    public void ShowNote(string title, string body, bool keep, Action closed = null, string style = "letter")
    {
        var n = new Page { title = title, body = body, paper = style };
        if (keep && !notebook.Exists(x => x.title == title)) notebook.Add(n);
        onNoteClosed = closed;
        page = -1;
        OpenNote(n, (Pad.Used ? "A" : "E") + "   put it away" + (keep ? "          Tab   read it again any time" : ""));
        Sfx.Flat("paper", 0.8f);
    }

    void ShowPage()
    {
        onNoteClosed = null;
        OpenNote(notebook[page], "A / D   turn page   (" + (page + 1) + " of " + notebook.Count + ")          Tab   close");
        Sfx.Flat("paper", 0.5f);
    }

    void OpenNote(Page n, string hint)
    {
        bool receipt = n.paper == "receipt", poster = n.paper == "poster", log = n.paper == "log";
        paper.texture = Resources.Load<Texture2D>("UI/" + n.paper);
        paper.rectTransform.sizeDelta = receipt ? new Vector2(590, 940) : new Vector2(740, 950);
        var ink = log || n.paper == "letter" ? new Color(0.08f, 0.1f, 0.22f) : new Color(0.1f, 0.08f, 0.07f);
        noteTitle.font = noteBody.font = receipt ? print : poster ? Main : hand;
        noteTitle.fontSize = receipt ? 27 : poster ? 46 : 42;
        noteBody.fontSize = receipt ? 25 : poster ? 30 : 34;
        noteTitle.fontStyle = FontStyle.Bold;
        noteBody.fontStyle = receipt || poster ? FontStyle.Normal : FontStyle.Bold;
        noteTitle.alignment = receipt || poster ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
        noteBody.alignment = poster ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
        noteTitle.color = noteBody.color = ink;
        noteBody.lineSpacing = log ? 1.02f : 1f;
        float width = receipt ? 470 : log ? 560 : 600, top = poster ? -545 : receipt ? -64 : -62;
        noteTitle.rectTransform.sizeDelta = new Vector2(width, 70);
        noteBody.rectTransform.sizeDelta = new Vector2(width, 800);
        noteTitle.rectTransform.anchoredPosition = new Vector2(log ? 36 : 0, top);
        noteBody.rectTransform.anchoredPosition = new Vector2(log ? 36 : 0, top - 72);
        noteTitle.text = n.title;
        noteBody.text = n.body;
        if (n.paper == "order") noteTitle.text = noteBody.text = ""; // everything is printed on the form itself
        noteHint.text = hint;
        notePanel.SetActive(true);
        UseKey();
        Time.timeScale = 0f;
    }

    static bool Pressed(Keyboard k, Key key) => k != null && k[key].wasPressedThisFrame;

    void NoteInput(Keyboard k)
    {
        bool next = Pressed(k, Key.D) || Pad.NextPage || Pad.Nav.x > 0, back = Pressed(k, Key.A) || Pad.PrevPage || Pad.Nav.x < 0;
        if (page >= 0 && (next || back))
        {
            page = (page + (next ? 1 : notebook.Count - 1)) % notebook.Count;
            ShowPage();
        }
        else if (Pressed(k, Key.E) || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame || Pressed(k, Key.Escape) || Pressed(k, Key.Tab)
                 || Pad.Use || Pad.Back || Pad.Notes) CloseNote();
    }

    public void CloseNote()
    {
        notePanel.SetActive(false);
        UseKey();
        Time.timeScale = 1f;
        var a = onNoteClosed;
        onNoteClosed = null;
        a?.Invoke();
    }

    // =====================================================================
    //  Keypad. Time keeps running, so she can reach you while you type.
    // =====================================================================
    public void Keypad(string title, string correct, Action success)
    {
        padTitle.text = title;
        code = correct;
        typed = "";
        onCode = success;
        padPanel.SetActive(true);
        UseKey();
        GameDirector.I.player.Frozen = true;
        ShowTyped();
    }

    void PadInput(Keyboard k)
    {
        if (Pressed(k, Key.Escape) || Pad.Back) { CloseKeypad(); return; }
        if ((Pressed(k, Key.Backspace) || Pad.Erase) && typed.Length > 0) { typed = typed.Substring(0, typed.Length - 1); ShowTyped(); }
        for (int i = 0; i <= 9 && k != null; i++)
        {
            var top = k[i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1)];
            var side = k[Key.Numpad0 + i];
            if (top.wasPressedThisFrame || side.wasPressedThisFrame) { TypeDigit(i); return; }
        }
        // With a controller: move round the buttons, A presses one. The grid is 1 2 3 / 4 5 6 / 7 8 9 / 0.
        var nav = Pad.Nav;
        if (nav != Vector2Int.zero)
        {
            int col = padSel == 9 ? 1 : padSel % 3, row = padSel == 9 ? 3 : padSel / 3;
            col = Mathf.Clamp(col + nav.x, 0, 2);
            row = Mathf.Clamp(row - nav.y, 0, 3);
            padSel = row == 3 ? 9 : row * 3 + col;
            Sfx.Flat("click", 0.15f, 1.6f);
        }
        for (int i = 0; i < padButtons.Count; i++) padButtons[i].color = Pad.Used && i == padSel ? new Color(0.55f, 0.18f, 0.14f) : new Color(0.2f, 0.22f, 0.23f);
        if (Pad.Use) TypeDigit(padSel == 9 ? 0 : padSel + 1);
    }

    readonly List<Image> padButtons = new List<Image>();
    int padSel = 4;

    public void TypeDigit(int digit)
    {
        typed += digit;
        Sfx.Flat("beep", 0.25f, 1.2f);
        ShowTyped();
        if (typed.Length < code.Length) return;
        if (typed == code)
        {
            var a = onCode;
            CloseKeypad();
            a();
        }
        else
        {
            typed = "";
            padText.text = "<color=#ff5040>ERROR</color>";
            Sfx.Flat("deny", 0.6f);
            Monster.Hear(GameDirector.I.player.transform.position, 9f);
        }
    }

    public void CloseKeypad()
    {
        if (!PadOpen) return;
        padPanel.SetActive(false);
        UseKey();
        GameDirector.I.player.Frozen = false;
    }

    void ShowTyped() { padText.text = string.Join(" ", typed.PadRight(code.Length, '_').ToCharArray()); }

    // =====================================================================
    //  Building blocks, shared with GameMenu
    // =====================================================================
    public static Sprite Load(string name)
    {
        var t = Resources.Load<Texture2D>("UI/" + name);
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), Vector2.one / 2f);
    }

    static GameObject Box(string name, Transform parent)
    {
        var g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        return g;
    }

    public static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    public static void Place(RectTransform r, float ax, float ay, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = new Vector2(ax, ay);
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
    }

    public static Image Img(string name, Transform parent, Color c, Sprite s = null)
    {
        var i = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        i.transform.SetParent(parent, false);
        i.color = c;
        i.sprite = s;
        i.raycastTarget = false;
        return i;
    }

    public static Text Txt(string name, Transform parent, Font font, int size, TextAnchor align, float ax, float ay, float x, float y, float w, float h, Color? c = null, bool shadow = true)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = c ?? Bone;
        t.supportRichText = true;
        t.raycastTarget = false;
        Place(t.rectTransform, ax, ay, x, y, w, h);
        if (shadow)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.85f);
            s.effectDistance = new Vector2(2, -2);
        }
        return t;
    }

    static Texture2D BloodTexture()
    {
        const int w = 480, h = 270;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var rng = new System.Random(5);
        var a = new float[w, h];
        for (int d = 0; d < 260; d++)
        {
            // Spatter hugs the edges of the screen. A few drops run.
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f, reach = 0.78f + 0.5f * (float)rng.NextDouble();
            float cx = w / 2f + Mathf.Cos(ang) * reach * w / 2f, cy = h / 2f + Mathf.Sin(ang) * reach * h / 2f;
            float r = 2f + 30f * Mathf.Pow((float)rng.NextDouble(), 4f);
            float run = rng.NextDouble() < 0.16 ? rng.Next(20, 90) : 0;
            for (int y = Mathf.Max(0, (int)(cy - r * 1.3f - run)); y < Mathf.Min(h, cy + r * 1.3f); y++)
                for (int x = Mathf.Max(0, (int)(cx - r * 1.3f)); x < Mathf.Min(w, cx + r * 1.3f); x++)
                {
                    float wobble = 0.7f + 0.6f * Mathf.PerlinNoise(x * 0.11f + d, y * 0.11f);
                    float drop = wobble - new Vector2(x - cx, y - cy).magnitude / r;
                    float along = Mathf.Clamp01((cy - y) / (r + run));
                    float line = y < cy ? 1f - Mathf.Abs(x - cx) / Mathf.Lerp(Mathf.Min(r, 4f), 1.3f, along) : 0f;
                    a[x, y] = Mathf.Max(a[x, y], Mathf.Clamp01(Mathf.Max(drop, line) * 3f));
                }
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = a[x, y];
                tex.SetPixel(x, y, new Color(0.3f - 0.16f * v * Mathf.PerlinNoise(x * 0.03f, y * 0.03f), 0f, 0.005f, v * 0.94f));
            }
        tex.Apply();
        return tex;
    }
}

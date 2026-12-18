using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Title, pause, settings, controls and credits. Works with mouse or keyboard.</summary>
public class GameMenu : MonoBehaviour
{
    public static GameMenu I { get; private set; }
    public bool Open => panel.activeSelf;

    class Row { public string label; public Action act; public Func<string> value; public Action<int> change; public Text text; }

    GameObject panel;
    Text title, info, hint;
    Image line;
    readonly List<Row> rows = new List<Row>();
    int selected;
    bool fromTitle;
    Action begin;

    public static float Volume { get => PlayerPrefs.GetFloat("volume", 0.9f); set => PlayerPrefs.SetFloat("volume", value); }
    public static float Mouse01 { get => PlayerPrefs.GetFloat("mouse", 0.5f); set => PlayerPrefs.SetFloat("mouse", value); }
    public static float Bright { get => PlayerPrefs.GetFloat("bright", 0.5f); set => PlayerPrefs.SetFloat("bright", value); }

    void Awake()
    {
        I = this;
        var back = new GameObject("Menu", typeof(RectTransform)).AddComponent<RawImage>();
        back.transform.SetParent(transform, false);
        HUD.Stretch(back.rectTransform);
        back.texture = Resources.Load<Texture2D>("UI/fade_left");
        back.raycastTarget = false;
        panel = back.gameObject;
        title = HUD.Txt("Title", panel.transform, HUD.I.Main, 128, TextAnchor.MiddleLeft, 0, 1, 760, -210, 1300, 170);
        title.fontStyle = FontStyle.Bold;
        line = HUD.Img("Line", panel.transform, HUD.Blood);
        HUD.Place(line.rectTransform, 0, 1, 250, -305, 280, 6);
        info = HUD.Txt("Info", panel.transform, HUD.I.Main, 31, TextAnchor.UpperLeft, 0, 1, 710, -620, 1200, 560);
        hint = HUD.Txt("Hint", panel.transform, HUD.I.Main, 23, TextAnchor.MiddleLeft, 0, 0, 710, 56, 1200, 40, HUD.Dim);
        panel.SetActive(false);
        Apply();
    }

    void Apply()
    {
        AudioListener.volume = Volume;
        GameDirector.I?.ApplySettings();
        PlayerPrefs.Save();
    }

    // ---- Pages ----
    public void OpenTitle(Action start) { fromTitle = true; begin = start; Main(); }

    public void OpenPause()
    {
        fromTitle = false;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Main();
    }

    void Main()
    {
        Clear(fromTitle ? "NIGHT SHIFT" : "PAUSED", fromTitle ? "Contains gore and sudden loud scares.  Best with headphones." : "");
        if (fromTitle) Add("Start", () => { Close(); begin(); });
        else Add("Resume", Resume);
        Add("Settings", Settings);
        Add("Controls", Controls);
        Add("Credits", Credits);
        if (fromTitle) Add("Quit", Application.Quit);
        else Add("Quit to title", () => { Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex < 0 ? SceneManager.GetActiveScene().name : SceneManager.GetActiveScene().path); });
        Select(0);
    }

    void Settings()
    {
        Clear("SETTINGS", "Left and right arrows, or click, to change a value.");
        Slider("Volume", () => Volume, v => Volume = v);
        Slider("Mouse speed", () => Mouse01, v => Mouse01 = v);
        Slider("Brightness", () => Bright, v => Bright = v);
        Add("Back", Main);
        Select(0);
    }

    void Controls()
    {
        Clear("CONTROLS", "");
        info.text = "W A S D      Walk\nMouse         Look around\nShift           Run.  Fast, but she hears it from far away\n" +
                    "E or left click   Pick up, open, read, hide\nRight click    Throw.  She goes to the noise\nF                 Torch\nTab             Read your notes again\nEsc             Pause\nController    Sticks move and look.  LT run.  A use.  RT throw.  Y torch.  View notes.  Menu pause\n\n" +
                    "She is blind.  She hears walking from 6 metres, running from 14\nand thrown things from 18.  The longer you run, the faster she gets.\nOnly a thrown thing stops a chase.  You have 3 lives." +
                    "\nYou can carry 3 things.  After that you throw your batteries.";
        Add("Back", Main);
        Select(0);
    }

    void Credits()
    {
        Clear("CREDITS", "");
        info.text = "Ghost based on \"Ghost Girl Slendrina\" by DemonKun\nsketchfab.com/demonkun222\nUsed under CC BY 4.0, creativecommons.org/licenses/by/4.0\nShape, texture, scale and movement were changed for this game.";
        Add("Back", Main);
        Select(0);
    }

    void Resume()
    {
        Close();
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void Close()
    {
        panel.SetActive(false);
        HUD.I.UseKey();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // ---- Rows ----
    void Clear(string heading, string foot)
    {
        foreach (var r in rows) Destroy(r.text.gameObject);
        rows.Clear();
        title.text = heading;
        info.text = "";
        hint.text = foot;
        panel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        HUD.I.UseKey();
    }

    void Slider(string label, Func<float> get, Action<float> set)
    {
        Add(label, null);
        var r = rows[rows.Count - 1];
        r.value = () => new string('|', Mathf.RoundToInt(get() * 20)).PadRight(20, '.') + "   " + Mathf.RoundToInt(get() * 100);
        r.change = d => { set(Mathf.Clamp01(Mathf.Round((get() + d * 0.05f) * 20f) / 20f)); Apply(); };
    }

    void Add(string label, Action act)
    {
        bool low = title.text == "CONTROLS" || title.text == "CREDITS";
        var t = HUD.Txt(label, panel.transform, HUD.I.Main, 44, TextAnchor.MiddleLeft, 0, 1, 560, (low ? -830 : -410) - rows.Count * 74, 900, 66);
        rows.Add(new Row { label = label, act = act, text = t });
    }

    void Select(int i) { selected = (i + rows.Count) % rows.Count; Sfx.Flat("click", 0.25f, 1.4f); }

    void Update()
    {
        if (!Open) return;
        // The title lettering dies for an instant now and then, like a bad tube.
        title.color = Mathf.PerlinNoise(Time.unscaledTime * 6f, 0) > 0.74f ? new Color(0.4f, 0.1f, 0.08f) : HUD.Bone;
        for (int i = 0; i < rows.Count; i++)
        {
            bool on = i == selected;
            rows[i].text.text = (on ? "<color=#c8281e>|</color>  " : "    ") + rows[i].label + (rows[i].value != null ? "      <size=32>" + rows[i].value() + "</size>" : "");
            rows[i].text.color = on ? HUD.Bone : HUD.Dim;
        }
        if (HUD.I.KeyUsed) return;

        var k = Keyboard.current;
        var m = Mouse.current;
        // Controller: up and down to choose, left and right to change a value, A to pick, B to go back.
        var nav = Pad.Nav;
        if (nav.y != 0) Select(selected - nav.y);
        if (nav.x != 0) rows[selected].change?.Invoke(nav.x);
        if (Pad.Use) { rows[selected].act?.Invoke(); return; }
        if (Pad.Back || Pad.Pause && title.text == "PAUSED")
        {
            if (title.text == "PAUSED") Resume();
            else if (title.text != "NIGHT SHIFT") Main();
            return;
        }
        if (k != null)
        {
            if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) Select(selected + 1);
            if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) Select(selected - 1);
            int d = (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame ? 1 : 0) - (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame ? 1 : 0);
            if (d != 0) rows[selected].change?.Invoke(d);
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame) { rows[selected].act?.Invoke(); return; }
            if (k.escapeKey.wasPressedThisFrame)
            {
                if (title.text == "PAUSED") Resume();
                else if (title.text != "NIGHT SHIFT") Main();
                return;
            }
        }
        if (m == null) return;
        bool moved = m.delta.ReadValue().sqrMagnitude > 0.1f, click = m.leftButton.wasPressedThisFrame;
        if (!moved && !click) return;
        for (int i = 0; i < rows.Count; i++)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rows[i].text.rectTransform, m.position.ReadValue(), null, out var local)
                || !rows[i].text.rectTransform.rect.Contains(local)) continue;
            if (i != selected) Select(i);
            if (!click) return;
            if (rows[i].change != null) rows[i].change(local.x > -60 ? 1 : -1);
            else rows[i].act?.Invoke();
            return;
        }
    }
}

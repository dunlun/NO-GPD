using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NuclearOption.UIStyleSystem;

// Use the local targeting display's own layout and unit preferences.
internal sealed class PointMonitor
{
    TargetScreenUI ui;
    TargetCam source;
    readonly System.Collections.Generic.List<Image> boxes = new System.Collections.Generic.List<Image>();
    Camera view;
    Vector3 scale;
    float refresh;
    string label;
    bool observing, ended;
    readonly System.Reflection.MethodInfo toggle;
    readonly System.Action<string> log;
    bool waiting;

    public PointMonitor(System.Action<string> log)
    {
        this.log = log;
        toggle = AccessTools.Method(typeof(TargetScreenUI), "ToggleInfoDisplay");
    }

    public static Color SelectionColor()
    {
        var theme = ThemeManager.Active;
        return theme && theme.ColorTheme ? theme.ColorTheme.HudUnitSelected : Color.green;
    }

    T Field<T>(string name)
    {
        return (T)AccessTools.Field(typeof(TargetScreenUI), name).GetValue(ui);
    }

    void Text(string field, string value)
    {
        var text = Field<TextMeshProUGUI>(field);
        if (text) text.text = value;
    }

    public void Close()
    {
        foreach (var box in boxes) if (box)
        {
            box.gameObject.SetActive(false);
            Object.Destroy(box.gameObject);
        }
        boxes.Clear();
        view = null;
        var previous = ui;
        ui = null;
        source = null;
        label = null;
        if (previous && previous.isActiveAndEnabled && toggle != null && (!CombatHUD.i || !CombatHUD.i.HasTargets))
            toggle.Invoke(previous, new object[] { false });
    }

    public void Show(Aircraft aircraft, GlobalPosition point, string id, Points<GlobalPosition> points,
        ImpactWatch<Missile,GlobalPosition>.Shot shot)
    {
        var cam = aircraft.targetCam;
        if (cam != source || !ui)
        {
            Close();
            source = cam;
            ui = (TargetScreenUI)AccessTools.Field(typeof(TargetCam), "targetScreenUI").GetValue(cam);
            if (!ui)
            {
                if (!waiting) log("EOTS: waiting for TargetScreenUI");
                waiting = true;
                return;
            }
        }
        int count = points.Remaining;
        if (!view || boxes.Count < count)
        {
            view = Field<Camera>("cam");
            scale = Field<Vector3>("scaleVector");
            var parent = Field<Transform>("bottomLeft");
            if (!view || !parent) return;
            var template = Field<GameObject>("targetLockBox");
            var rect = template ? template.transform as RectTransform : null;
            var size = rect && rect.sizeDelta.x > 0 && rect.sizeDelta.y > 0
                ? rect.sizeDelta : new Vector2(42,42);
            var sprite = Field<Sprite>("targetBoxSprite");
            while (boxes.Count < count)
            {
                var go = new GameObject("GPD lock", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var box = go.GetComponent<Image>();
                boxes.Add(box);
                go.layer = parent.gameObject.layer;
                box.transform.SetParent(parent, false);
                box.sprite = sprite;
                box.raycastTarget = false;
                box.rectTransform.sizeDelta = size;
                box.enabled = sprite != null;
            }
            log("EOTS: bound " + id + ", lock sprite=" + (sprite != null) + ", canvas active=" +
                parent.gameObject.activeInHierarchy);
        }
        for (int i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            if (i >= count) { box.gameObject.SetActive(false); continue; }
            var location = points.Selection(i);
            Vector3 pixel = view.WorldToScreenPoint(location.ToLocalPosition());
            box.transform.localPosition = Vector3.Scale(pixel, scale);
            box.gameObject.SetActive(pixel.z > 0);
        }
        bool hidden = !Field<bool>("displayingInfo");
        bool impact = shot != null && shot.Ended;
        if (!hidden && label == id && observing == (shot != null) && ended == impact && Time.time < refresh) return;
        if (hidden) toggle.Invoke(ui, new object[] { true });
        var noLock = Field<TextMeshProUGUI>("noLock");
        if (noLock && noLock.gameObject.activeSelf) noLock.gameObject.SetActive(false);
        refresh = Time.time + .15f;
        label = id;
        observing = shot != null;
        ended = impact;
        var tint = Color.Lerp(SelectionColor(), new Color(.69f,1f,.79f), .88f);
        foreach (var box in boxes) box.color = tint;
        Vector3 offset = point.ToLocalPosition() - aircraft.transform.position;
        Text("typeText", count > 1 ? id : "POINT " + id);
        Field<TextMeshProUGUI>("typeText").color = Color.white;
        Text("pilotText", "");
        Text("distance", "RNG " + UnitConverter.DistanceReading(cam.GetDist()));
        Text("heading", "BRG " + Readout.Bearing(offset.x, offset.z));
        Text("altitude", "ALT " + UnitConverter.AltitudeReading(point.y));
        Text("rel_altitude", "REL " + UnitConverter.AltitudeReading(offset.y));
        Text("gridText", "GRID: " + cam.GetGrid());
        Text("magText", "Mag x" + cam.GetMag().ToString("F1"));
        Text("modeText", cam.UsingIR() ? "MODE: IR" : "MODE: COLOR");
        var mount = cam.GetCamMount();
        if (mount)
        {
            float angle = mount.localEulerAngles.y;
            Text("bearingText", angle.ToString("F0") + "\u00b0");
            Field<Image>("bearingImg").rectTransform.localEulerAngles = new Vector3(0,0,-angle);
        }
        if (impact)
        {
            Text("speed", "DETONATION");
            Text("rel_speed", "ERR " + shot.Offset.ToString("F1") + " m");
            return;
        }
        Unit tracked = shot == null ? (Unit)aircraft : shot.Object;
        if (!tracked || !tracked.rb) { Text("speed",""); Text("rel_speed",""); return; }
        Vector3 delta = point.ToLocalPosition() - tracked.transform.position;
        Vector3 velocity = tracked.rb.linearVelocity;
        if (!observing) { delta.y = 0; velocity.y = 0; }
        float closing = Vector3.Dot(delta.normalized, velocity);
        Text("speed", (observing ? "BOMB " : "A/C ") + UnitConverter.SpeedReading(velocity.magnitude));
        Text("rel_speed", "ETA " + Readout.Eta(delta.magnitude, closing));
    }
}

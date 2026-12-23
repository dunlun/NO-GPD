using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using HarmonyLib;

#if ARYX
[BepInDependency("AryxWeaponryExpansion", BepInDependency.DependencyFlags.HardDependency)]
#endif
#if CNO
[BepInDependency("com.cnoevil.nuclearoption.overhaul", BepInDependency.DependencyFlags.HardDependency)]
#endif
[BepInPlugin("local.no.gpd", "Ground Point Designator", "0.2.0")]
public sealed class GroundPointDesignator : BaseUnityPlugin
{
    readonly Points<GlobalPosition> points = new Points<GlobalPosition>();
    ConfigEntry<KeyCode> place, cycle, remove, toggle;
    static GroundPointDesignator instance;
    Harmony harmony;
    Aircraft aircraft;
    string notice;
    float expiry;

    void Awake()
    {
        Logger.LogInfo("NO-GPD profile: " + Profile.Name);
        place = Config.Bind("Keys", "Place", KeyCode.G, "Shift to append, otherwise replace.");
        cycle = Config.Bind("Keys", "Cycle", KeyCode.RightBracket, "Select next point.");
        remove = Config.Bind("Keys", "Remove", KeyCode.Backspace, "Ctrl to clear all.");
        toggle = Config.Bind("Keys", "PointDelivery", KeyCode.F7, "Start or cancel one pass through all points.");
        try
        {
            harmony = new Harmony("local.no.gpd");
            harmony.Patch(AccessTools.Method(typeof(OpticalSeekerBomb), "Initialize",
                new System.Type[] { typeof(Unit), typeof(GlobalPosition) }),
                postfix: new HarmonyMethod(typeof(GroundPointDesignator), "AfterInitialize"));
            instance = this;
            Logger.LogInfo("Single-player optical bomb hook ready");
        }
        catch (System.Exception ex)
        {
            Logger.LogError("Point delivery unavailable: " + ex);
        }
    }

    void OnDestroy()
    {
        instance = null;
        if (harmony != null) harmony.UnpatchSelf();
    }

    static bool InSoloFlight()
    {
        return GameManager.gameState == GameState.SinglePlayer &&
            GameManager.gameResolution == GameResolution.Ongoing;
    }

    void Notify(string message)
    {
        notice = "GPD: " + message;
        expiry = Time.unscaledTime + 3;
        Logger.LogInfo(notice);
    }

    void ToggleDelivery()
    {
        if (points.Remaining > 0) { points.Cancel(); Notify("Queue cancelled"); return; }
        if (!instance) { Notify("Hook unavailable"); return; }
        if (!InSoloFlight()) { Notify("Single-player only"); return; }
        if (points.Count == 0) { Notify("Place points first"); return; }
        var def = aircraft.definition;
        if (!def || !Compatibility.IsRevoker(def.code, def.unitName, aircraft.unitName))
        {
            Logger.LogWarning("Aircraft identifiers: " + aircraft.unitName + (def ? " / " + def.code + " / " + def.unitName : ""));
            Notify("FS-12 required");
            return;
        }
        points.Begin();
        Notify("PAB-80LR queue started");
    }

    // The base seeker has already initialized its fallback position. Leave native
    // target acquisition, release checks, flight physics and ammunition intact.
    static void AfterInitialize(Unit target, Missile ___missile,
        ref GlobalPosition ___knownPos, ref Vector3 ___knownVel)
    {
        var self = instance;
        if (!self || self.points.Remaining == 0 || !InSoloFlight() || !___missile) return;
        Aircraft local;
        if (!GameManager.GetLocalAircraft(out local) || !local || local.disabled ||
            local != self.aircraft || ___missile.owner != local) return;
        if (target || ___missile.targetID.IsValid)
        {
            self.points.Cancel();
            self.Notify("Native target: queue cancelled");
            return;
        }
        var info = ___missile.GetWeaponInfo();
        if (!info || info.nuclear || !Compatibility.IsPab80(info.shortName, info.weaponName))
        {
            if (info) self.Logger.LogWarning("Skipped weapon: " + info.shortName + " / " + info.weaponName);
            self.Notify("Requires PAB-80LR");
            return;
        }
        int number = self.points.Active + 1;
        GlobalPosition destination;
        if (!self.points.TryAssign(out destination)) return;
        ___knownPos = destination;
        ___knownVel = Vector3.zero;
        self.Notify("Assigned G" + number.ToString("00") + " / " + self.points.Remaining + " left");
    }

    Camera Cockpit()
    {
        var manager = CameraStateManager.i;
        return manager && manager.currentState == manager.cockpitState &&
            manager.followingUnit == aircraft ? manager.mainCamera : null;
    }

    void LateUpdate()
    {
        if (!InSoloFlight()) points.Cancel();
        Aircraft current;
        if (!GameManager.GetLocalAircraft(out current) || !current || current.disabled)
            current = null;
        if (!ReferenceEquals(current, aircraft))
        {
            points.Clear();
            notice = null;
            aircraft = current;
        }
        if (!aircraft || !DynamicMap.i || Time.timeScale <= 0 ||
            (!DynamicMap.mapMaximized && !Cockpit())) return;
        if (UnityEngine.EventSystems.EventSystem.current &&
            UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject)
        {
            var selected = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
            if (selected.GetComponentInParent<UnityEngine.UI.InputField>() ||
                selected.GetComponentInParent<TMPro.TMP_InputField>()) return;
        }
        if (Input.GetKeyDown(toggle.Value)) ToggleDelivery();
        else if (Input.GetKeyDown(remove.Value))
        {
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) points.Clear();
            else points.RemoveActive();
        }
        else if (Input.GetKeyDown(cycle.Value)) points.Next();
        else if (Input.GetKeyDown(place.Value))
        {
            GlobalPosition point;
            if (!Pick(out point))
            {
                Notify("No ground point");
                return;
            }
            notice = null;
            points.Place(point, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }
    }

    bool Pick(out GlobalPosition point)
    {
        point = default(GlobalPosition);
        RaycastHit hit;
        if (DynamicMap.mapMaximized)
        {
            GlobalPosition cursor;
            if (!DynamicMap.i.TryGetCursorCoordinates(out cursor) ||
                !PathfindingAgent.RaycastTerrain(cursor, out hit)) return false;
        }
        else
        {
            Camera cam = Cockpit();
            if (!cam || !Physics.Raycast(cam.ViewportPointToRay(new Vector3(.5f,.5f,0)),
                out hit, Mathf.Infinity, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)) return false;
        }
        point = hit.point.ToGlobalPosition();
        return true;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !aircraft || !DynamicMap.i) return;
        var map = DynamicMap.i;
        Camera cam = Cockpit();
        if (DynamicMap.mapMaximized ? (!map.mapImage || map.mapDimension <= 0) : !cam) return;
        Color old = GUI.color;
        GUI.color = Color.cyan;
        if (notice != null && Time.unscaledTime < expiry)
            GUI.Box(new Rect(20, 70, 270, 26), notice);
        if (points.Remaining > 0)
            GUI.Box(new Rect(20, 100, 270, 26), "GPD  |  NEXT G" + (points.Active + 1).ToString("00") +
                "  |  " + points.Remaining + " LEFT");
        for (int i = 0; i < points.Count; i++)
        {
            GlobalPosition p = points[i];
            Vector3 screen;
            if (DynamicMap.mapMaximized)
            {
                // Inverse of DynamicMap.GetCursorCoordinates, including zoom and pan.
                Transform image = map.mapImage.transform;
                screen = image.position + new Vector3(p.x, p.z, 0) *
                    (900f * image.lossyScale.x / map.mapDimension);
            }
            else
            {
                screen = cam.WorldToScreenPoint(p.ToLocalPosition());
                if (screen.z <= 0) continue;
            }
            GUI.color = points.Active == i ? Color.yellow : Color.cyan;
            float y = Screen.height - screen.y;
            GUI.DrawTexture(new Rect(screen.x-5,y-1,10,2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(screen.x-1,y-5,2,10), Texture2D.whiteTexture);
            GUI.Box(new Rect(screen.x+7,y-11,44,22), "G" + (i+1).ToString("00"));
        }
        GUI.color = old;
    }
}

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
[BepInPlugin("local.no.gpd", "Ground Point Designator", "0.3.0")]
public sealed class GroundPointDesignator : BaseUnityPlugin
{
    readonly Points<GlobalPosition> points = new Points<GlobalPosition>();
    ConfigEntry<KeyCode> place, cycle, remove;
    static GroundPointDesignator instance;
    Harmony harmony;
    Aircraft aircraft;
    string notice;
    float expiry;
    bool heldSelect;
    readonly ImpactWatch<Missile, GlobalPosition> watch = new ImpactWatch<Missile, GlobalPosition>();
    TargetCam directing;
    GlobalPosition cameraPoint;
    string cameraLabel;
    readonly string[] results = new string[4];
    readonly float[] resultExpiry = new float[4];
    bool cameraFailed;

    void Awake()
    {
        Logger.LogInfo("NO-GPD profile: " + Profile.Name);
        place = Config.Bind("Keys", "Place", KeyCode.G, "Place one unselected marker per press.");
        cycle = Config.Bind("Keys", "Cycle", KeyCode.RightBracket, "Cancel selection and focus next marker for editing.");
        remove = Config.Bind("Keys", "Remove", KeyCode.Backspace, "Ctrl to clear all.");
        try
        {
            harmony = new Harmony("local.no.gpd");
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Missile), "LocalStart"),
                postfix: Hook("AfterLocalStart"));
            harmony.Patch(AccessTools.Method(typeof(CombatHUD), "TargetSelect"),
                prefix: Hook("BeforeSelect"), postfix: Hook("AfterCockpitSelect"));
            harmony.Patch(AccessTools.Method(typeof(DynamicMap), "SelectFromMap"),
                prefix: Hook("BeforeSelect"), postfix: Hook("AfterMapSelect"));
            harmony.Patch(AccessTools.Method(typeof(CombatHUD), "DeselectAll"),
                postfix: Hook("CancelSelection"));
            harmony.Patch(AccessTools.Method(typeof(CombatHUD), "DeselectLast"),
                prefix: Hook("DeselectLast"));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(TargetCam), "GetPositionAndSize"),
                prefix: Hook("PointFrame"));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Missile), "Detonate"),
                prefix: Hook("BeforeDetonation"));
            instance = this;
            Logger.LogInfo("Native Select, target camera and single-player release hooks ready");
        }
        catch (System.Exception ex)
        {
            Logger.LogError("Point delivery unavailable: " + ex);
        }
    }

    static HarmonyMethod Hook(string method)
    {
        return new HarmonyMethod(typeof(GroundPointDesignator), method);
    }

    static void BeforeSelect(out bool __state)
    {
        __state = CombatHUD.i && !CombatHUD.i.HasTargets;
    }

    static void CancelSelection()
    {
        if (instance) instance.points.Cancel();
    }

    static void DeselectLast()
    {
        if (instance) instance.points.DeselectLast();
    }

    static void AfterCockpitSelect(bool paint, bool __state)
    {
        if (!instance) return;
        bool held = instance.heldSelect;
        instance.heldSelect = paint;
        if (paint || held || DynamicMap.mapMaximized) return;
        instance.SelectGround(__state, false);
    }

    static void AfterMapSelect(bool __state)
    {
        if (instance && DynamicMap.mapMaximized) instance.SelectGround(__state, true);
    }

    void SelectGround(bool wasEmpty, bool map)
    {
        if (CombatHUD.i && CombatHUD.i.HasTargets) { points.Cancel(); return; }
        if (!InSoloFlight() || !aircraft || aircraft.disabled || !DynamicMap.i || !CombatHUD.i ||
            Time.timeScale <= 0 || !wasEmpty || TextFocused()) return;
        var def = aircraft.definition;
        if (!def || !Compatibility.IsRevoker(def.code, def.unitName, aircraft.unitName)) return;
        Camera camera = Cockpit();
        if (map ? (!DynamicMap.i.mapImage || DynamicMap.i.mapDimension <= 0 ||
            !DynamicMap.i.IsCursorInMapRectangle()) : !camera) return;
        Vector3 cursor = map ? Input.mousePosition : Sight();
        int nearest = -1;
        float distance = 16f * 16f;
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 marker = Project(points[i], map, camera);
            if (!map && marker.z <= 0) continue;
            float d = ((Vector2)(marker - cursor)).sqrMagnitude;
            if (d >= distance) continue;
            nearest = i;
            distance = d;
        }
        if (nearest < 0) return;
        points.Toggle(nearest);
        Notify((points.Selected(nearest) ? "Selected G" : "Deselected G") +
            points.Number(nearest).ToString("00"));
    }

    Vector3 Sight()
    {
        if (CombatHUD.i && CombatHUD.i.targetDesignator)
            return CombatHUD.i.targetDesignator.transform.position;
        return new Vector3(Screen.width * .5f, Screen.height * .5f, 0);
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

    // The base seeker has already initialized its fallback position. Leave native
    // target acquisition, release checks, flight physics and ammunition intact.
    static void AfterLocalStart(Missile __instance, MissileSeeker ___seeker, Unit ___target)
    {
        var self = instance;
        if (!self || self.points.Remaining == 0 || !InSoloFlight() || !__instance) return;
        try { self.Assign(__instance, ___seeker, ___target); }
        catch (System.Exception ex) { self.Logger.LogError("Release hook: " + ex); }
    }

    void Assign(Missile missile, MissileSeeker seeker, Unit target)
    {
        if (!missile.owner)
        {
            Logger.LogWarning("Release skipped: missing owner; seeker=" + (seeker ? seeker.GetType().Name : "none"));
            return;
        }
        Aircraft local;
        if (!GameManager.GetLocalAircraft(out local) || !local || local.disabled ||
            local != aircraft || missile.owner != local) return;
        var info = missile.GetWeaponInfo();
        Logger.LogInfo("Local release: " + (info ? info.shortName + " / " + info.weaponName : "no WeaponInfo")
            + "; seeker=" + (seeker ? seeker.GetType().Name : "none"));
        if (!info || info.nuclear || !Compatibility.IsPab80(info.shortName, info.weaponName))
        {
            Notify("Requires PAB-80LR");
            return;
        }
        if (target || missile.targetID.IsValid)
        {
            points.Cancel();
            Notify("Native target: queue cancelled");
            return;
        }
        if (!(seeker is OpticalSeeker) && !(seeker is OpticalSeekerBomb))
        {
            Notify("Unsupported seeker");
            return;
        }
        int number = points.Number(points.Active);
        GlobalPosition destination = points[points.Active];
        var type = seeker.GetType();
        AccessTools.Field(type, "knownPos").SetValue(seeker, destination);
        AccessTools.Field(type, "knownVel").SetValue(seeker, Vector3.zero);
        missile.SetAimpoint(destination, Vector3.zero);
        watch.Add(missile, number, destination, Time.time);
        points.ConfirmAssignment();
        Notify("Assigned G" + number.ToString("00") + " / " + points.Remaining + " left");
    }

    static void BeforeDetonation(Missile __instance, bool hitTerrain, bool hitArmor)
    {
        var self = instance;
        if (!self || self.watch.First == null || !__instance || __instance.disabled || !InSoloFlight()) return;
        var shot = self.watch.End(__instance, Time.time);
        if (shot == null) return;
        float distance = (__instance.transform.position.ToGlobalPosition() - shot.Point).magnitude;
        string kind = hitTerrain ? "Terrain" : hitArmor ? "Armor" : "Detonation";
        for (int i = self.results.Length - 1; i > 0; i--)
        {
            self.results[i] = self.results[i - 1];
            self.resultExpiry[i] = self.resultExpiry[i - 1];
        }
        self.results[0] = "G" + shot.Number.ToString("00") + "  " + kind + "  |  " +
            distance.ToString("0.0") + " m from point";
        self.resultExpiry[0] = Time.time + 8f;
        self.Logger.LogInfo(self.results[0]);
    }

    // Override framing only inside our own call and only for an empty native list.
    static bool PointFrame(TargetCam __instance, System.Collections.Generic.List<Unit> targets,
        ref GlobalPosition position, ref float size)
    {
        var self = instance;
        if (!self || !ReferenceEquals(__instance, self.directing) || targets.Count != 0) return true;
        position = self.cameraPoint;
        size = 90f;
        return false;
    }

    void UpdateObservation()
    {
        cameraLabel = null;
        if (!aircraft || !InSoloFlight())
        {
            watch.Clear();
            return;
        }
        watch.Expire(Time.time, m => !m || m.disabled);
        if (cameraFailed || !instance || !aircraft.targetCam || aircraft.gearDeployed ||
            !CombatHUD.i || CombatHUD.i.HasTargets) return;
        int number;
        if (points.Remaining > 0)
        {
            cameraPoint = points[points.Active];
            number = points.Number(points.Active);
        }
        else
        {
            var shot = watch.First;
            if (shot == null) return;
            cameraPoint = shot.Point;
            number = shot.Number;
        }
        directing = aircraft.targetCam;
        try
        {
            directing.SetTargetCam();
            cameraLabel = "CAM G" + number.ToString("00");
        }
        catch (System.Exception ex)
        {
            cameraFailed = true;
            Logger.LogError("Point camera disabled for this aircraft: " + ex);
        }
        finally { directing = null; }
    }

    Camera Cockpit()
    {
        var manager = CameraStateManager.i;
        return manager && manager.currentState == manager.cockpitState &&
            manager.followingUnit == aircraft ? manager.mainCamera : null;
    }

    static bool TextFocused()
    {
        var events = UnityEngine.EventSystems.EventSystem.current;
        var selected = events ? events.currentSelectedGameObject : null;
        return selected && (selected.GetComponentInParent<UnityEngine.UI.InputField>() ||
            selected.GetComponentInParent<TMPro.TMP_InputField>());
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
            watch.Clear();
            cameraFailed = false;
            System.Array.Clear(results, 0, results.Length);
            notice = null;
            aircraft = current;
        }
        UpdateObservation();
        if (!aircraft || !DynamicMap.i || Time.timeScale <= 0 ||
            (!DynamicMap.mapMaximized && !Cockpit())) return;
        if (TextFocused()) return;
        if (Input.GetKeyDown(remove.Value))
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
            points.Place(point);
            Notify("Placed G" + points.Number(points.Count - 1).ToString("00"));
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
            if (!cam || !Physics.Raycast(cam.ScreenPointToRay(Sight()),
                out hit, Mathf.Infinity, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)) return false;
        }
        point = hit.point.ToGlobalPosition();
        return true;
    }

    static Vector3 Project(GlobalPosition point, bool onMap, Camera cam)
    {
        if (!onMap) return cam.WorldToScreenPoint(point.ToLocalPosition());
        var map = DynamicMap.i;
        Transform image = map.mapImage.transform;
        return image.position + new Vector3(point.x, point.z, 0) *
            (900f * image.lossyScale.x / map.mapDimension);
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !aircraft || !DynamicMap.i) return;
        var map = DynamicMap.i;
        Camera cam = Cockpit();
        if (DynamicMap.mapMaximized ? (!map.mapImage || map.mapDimension <= 0) : !cam) return;
        Color old = GUI.color;
        GUI.color = Color.cyan;
        if (cameraLabel != null) GUI.Box(new Rect(20, 130, 120, 26), cameraLabel);
        for (int i = 0; i < results.Length; i++)
            if (results[i] != null && Time.time < resultExpiry[i])
                GUI.Box(new Rect(20, 160 + i * 28, 320, 26), results[i]);
        if (notice != null && Time.unscaledTime < expiry)
            GUI.Box(new Rect(20, 70, 270, 26), notice);
        if (points.Remaining > 0)
            GUI.Box(new Rect(20, 100, 270, 26), "GPD  |  NEXT G" + points.Number(points.Active).ToString("00") +
                "  |  " + points.Remaining + " LEFT");
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 screen = Project(points[i], DynamicMap.mapMaximized, cam);
            if (!DynamicMap.mapMaximized && screen.z <= 0) continue;
            GUI.color = points.Selected(i) ? (points.Active == i ? Color.yellow : Color.green) : Color.cyan;
            float y = Screen.height - screen.y;
            GUI.DrawTexture(new Rect(screen.x-5,y-1,10,2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(screen.x-1,y-5,2,10), Texture2D.whiteTexture);
            string focus = points.Remaining == 0 && points.Active == i ? ">" : "";
            GUI.Box(new Rect(screen.x+7,y-11,48,22), focus + "G" + points.Number(i).ToString("00"));
        }
        GUI.color = old;
    }
}

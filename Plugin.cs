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
[BepInPlugin("local.no.gpd", "Ground Point Designator", "0.9.6")]
public sealed partial class GroundPointDesignator : BaseUnityPlugin
{
    readonly Points<GlobalPosition> points = new Points<GlobalPosition>();
    readonly Salvo salvo = new Salvo();
    WeaponStation salvoStation;
    WeaponInfo salvoInfo;
    float nextRelease, releaseDeadline;
    bool continuing;
    ConfigEntry<KeyCode> place, cycle, remove;
    ConfigEntry<KeyCode> visibilityKey;
    ConfigEntry<MarkerMode> cockpitMode, mapMode;
    ConfigEntry<float> iconSize;
    MarkerMode? cockpitOverride, mapOverride;
    System.Func<bool> visibilityButton;
    MarkerMode Mode(bool map)
    {
        if (settings != null) return map ? settings.Map : settings.Cockpit;
        return map ? (mapOverride ?? mapMode.Value) : (cockpitOverride ?? cockpitMode.Value);
    }
    float IconSize { get { return settings != null ? settings.Size : MarkerDisplay.Size(iconSize.Value); } }
    MarkerSettings settings;
    ConfigEntry<KeyCode> settingsKey;
    System.Func<bool> settingsButton;
    System.Func<bool> menuUp, menuDown, menuLeft, menuRight, menuSave;
    System.Func<bool> placeButton, cycleButton, removeButton, clearButton;
    public void RegisterNoHotas(System.Func<string,string,System.Func<bool>> bind)
    {
        placeButton = bind("GPD Place", place.Value.ToString());
        cycleButton = bind("GPD Cycle", cycle.Value.ToString());
        removeButton = bind("GPD Remove", remove.Value.ToString());
        clearButton = bind("GPD Clear all", "Ctrl+" + remove.Value);
        visibilityButton = bind("GPD Visibility", visibilityKey.Value.ToString());
        settingsButton = bind("GPD Settings", settingsKey.Value == KeyCode.None ? "None" : "Ctrl+" + settingsKey.Value);
        menuUp = bind("GPD Menu Up", "UpArrow");
        menuDown = bind("GPD Menu Down", "DownArrow");
        menuLeft = bind("GPD Menu Left", "LeftArrow");
        menuRight = bind("GPD Menu Right", "RightArrow");
        menuSave = bind("GPD Menu Save", "Enter");
    }
    static GroundPointDesignator instance;
    Harmony harmony;
    Aircraft aircraft;
    string notice;
    float expiry;
    enum SelectOwner { None, Points, Vanilla }
    SelectOwner heldSelect;
    bool mapPress;
    Vector3 mapCursor;
    ConfigEntry<float> batchRadius;
    int nativeCancelFrame = -1;
    readonly ImpactWatch<Missile, GlobalPosition> watch = new ImpactWatch<Missile, GlobalPosition>();
    TargetCam directing;
    GlobalPosition cameraPoint;
    float cameraSize;
    string cameraLabel;
    readonly string[] results = new string[4];
    readonly float[] resultExpiry = new float[4];
    bool cameraFailed;
    PointMonitor monitor;
    bool monitorFailed;
    PointList pointList;
    bool listFailed;

    void Awake()
    {
        Logger.LogInfo("NO-GPD profile: " + Profile.Name);
        watch.TrackingLost += TrackingLost;
        place = Config.Bind("Keys", "Place", KeyCode.G, "Place one unselected marker per press.");
        cycle = Config.Bind("Keys", "Cycle", KeyCode.RightBracket, "Cancel selection and focus next marker for editing.");
        remove = Config.Bind("Keys", "Remove", KeyCode.Backspace, "Ctrl to clear all.");
        visibilityKey = Config.Bind("Keys", "Visibility", KeyCode.None, "Cycle markers in the current view until changing aircraft.");
        settingsKey = Config.Bind("Keys", "Settings", KeyCode.F8, "Hold Ctrl and press this key to preview marker settings. None disables the shortcut.");
        cockpitMode = Config.Bind("Markers", "Cockpit", MarkerMode.All, "Initial cockpit marker visibility.");
        mapMode = Config.Bind("Markers", "Map", MarkerMode.All, "Initial expanded map marker visibility.");
        iconSize = Config.Bind("Markers", "IconSize", 1f, "Point icon size multiplier (0.5 to 2).");
        batchRadius = Config.Bind("Selection", "HoldRadius", 100f, "Radius in screen pixels for holding Select (16-300).");
        try
        {
            harmony = new Harmony("local.no.gpd");
            harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), "Fire"),
                prefix: Hook("BeforeFire"));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Missile), "LocalStart"),
                postfix: Hook("AfterLocalStart"));
            harmony.Patch(AccessTools.Method(typeof(CombatHUD), "TargetSelect"),
                prefix: Hook("BeforeCockpitSelect"), postfix: Hook("AfterUnitSelect"));
            harmony.Patch(AccessTools.Method(typeof(DynamicMap), "SelectFromMap"),
                prefix: Hook("BeforeMapSelect"), postfix: Hook("AfterUnitSelect"));
            harmony.Patch(AccessTools.Method(typeof(CombatHUD), "DeselectAll"),
                postfix: Hook("CancelSelection"));
            harmony.Patch(AccessTools.Method(typeof(CombatHUD), "DeselectLast"),
                prefix: Hook("DeselectLast"));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(TargetCam), "GetPositionAndSize"),
                prefix: Hook("PointFrame"));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Missile), "Detonate"),
                prefix: Hook("BeforeDetonation"));
            instance = this;
            InstallDisplays();
            InstallMarkers();
            InstallAtlatl();
            InstallGlide();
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

    static void AfterUnitSelect()
    {
        if (instance && CombatHUD.i && CombatHUD.i.HasTargets) instance.points.Cancel();
    }

    static void CancelSelection()
    {
        if (!instance) return;
        instance.nativeCancelFrame = Time.frameCount;
        instance.points.Cancel();
    }

    static void DeselectLast()
    {
        if (!instance) return;
        instance.nativeCancelFrame = Time.frameCount;
        instance.points.DeselectLast();
    }

    void ReadUnselect()
    {
        // ExtraUiInput skips Cancel when the native unit list is empty.
        if (points.Remaining == 0 || nativeCancelFrame == Time.frameCount || !CombatHUD.i ||
            CombatHUD.i.HasTargets || !DynamicMap.i || Time.timeScale <= 0 ||
            (!DynamicMap.mapMaximized && !Cockpit()) || TextFocused()) return;
        var input = GameManager.playerInput;
        if (input == null) return;
        bool all = input.GetButtonTimedPressDown("Cancel", PlayerSettings.pressDelay);
        if (!all && !input.GetButtonUp("Cancel")) return;
        if (all) points.Cancel();
        else points.DeselectLast();
        Logger.LogInfo("Vanilla Cancel: " + (all ? "all" : "last") + "; remaining=" + points.Remaining);
    }

    int pressedId = -1;

    void Update()
    {
        var input = GameManager.playerInput;
        if (!aircraft || !InSoloFlight() || input == null || !input.GetButtonDown("Select")) return;
        if (DynamicMap.mapMaximized) return;
        heldSelect = SelectOwner.None;
        pressedId = -1;
        if (!CombatHUD.i || points.Count == 0 || TextFocused()) return;
        var cam = Cockpit();
        if (cam) pressedId = NearestId(false, cam, Sight(), null);
    }

    static bool BeforeCockpitSelect(bool paint)
    {
        var self = instance;
        if (!self || !InSoloFlight()) return true;
        // CombatHUD also issues a tap on release after a hold or map press.
        if (self.heldSelect != SelectOwner.None)
        {
            bool vanilla = self.heldSelect == SelectOwner.Vanilla;
            if (!paint) self.heldSelect = SelectOwner.None;
            return vanilla;
        }
        if (DynamicMap.mapMaximized || self.mapPress || self.points.Count == 0) return true;
        bool handled = self.SelectGround(false, paint, self.Sight());
        if (paint) self.heldSelect = handled ? SelectOwner.Points : SelectOwner.Vanilla;
        self.pressedId = -1;
        return !handled;
    }

    static bool BeforeMapSelect()
    {
        var self = instance;
        if (!self || !DynamicMap.mapMaximized || !InSoloFlight()) return true;
        self.heldSelect = SelectOwner.None;
        self.mapPress = false;
        if (!self.aircraft || self.aircraft.disabled || !CombatHUD.i || self.points.Count == 0 || self.Mode(true) == MarkerMode.Hidden ||
            !DynamicMap.i || !DynamicMap.i.mapImage || DynamicMap.i.mapDimension <= 0 ||
            !DynamicMap.i.IsCursorInMapRectangle() || Time.timeScale <= 0 || TextFocused()) return true;
        self.mapCursor = Input.mousePosition;
        self.pressedId = self.NearestId(true, null, self.mapCursor, null);
        bool hit = self.pressedId > 0;
        self.heldSelect = hit ? SelectOwner.Points : SelectOwner.Vanilla;
        self.mapPress = hit || !CombatHUD.i.HasTargets;
        return !hit;
    }

    void ReadMapSelect()
    {
        if (!mapPress) return;
        var input = GameManager.playerInput;
        if (!DynamicMap.mapMaximized || !InSoloFlight() || input == null || TextFocused() ||
            nativeCancelFrame == Time.frameCount)
        {
            mapPress = false;
            return;
        }
        bool batch = input.GetButtonTimedPressDown("Select", PlayerSettings.pressDelay);
        bool released = input.GetButtonUp("Select");
        if (!batch && !released && input.GetButton("Select")) return;
        mapPress = false;
        if ((batch || released) && (pressedId > 0 || (CombatHUD.i && !CombatHUD.i.HasTargets)))
            SelectGround(true, batch, batch ? Input.mousePosition : mapCursor);
        pressedId = -1;
    }

    bool SelectGround(bool map, bool batch, Vector3 cursor)
    {
        if (Mode(map) == MarkerMode.Hidden) return false;
        if (!InSoloFlight() || !aircraft || aircraft.disabled || !DynamicMap.i || !CombatHUD.i ||
            Time.timeScale <= 0 || TextFocused() || points.Count == 0) return false;
        Camera camera = Cockpit();
        if (map ? (!DynamicMap.i.mapImage || DynamicMap.i.mapDimension <= 0 ||
            !DynamicMap.i.IsCursorInMapRectangle()) : !camera) return false;
        float[] distances = batch ? new float[points.Count] : null;
        int id = NearestId(map, camera, cursor, distances);
        if (batch)
        {
            float radius = settings != null ? settings.Radius : MarkerSettings.ClampRadius(batchRadius.Value);
            if (!Points<GlobalPosition>.WithinRadius(distances, radius)) return false;
            if (CombatHUD.i.HasTargets) CombatHUD.i.DeselectAll(false);
            int added = points.SelectNearby(distances, radius);
            if (added > 0) Notify("Added " + added + " / " + points.Remaining + " selected");
            return true;
        }
        int nearest = points.ResolveTap(pressedId, id);
        if (nearest < 0 || !MarkerDisplay.Visible(Mode(map), points.Selected(nearest))) return false;
        if (CombatHUD.i.HasTargets) CombatHUD.i.DeselectAll(false);
        points.Toggle(nearest);
        Notify((points.Selected(nearest) ? "Selected G" : "Deselected G") +
            points.Number(nearest).ToString("00"));
        return true;
    }

    int NearestId(bool map, Camera camera, Vector3 cursor, float[] distances)
    {
        int nearest = -1;
        var mode = Mode(map);
        if (mode == MarkerMode.Hidden && distances == null) return -1;
        float distance = Mathf.Pow(Mathf.Max(24f, 26f * MarkerScale * IconSize), 2);
        for (int i = 0; i < points.Count; i++)
        {
            if (!MarkerDisplay.Visible(mode, points.Selected(i)))
            {
                if (distances != null) distances[i] = float.PositiveInfinity;
                continue;
            }
            Vector3 marker = Project(points[i], map, camera);
            if ((!map && marker.z <= 0) || marker.x < 0 || marker.y < 0 ||
                marker.x > Screen.width || marker.y > Screen.height)
            {
                if (distances != null) distances[i] = float.PositiveInfinity;
                continue;
            }
            float d = ((Vector2)(marker - cursor)).sqrMagnitude;
            if (distances != null) distances[i] = d;
            if (d >= distance) continue;
            nearest = points.Number(i);
            distance = d;
        }
        return nearest;
    }

    Vector3 Sight()
    {
        if (CombatHUD.i && CombatHUD.i.targetDesignator)
            return CombatHUD.i.targetDesignator.transform.position;
        return new Vector3(Screen.width * .5f, Screen.height * .5f, 0);
    }

    void OnDestroy()
    {
        watch.Clear("plugin unloaded");
        if (pointList != null) pointList.Clear();
        ClearLabels();
        CloseMonitor();
        instance = null;
        if (harmony != null) harmony.UnpatchSelf();
    }

    static bool InSoloFlight()
    {
        return GameManager.gameState == GameState.SinglePlayer &&
            GameManager.gameResolution == GameResolution.Ongoing;
    }

    void Notify(string message, string logDetails = "")
    {
        notice = "GPD: " + message;
        expiry = Time.unscaledTime + 3;
        Logger.LogInfo(notice + logDetails);
    }

    static bool BeforeFire(WeaponManager __instance)
    {
        var self = instance;
        if (!self || !InSoloFlight() || !self.aircraft || self.aircraft.disabled ||
            self.aircraft.weaponManager != __instance || self.continuing) return true;
        if (!self.salvo.Active && !self.salvo.Latched && self.points.Remaining == 0) return true;
        var station = __instance.currentWeaponStation;
        if (self.salvo.Active || self.salvo.Latched) return false;
        if (station == null || __instance.GetTargetList().Count != 0 ||
            GameManager.playerInput == null || !GameManager.playerInput.GetButton("Fire")) return true;
        var info = station.WeaponInfo;
        if (!info || !self.CheckStation(station, info)) return true;
        if (!station.Ready() || station.SafetyIsOn(self.aircraft) || station.SalvoInProgress) return true;
        int loaded = station.GetAmmoLoaded();
        if (!self.salvo.Start(self.points.Remaining, loaded, self.points.Revision)) return true;
        self.salvoStation = station;
        self.salvoInfo = info;
        self.releaseDeadline = Time.time + 2f;
        self.Logger.LogInfo("Point salvo: " + self.salvo.Limit + " rounds for " +
            self.points.Remaining + " points; station=" + info.shortName);
        return true;
    }

    static bool AryxInertial(MissileSeeker seeker)
    {
#if ARYX
        if (!seeker || seeker.GetType().FullName != "AryxWeaponryExpansion.AryxInertialSeeker") return false;
        var type = seeker.GetType();
        var position = AccessTools.Field(type, "knownPos");
        var origin = AccessTools.Field(type, "datalinkOrigin");
        return position != null && origin != null && position.FieldType == typeof(GlobalPosition) &&
            origin.FieldType == typeof(GlobalPosition);
#else
        return false;
#endif
    }

    WeaponStation checkedStation;
    WeaponInfo checkedInfo;
    Missile displayMissile;
    bool supported;

    bool CheckStation(WeaponStation station, WeaponInfo info)
    {
        if (checkedStation == station && checkedInfo == info) return supported;
        checkedStation = station;
        checkedInfo = info;
        supported = false;
        displayMissile = null;
        try
        {
            // Same projectile source as PhysicalHUDMissileState. Some mod mounts
            // have no MissileLauncher definition or include auxiliary components.
            var prefab = info.weaponPrefab;
            if (prefab) displayMissile = prefab.GetComponentInChildren<Missile>(true);
            if (!displayMissile && station.Weapons != null)
                foreach (var weapon in station.Weapons)
                {
                    var launcher = weapon as MissileLauncher;
                    if (!launcher || !launcher.missile || !launcher.missile.unitPrefab) continue;
                    displayMissile = launcher.missile.unitPrefab.GetComponentInChildren<Missile>(true);
                    if (displayMissile) break;
                }
            var seeker = displayMissile ? displayMissile.GetComponentInChildren<MissileSeeker>(true) : null;
            supported = !info.gun && !info.nuclear && info.fireInterval > 0 && !Compatibility.ExcludedPayload(info.shortName) &&
                (Compatibility.SupportsPoints(info.shortName, info.weaponName) ||
                 IsAtlatl(info, seeker) || AryxInertial(seeker) || seeker is OpticalSeeker || seeker is OpticalSeekerBomb || seeker is LaserSeeker);
            Logger.LogInfo("Point station: " + info.shortName + " / " + info.weaponName +
                "; prefab=" + (displayMissile ? displayMissile.name : "none") +
                "; seeker=" + (seeker ? seeker.GetType().FullName : "none") +
                "; interval=" + info.fireInterval + "; supported=" + supported);
        }
        catch (System.Exception ex) { Logger.LogWarning("Station inspection: " + ex.Message); }
        return supported;
    }

    void ContinueSalvo()
    {
        if (!salvo.Active && !salvo.Latched) return;
        var input = GameManager.playerInput;
        if (input == null || !input.GetButton("Fire")) salvo.ReleaseButton();
        if (!salvo.Active) return;
        var station = salvoStation;
        if (!InSoloFlight() || input == null || !aircraft || aircraft.disabled || !aircraft.weaponManager ||
            aircraft.weaponManager.currentWeaponStation != station || station == null ||
            !salvoInfo || station.WeaponInfo != salvoInfo ||
            points.Revision != salvo.Revision || aircraft.weaponManager.GetTargetList().Count != 0 ||
            !aircraft.cockpit || aircraft.cockpit.IsDetached() || station.SafetyIsOn(aircraft) ||
            station.SalvoInProgress || Time.timeScale <= 0 || TextFocused() ||
            (PlayerSettings.menuWeaponSafety && Cursor.visible) || Time.time > releaseDeadline)
        {
            salvo.Stop();
            Notify("Salvo stopped: " + salvo.Index + " assigned");
            return;
        }
        if (salvo.Waiting || Time.time < nextRelease || !station.Ready()) return;
        if (station.GetAmmoLoaded() <= 0) { salvo.Stop(); return; }
        if (!salvo.RequestNext(points.Revision)) return;
        releaseDeadline = Time.time + 2f;
        continuing = true;
        try { aircraft.weaponManager.Fire(); }
        finally { continuing = false; }
    }

    // The base seeker has already initialized its fallback position. Leave native
    // target acquisition, release checks, flight physics and ammunition intact.
    static void AfterLocalStart(Missile __instance, MissileSeeker ___seeker, Unit ___target)
    {
        var self = instance;
        if (self && self.watch.First != null) self.watch.ForgetLive(__instance);
        if (!self || !InSoloFlight() || !__instance || self.points.Remaining == 0 ||
            !self.aircraft || __instance.owner != self.aircraft) return;
        if (!self.salvo.Waiting || self.points.Revision != self.salvo.Revision)
        {
            self.Logger.LogInfo("Unassigned release: " + __instance.name + "; seeker=" +
                (___seeker ? ___seeker.GetType().FullName : "none"));
            return;
        }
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
        if (!info || info.nuclear || info.gun || Compatibility.ExcludedPayload(info.shortName) || !salvoInfo ||
            (info != salvoInfo && (!info.weaponPrefab || info.weaponPrefab != salvoInfo.weaponPrefab) &&
             (string.IsNullOrEmpty(info.shortName) || info.shortName != salvoInfo.shortName)))
        {
            Logger.LogWarning("Release does not match pending station");
            return;
        }
        if (target || missile.targetID.IsValid)
        {
            points.Cancel();
            salvo.Stop();
            Notify("Native target: queue cancelled");
            return;
        }
        bool inertial = AryxInertial(seeker);
        bool atlatl = IsAtlatl(info, seeker);
        if (!inertial && !atlatl && !(seeker is OpticalSeeker) && !(seeker is OpticalSeekerBomb) && !(seeker is LaserSeeker))
        {
            salvo.Stop();
            Notify("Unsupported seeker");
            return;
        }
        int number = points.SelectionNumber(salvo.Index);
        GlobalPosition destination = points.Selection(salvo.Index);
        var type = seeker.GetType();
        AccessTools.Field(type, "knownPos").SetValue(seeker, destination);
        if (inertial)
        {
            // Aryx keeps an origin instead of a velocity and supplies its own aimpoint.
            AccessTools.Field(type, "datalinkOrigin").SetValue(seeker, destination);
        }
        else
        {
            AccessTools.Field(type, "knownVel").SetValue(seeker, Vector3.zero);
            if (atlatl) AccessTools.Field(type, "aimPos").SetValue(seeker, destination);
            missile.SetAimpoint(destination, Vector3.zero);
        }
        bool glide = seeker is OpticalSeeker && Compatibility.OpticalTiming(info.shortName, info.weaponName) &&
            InitializeGlide((OpticalSeeker)seeker, number, info.shortName);
        bool laser = laserTimingReady && seeker is LaserSeeker && Compatibility.LaserTiming(info.shortName);
        var shot = watch.Add(missile, number, destination, Time.time, atlatl, glide, laser,
            string.IsNullOrEmpty(info.shortName) ? info.weaponName : info.shortName);
        salvo.Confirm();
        nextRelease = Time.time + salvoStation.WeaponInfo.fireInterval * 1.1f;
        releaseDeadline = nextRelease + 2f;
        var offset = missile.transform.position.ToGlobalPosition() - destination;
        Notify("Assigned G" + number.ToString("00") + " / " + salvo.Index + " of " + points.Remaining,
            "; " + shot.Tag + "; release delta XYZ=" + offset.ToString("F1"));
    }

    void TrackingLost(ImpactWatch<Missile, GlobalPosition>.Shot shot, string reason)
    {
        if (reason == "projectile gone")
            reason = shot.Object ? "projectile disabled" : "projectile destroyed";
        Logger.LogInfo("Tracking ended without recorded detonation: G" + shot.Number.ToString("00") +
            "; " + shot.Tag + "; reason=" + reason + "; tracked=" +
            Mathf.Max(0f, Time.time - shot.Started).ToString("F1") + "s");
    }

    static void BeforeDetonation(Missile __instance, bool hitTerrain, bool hitArmor)
    {
        var self = instance;
        if (!self || self.watch.First == null || !__instance || __instance.disabled || !InSoloFlight()) return;
        var shot = self.watch.End(__instance, Time.time);
        if (shot == null) return;
        var delta = __instance.transform.position.ToGlobalPosition() - shot.Point;
        float distance = delta.magnitude;
        shot.Offset = distance;
        string kind = hitTerrain ? "Terrain" : hitArmor ? "Armor" : "Detonation";
        for (int i = self.results.Length - 1; i > 0; i--)
        {
            self.results[i] = self.results[i - 1];
            self.resultExpiry[i] = self.resultExpiry[i - 1];
        }
        self.results[0] = "G" + shot.Number.ToString("00") + "  " + kind + "  |  " +
            distance.ToString("0.0") + " m from point";
        self.resultExpiry[0] = Time.time + 8f;
        self.Logger.LogInfo(self.results[0] + "; " + shot.Tag + "; flight=" + (Time.time-shot.Started).ToString("F1") + "s" +
            (shot.Glide ? "; optical refreshes=" + shot.Refreshes : "") + "; delta XYZ=" + delta.ToString("F1"));
    }

    // Override framing only inside our own call and only for an empty native list.
    static bool PointFrame(TargetCam __instance, System.Collections.Generic.List<Unit> targets,
        ref GlobalPosition position, ref float size)
    {
        var self = instance;
        if (!self || !ReferenceEquals(__instance, self.directing) || targets.Count != 0) return true;
        position = self.cameraPoint;
        size = self.cameraSize;
        return false;
    }

    void UpdateObservation()
    {
        bool wasDirecting = cameraLabel != null;
        cameraLabel = null;
        if (!aircraft || !InSoloFlight())
        {
            watch.Clear("left solo flight");
            return;
        }
        watch.Expire(Time.time, m => !m || m.disabled);
        if (cameraFailed || !instance || !aircraft.targetCam || aircraft.gearDeployed ||
            !CombatHUD.i || CombatHUD.i.HasTargets) return;
        if (points.Remaining == 0)
        {
            if (wasDirecting)
            {
                CloseMonitor();
                aircraft.targetCam.CancelTarget();
                Logger.LogInfo("EOTS released: no selected points");
            }
            return;
        }
        cameraPoint = points.Selection(0);
        int number = points.SelectionNumber(0);
        cameraSize = 90f;
        if (points.Remaining > 1)
        {
            var bounds = new PointBounds();
            for (int i = 0; i < points.Remaining; i++)
            {
                var p = points.Selection(i);
                bounds.Add(p.x, p.y, p.z);
            }
            cameraPoint = new GlobalPosition(bounds.X, bounds.Y, bounds.Z);
            cameraSize = bounds.Size;
        }
        directing = aircraft.targetCam;
        try
        {
            directing.SetTargetCam();
            cameraLabel = points.Remaining > 1 ? points.Remaining + " POINTS" : "G" + number.ToString("00");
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

    void CloseMonitor()
    {
        var old = monitor;
        monitor = null;
        if (old == null) return;
        try { old.Close(); }
        catch (System.Exception ex) { Logger.LogWarning("EOTS cleanup: " + ex.Message); }
    }

    void LateUpdate()
    {
        UpdateFlight();
        UpdateLabels();
        if (placementStart != 0)
        {
            long start = placementStart;
            placementStart = 0;
            markerMs = ElapsedMs(start);
            reportFrame = true;
        }
        else if (reportFrame)
        {
            reportFrame = false;
            Logger.LogInfo("First marker: pick " + pickMs.ToString("F2") + " ms; through labels " +
                markerMs.ToString("F2") + " ms; frame interval " + (Time.unscaledDeltaTime*1000).ToString("F2") + " ms");
        }
        UpdatePointList();
    }

    void DeselectRow(int number)
    {
        if (!aircraft || !InSoloFlight() || !points.DeselectNumber(number)) return;
        Notify("Deselected G" + number.ToString("00"));
    }

    void UpdatePointList()
    {
        if (!aircraft || !InSoloFlight() || points.Remaining == 0)
        {
            if (pointList != null) pointList.Clear();
            pointList = null;
            if (!aircraft) listFailed = false;
            return;
        }
        if (listFailed) return;
        try
        {
            if (pointList == null) pointList = new PointList(DeselectRow, message => Logger.LogInfo(message));
            pointList.Sync(points, aircraft);
        }
        catch (System.Exception ex)
        {
            listFailed = true;
            if (pointList != null) pointList.Clear();
            pointList = null;
            Logger.LogWarning("Point list disabled for this flight: " + ex);
        }
    }

    void UpdateFlight()
    {
        if (GameManager.gameState != GameState.SinglePlayer && GameManager.gameState != GameState.Multiplayer)
        {
            cameraLabel = null;
            CloseMonitor();
            salvo.Stop();
            salvo.ReleaseButton();
            if (!ReferenceEquals(aircraft, null))
            {
                aircraft = null;
                settings = null;
                points.Clear();
                watch.Clear("flight ended");
            }
            return;
        }
        if (!InSoloFlight()) points.Cancel();
        Aircraft current;
        if (!GameManager.GetLocalAircraft(out current) || !current || current.disabled)
            current = null;
        if (!ReferenceEquals(current, aircraft))
        {
            cameraLabel = null;
            mapPress = false;
            heldSelect = SelectOwner.None;
            pressedId = -1;
            salvo.Stop();
            salvo.ReleaseButton();
            CloseMonitor();
            points.Clear();
            watch.Clear(current ? "aircraft changed" : "aircraft unavailable");
            cameraFailed = false;
            monitorFailed = false;
            System.Array.Clear(results, 0, results.Length);
            notice = null;
            aircraft = current;
            settings = null;
            cockpitOverride = mapOverride = null;
            firstPlacement = true;
            checkedStation = null;
            bombingStation = null;
            bombingRevision = -1;
            launchText = null;
            if (aircraft) Logger.LogInfo("Point controls active: " + aircraft.unitName);
        }
        if (aircraft)
        {
            ReadUnselect();
            ReadMapSelect();
            ReadMarkerKeys();
        }
        ContinueSalvo();
        UpdateObservation();
        if (cameraLabel == null) CloseMonitor();
        else if (!monitorFailed)
        {
            try
            {
                if (monitor == null) monitor = new PointMonitor(message => Logger.LogInfo(message));
                monitor.Show(aircraft, cameraPoint, cameraLabel, points, watch.ForSelection(points));
            }
            catch (System.Exception ex)
            {
                monitorFailed = true;
                Logger.LogError("Point monitor unavailable: " + ex);
                CloseMonitor();
            }
        }
    }

    bool firstPlacement, reportFrame;
    long placementStart;
    double pickMs, markerMs;
    static double ElapsedMs(long start)
    {
        return (System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
    }

    void ReadMarkerKeys()
    {
        if (!aircraft || !DynamicMap.i || Time.timeScale <= 0 ||
            (!DynamicMap.mapMaximized && !Cockpit())) return;
        if (TextFocused()) return;
        if (ReadSettings()) return;
        if ((visibilityKey.Value != KeyCode.None && Input.GetKeyDown(visibilityKey.Value)) ||
            (visibilityButton != null && visibilityButton()))
        {
            bool map = DynamicMap.mapMaximized;
            var mode = MarkerDisplay.Next(Mode(map));
            if (map) mapOverride = mode;
            else cockpitOverride = mode;
            pressedId = -1;
            Notify((map ? "Map" : "Cockpit") + " markers: " + mode);
        }
        bool deleting = Input.GetKeyDown(remove.Value);
        if ((deleting && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) ||
            (clearButton != null && clearButton())) points.Clear();
        else if (deleting || (removeButton != null && removeButton())) points.RemoveActive();
        else if (Input.GetKeyDown(cycle.Value) || (cycleButton != null && cycleButton())) points.Next();
        else if (Input.GetKeyDown(place.Value) || (placeButton != null && placeButton()))
        {
            long start = firstPlacement ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            GlobalPosition point;
            if (!Pick(out point))
            {
                Notify("No ground point");
                return;
            }
            if (firstPlacement)
            {
                firstPlacement = false;
                placementStart = start;
                pickMs = ElapsedMs(start);
            }
            points.Place(point);
            Notify("Placed G" + points.Number(points.Count - 1).ToString("00"));
        }
    }

    bool ReadSettings()
    {
        if ((settingsKey.Value != KeyCode.None && Input.GetKeyDown(settingsKey.Value) &&
            (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) ||
            (settingsButton != null && settingsButton()))
        {
            if (settings == null)
                settings = new MarkerSettings(Mode(false), Mode(true), IconSize, batchRadius.Value);
            else
            {
                settings = null;
                Notify("Settings discarded");
            }
            return true;
        }
        if (settings == null) return false;
        if (Input.GetKeyDown(KeyCode.UpArrow) || (menuUp != null && menuUp())) settings.Move(-1);
        else if (Input.GetKeyDown(KeyCode.DownArrow) || (menuDown != null && menuDown())) settings.Move(1);
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || (menuLeft != null && menuLeft())) settings.Adjust(-1);
        else if (Input.GetKeyDown(KeyCode.RightArrow) || (menuRight != null && menuRight())) settings.Adjust(1);
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
            (menuSave != null && menuSave())) SaveSettings();
        return true;
    }

    void SaveSettings()
    {
        bool autoSave = Config.SaveOnConfigSet;
        var oldCockpit = cockpitMode.Value;
        var oldMap = mapMode.Value;
        float oldSize = iconSize.Value, oldRadius = batchRadius.Value;
        try
        {
            Config.SaveOnConfigSet = false;
            cockpitMode.Value = settings.Cockpit;
            mapMode.Value = settings.Map;
            iconSize.Value = settings.Size;
            batchRadius.Value = settings.Radius;
            Config.Save();
        }
        catch (System.Exception ex)
        {
            cockpitMode.Value = oldCockpit;
            mapMode.Value = oldMap;
            iconSize.Value = oldSize;
            batchRadius.Value = oldRadius;
            Logger.LogWarning("Cannot save marker settings: " + ex);
            Notify("Save failed; retry or discard");
            return;
        }
        finally { Config.SaveOnConfigSet = autoSave; }
        cockpitOverride = mapOverride = null;
        settings = null;
        Notify("Marker settings saved");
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

    GUIStyle symbology;
    readonly System.Collections.Generic.List<TMPro.TextMeshProUGUI> labels =
        new System.Collections.Generic.List<TMPro.TextMeshProUGUI>();
    Canvas labelCanvas;
    TMPro.TMP_Text targetStyle;
    UnityEngine.UI.Text mapName, mapRange;
    GameObject mapTemplate;
    bool labelError;
    static readonly Color MarkerColor = new Color(.69f,1f,.79f,.96f);
    static float MarkerScale { get { return Mathf.Clamp(Screen.height / 1125f, .75f, 2f); } }
    readonly CaptionGroups groups = new CaptionGroups();

    void GroupCaptions(bool map, Camera cam, float scale)
    {
        groups.Clear();
        var mode = Mode(map);
        if (mode == MarkerMode.Hidden) return;
        float size = IconSize;
        int active = points.Active;
        // Prefer the active marker, then other selected points, then map-only labels.
        for (int pass = 0; pass < (map ? 3 : 2); pass++)
        for (int i = 0; i < points.Count; i++)
        {
            if ((i == active ? 0 : points.Selected(i) ? 1 : 2) != pass) continue;
            if (!MarkerDisplay.Visible(mode, points.Selected(i))) continue;
            var screen = Project(points[i], map, cam);
            if ((!map && screen.z <= 0) || screen.x < 0 || screen.y < 0 ||
                screen.x > Screen.width || screen.y > Screen.height) continue;
            groups.Add(i, screen.x, screen.y, scale, size);
        }
    }

    void ClearLabels()
    {
        if (labelCanvas) Destroy(labelCanvas.gameObject);
        labels.Clear();
        legacyIcons.Clear();
        labelCanvas = null;
        targetStyle = null;
        mapTemplate = null;
        mapName = mapRange = null;
    }

    void UpdateLabels()
    {
        if (labelError) return;
        if (!aircraft || !DynamicMap.i)
        {
            if (labelCanvas || mapTemplate) ClearLabels();
            return;
        }
        try
        {
            if (mapTemplate != DynamicMap.i.targetMarker)
            {
                mapTemplate = DynamicMap.i.targetMarker;
                var marker = mapTemplate ? mapTemplate.GetComponentInChildren<TargetMarker>(true) : null;
                if (marker)
                {
                    mapName = AccessTools.Field(typeof(TargetMarker), "infoName").GetValue(marker) as UnityEngine.UI.Text;
                    mapRange = AccessTools.Field(typeof(TargetMarker), "infoRange").GetValue(marker) as UnityEngine.UI.Text;
                }
            }
            Camera cam = Cockpit();
            if ((points.Count == 0 && labelCanvas) || DynamicMap.mapMaximized || !cam || !CombatHUD.i)
            {
                if (labelCanvas) labelCanvas.enabled = false;
                return;
            }
            if (!targetStyle)
                targetStyle = AccessTools.Field(typeof(CombatHUD), "targetInfo").GetValue(CombatHUD.i) as TMPro.TMP_Text;
            if (!targetStyle || !targetStyle.font)
            {
                if (labelCanvas) labelCanvas.enabled = false;
                return;
            }
            if (!labelCanvas)
            {
                labels.Clear();
                legacyIcons.Clear();
                labelCanvas = new GameObject("GPD labels", typeof(Canvas)).GetComponent<Canvas>();
                labelCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                labelCanvas.sortingOrder = 100;
                // Build the first pooled TMP label only after the flight HUD exists.
                // No dummy point, map selection, or visible text is created.
                HudLabel(0,-500,-500,"G0123456789",Color.clear,MarkerScale);
                labels[0].ForceMeshUpdate();
                labels[0].gameObject.SetActive(false);
                Logger.LogInfo("Marker font: " + targetStyle.font.name);
                if (points.Count == 0) { labelCanvas.enabled = false; return; }
            }
            labelCanvas.enabled = true;
            int used = 0;
            float scale = MarkerScale;
            UpdateLegacyIcons(cam);
            var mode = Mode(false);
            float iconScale = scale * IconSize;
            bool nativeCaption = NativeCaption();
            int active = points.Active;
            if (!nativeCaption || points.Remaining == 0) GroupCaptions(false, cam, scale);
            Color selected = Color.Lerp(PointMonitor.SelectionColor(), MarkerColor, .88f);
            for (int i = 0; i < points.Count; i++)
            {
                bool locked = points.Selected(i);
                if (!MarkerDisplay.Visible(mode, locked)) continue;
                if (locked && nativeCaption) continue;
                if (!locked && active != i) continue;
                string caption = groups.Label(i, points.Number(i));
                if (caption == null) continue;
                Vector3 screen = Project(points[i], false, cam);
                if (screen.z <= 0) continue;
                float radius = Mathf.Round((locked ? 15f : 7f)*iconScale);
                float x = Mathf.Clamp(screen.x, 60*scale, Screen.width-60*scale);
                HudLabel(used++, x, MarkerDisplay.CaptionY(screen.y, Screen.height, radius, 18*scale, false), caption,
                    locked ? selected : MarkerColor, scale);
                if (!locked) continue;
                float distance = (points[i].ToLocalPosition()-aircraft.transform.position).magnitude;
                HudLabel(used++, x, MarkerDisplay.CaptionY(screen.y, Screen.height, radius, 18*scale, true),
                    UnitConverter.DistanceReading(distance), selected, scale);
            }
            if (points.Remaining > 0 && InSoloFlight() && !CombatHUD.i.HasTargets && aircraft.weaponManager)
            {
                string readout = LaunchReadout();
                if (readout != null)
                {
                    HudLabel(used, Screen.width*.5f, Screen.height*.78f, readout, selected, scale);
                    labels[used++].rectTransform.sizeDelta = new Vector2(280,24)*scale;
                }
            }
            for (int i = used; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
        }
        catch (System.Exception ex)
        {
            labelError = true;
            ClearLabels();
            Logger.LogWarning("Using fallback marker text: " + ex.Message);
        }
    }

    int launchRevision = -1;
    float launchRefresh;
    string launchText;
    WeaponStation launchStation;
    WeaponInfo launchInfo;
    bool launchWarned;

    string LaunchReadout()
    {
        var station = aircraft.weaponManager.currentWeaponStation;
        if (station == null || !station.WeaponInfo) return null;
        if (station == bombingStation && Time.frameCount - bombingFrame <= 1) return null;
        var info = station.WeaponInfo;
        if (launchStation == station && launchInfo == info && launchRevision == points.Revision &&
            Time.unscaledTime < launchRefresh) return launchText;
        if (launchStation != station || launchInfo != info) launchWarned = false;
        launchStation = station;
        launchInfo = info;
        launchRevision = points.Revision;
        launchRefresh = Time.unscaledTime + .2f;
        launchText = null;
        try
        {
            bool usable = CheckStation(station, info);
            var origin = aircraft.GlobalPosition();
            float far = 0;
            int index = 0;
            for (int i = 0; i < points.Remaining; i++)
            {
                var delta = points.Selection(i) - origin;
                float distance = delta.magnitude;
                if (distance > far) { far = distance; index = i; }
            }
            if (!usable) return null;
            launchText = "G" + points.SelectionNumber(index).ToString("00");
            float y = points.Selection(index).y;
            float seconds = 0;
            if (info.bomb && !info.glideBomb && aircraft.rb && origin.y > y)
                seconds = Kinematics.FallTime(origin.y-y, aircraft.rb.linearVelocity.y);
            else
            {
                float speed = displayMissile ? displayMissile.GetTopSpeed(origin.y, y) : 0;
                if (!Readout.Valid(speed)) speed = aircraft.speed;
                if (speed > 1) seconds = far / speed;
            }
            launchText += "  ToF " + (Readout.Valid(seconds) ? "~" + seconds.ToString("F1") + "s" : "--");
        }
        catch (System.Exception ex)
        {
            if (!launchWarned) Logger.LogWarning("Launch readout: " + ex);
            launchWarned = true;
            launchText = null;
        }
        return launchText;
    }

    void HudLabel(int index, float x, float y, string value, Color tint, float scale)
    {
        if (index == labels.Count)
        {
            var go = new GameObject("Point text", typeof(RectTransform));
            go.transform.SetParent(labelCanvas.transform, false);
            var item = go.AddComponent<TMPro.TextMeshProUGUI>();
            item.raycastTarget = false;
            item.alignment = TMPro.TextAlignmentOptions.Center;
            item.rectTransform.anchorMin = item.rectTransform.anchorMax = Vector2.zero;
            labels.Add(item);
        }
        var text = labels[index];
        text.gameObject.SetActive(true);
        text.font = targetStyle.font;
        text.fontStyle = targetStyle.fontStyle;
        text.characterSpacing = targetStyle.characterSpacing;
        text.fontSize = Mathf.Round(14f*scale);
        text.rectTransform.sizeDelta = new Vector2(140,24)*scale;
        text.rectTransform.anchoredPosition = new Vector2(x,y);
        text.color = tint;
        text.text = value;
    }

    void MapFont(UnityEngine.UI.Text source)
    {
        symbology.font = source ? source.font : GUI.skin.label.font;
        symbology.fontStyle = source ? source.fontStyle : FontStyle.Normal;
    }
    static void Stroke(float x, float y, float w, float h)
    {
        GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
    }

    void Caption(float x, float y, string text, Color color)
    {
        GUI.color = new Color(0, 0, 0, .8f);
        GUI.Label(new Rect(x+1,y+1,430,26), text, symbology);
        GUI.color = color;
        GUI.Label(new Rect(x,y,430,26), text, symbology);
    }

    static void Square(float x, float y, float radius, float width, bool crossed)
    {
        Stroke(x-radius,y-radius,2*radius,width);
        Stroke(x-radius,y+radius-width,2*radius,width);
        Stroke(x-radius,y-radius,width,2*radius);
        Stroke(x+radius-width,y-radius,width,2*radius);
        if (!crossed) return;
        var original = GUI.matrix;
        var pivot = new Vector2(x,y);
        float half = (radius-width)*1.414214f;
        try
        {
            GUIUtility.RotateAroundPivot(45f, pivot);
            Stroke(x-half,y-width*.5f,half*2,width);
            Stroke(x-width*.5f,y-half,width,half*2);
        }
        finally { GUI.matrix = original; }
    }

    void DrawSettings()
    {
        if (settings == null || Time.timeScale <= 0 || TextFocused()) return;
        float scale = Mathf.Min(MarkerScale, Screen.width / 430f, Screen.height / 290f);
        float x = 24 * scale, y = (Screen.height - 248 * scale) * .5f;
        var old = GUI.color;
        GUI.color = new Color(.025f,.075f,.085f,.96f);
        GUI.DrawTexture(new Rect(x,y,380*scale,248*scale), Texture2D.whiteTexture);
        GUI.color = MarkerColor;
        GUI.DrawTexture(new Rect(x,y,380*scale,2*scale), Texture2D.whiteTexture);
        symbology.fontSize = Mathf.RoundToInt(15 * scale);
        GUI.Label(new Rect(x+16*scale,y+12*scale,350*scale,24*scale), "NO-GPD    /    MARKER SETTINGS", symbology);
        for (int i = 0; i < 4; i++)
        {
            float top = y + (46 + i*32)*scale;
            bool focus = i == settings.Row;
            if (focus)
            {
                GUI.color = new Color(.24f,.55f,.42f,.5f);
                GUI.DrawTexture(new Rect(x+8*scale,top,364*scale,30*scale), Texture2D.whiteTexture);
            }
            GUI.color = focus ? Color.white : MarkerColor;
            string title = i == 0 ? "Cockpit" : i == 1 ? "Expanded map" : i == 2 ? "Icon size" : "Hold radius";
            string value = i == 0 ? settings.Cockpit.ToString() : i == 1 ? settings.Map.ToString() :
                i == 2 ? settings.Size.ToString("P0") : settings.Radius.ToString("0.#") + " px";
            GUI.Label(new Rect(x+16*scale,top+5*scale,195*scale,24*scale), title, symbology);
            GUI.Label(new Rect(x+218*scale,top+5*scale,150*scale,24*scale), focus ? "<  " + value + "  >" : value, symbology);
        }
        symbology.fontSize = Mathf.RoundToInt(13 * scale);
        GUI.color = Color.white;
        GUI.Label(new Rect(x+16*scale,y+185*scale,355*scale,24*scale), "Up / Down: choose     Left / Right: adjust", symbology);
        string close = settingsKey.Value == KeyCode.None ? "HOTAS" : "Ctrl+" + settingsKey.Value;
        GUI.Label(new Rect(x+16*scale,y+209*scale,355*scale,24*scale), "Enter: save     " + close + ": discard", symbology);
        GUI.color = old;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !aircraft || !DynamicMap.i) return;
        var map = DynamicMap.i;
        Camera cam = Cockpit();
        if (DynamicMap.mapMaximized ? (!map.mapImage || map.mapDimension <= 0) : !cam) return;
        Color old = GUI.color;
        if (symbology == null)
        {
            symbology = new GUIStyle(GUI.skin.label);
            symbology.normal.textColor = Color.white;
            symbology.padding = new RectOffset();
        }
        symbology.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 77f), 13, 21);
        Color hud = MarkerColor;
        Color selected = Color.Lerp(PointMonitor.SelectionColor(), hud, .88f);
        for (int i = 0; i < results.Length; i++)
            if (results[i] != null && Time.time < resultExpiry[i])
                Caption(24, 136 + i * 24, results[i], hud);
        if (notice != null && Time.unscaledTime < expiry)
            Caption(24, 78, notice, hud);
        var mode = Mode(DynamicMap.mapMaximized);
        if (mode == MarkerMode.Hidden) { GUI.color = old; DrawSettings(); return; }
        float scale = MarkerScale;
        float iconScale = scale * IconSize;
        symbology.fontSize = Mathf.RoundToInt(14f * scale);
        symbology.alignment = TextAnchor.MiddleCenter;
        bool drawLabels = DynamicMap.mapMaximized || !labelCanvas || !labelCanvas.enabled;
        bool nativeMarkers = !DynamicMap.mapMaximized && markerFrame == Time.frameCount;
        if (drawLabels) GroupCaptions(DynamicMap.mapMaximized, cam, scale);
        for (int i = 0; i < points.Count; i++)
        {
            bool locked = points.Selected(i);
            if (!MarkerDisplay.Visible(mode, locked)) continue;
            if (locked && nativeMarkers && !drawLabels) continue;
            Vector3 screen = Project(points[i], DynamicMap.mapMaximized, cam);
            if (!DynamicMap.mapMaximized && screen.z <= 0) continue;
            bool nativeIcon = locked && nativeMarkers;
            Color tint = locked ? selected : hud;
            GUI.color = tint;
            float y = Screen.height - screen.y;
            float r = Mathf.Round((locked ? 15f : 7f) * iconScale);
            if (!nativeIcon) Square(screen.x,y,r,Mathf.Max(1f, (locked ? 1.7f : 1.4f) * scale),locked);
            if (!drawLabels || (locked && !DynamicMap.mapMaximized && NativeCaption())) continue;
            string id = groups.Label(i, points.Number(i));
            if (id == null) continue;
            MapFont(mapName);
            float w = 120f * scale, h = 18f * scale;
            float left = Mathf.Clamp(screen.x - w*.5f, 0, Screen.width-w);
            float top = Screen.height - MarkerDisplay.CaptionY(screen.y, Screen.height, r, h, false) - h*.5f;
            GUI.Label(new Rect(left,top,w,h), id, symbology);
            if (locked)
            {
                float range = (points[i].ToLocalPosition() - aircraft.transform.position).magnitude;
                MapFont(mapRange);
                float rangeTop = Screen.height - MarkerDisplay.CaptionY(screen.y, Screen.height, r, h, true) - h*.5f;
                GUI.Label(new Rect(left,rangeTop,w,h), UnitConverter.DistanceReading(range), symbology);
            }
        }
        symbology.alignment = TextAnchor.UpperLeft;
        MapFont(null);
        GUI.color = old;
        DrawSettings();
    }
}

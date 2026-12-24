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
[BepInPlugin("local.no.gpd", "Ground Point Designator", "0.7.3")]
public sealed partial class GroundPointDesignator : BaseUnityPlugin
{
    readonly Points<GlobalPosition> points = new Points<GlobalPosition>();
    readonly Salvo salvo = new Salvo();
    WeaponStation salvoStation;
    WeaponInfo salvoInfo;
    float nextRelease, releaseDeadline;
    bool continuing;
    ConfigEntry<KeyCode> place, cycle, remove;
    static GroundPointDesignator instance;
    Harmony harmony;
    Aircraft aircraft;
    string notice;
    float expiry;
    bool heldSelect;
    bool mapPress;
    Vector3 mapCursor;
    ConfigEntry<float> batchRadius;
    ConfigEntry<float> loftAngle, loftSeconds;
    ConfigEntry<KeyCode> loftModifier;
    bool loftMode;
    float loftAwayUntil;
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
        place = Config.Bind("Keys", "Place", KeyCode.G, "Place one unselected marker per press.");
        cycle = Config.Bind("Keys", "Cycle", KeyCode.RightBracket, "Cancel selection and focus next marker for editing.");
        remove = Config.Bind("Keys", "Remove", KeyCode.Backspace, "Ctrl to clear all.");
        batchRadius = Config.Bind("Selection", "HoldRadius", 100f, "Radius in screen pixels for holding Select (16-300).");
        loftModifier = Config.Bind("Loft", "Modifier", KeyCode.LeftAlt, "Hold with Place to toggle the cockpit LOFT advisory.");
        loftAngle = Config.Bind("Loft", "PathAngle", 25f, "Game flight-path reference, in degrees (10-45).");
        loftSeconds = Config.Bind("Loft", "PullSeconds", 3f, "Estimated time from level flight to the reference angle (1-8 seconds).");
        try
        {
            harmony = new Harmony("local.no.gpd");
            harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), "Fire"),
                prefix: Hook("BeforeFire"));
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
            InstallDisplays();
            InstallMarkers();
            InstallAtlatl();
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
        heldSelect = false;
        if (DynamicMap.mapMaximized) return;
        pressedId = -1;
        if (!CombatHUD.i || CombatHUD.i.HasTargets || TextFocused()) return;
        var cam = Cockpit();
        if (cam) pressedId = NearestId(false, cam, Sight(), null);
    }

    static void AfterCockpitSelect(bool paint, bool __state)
    {
        if (!instance) return;
        bool held = instance.heldSelect;
        instance.heldSelect = paint;
        if (CombatHUD.i && CombatHUD.i.HasTargets) { instance.points.Cancel(); return; }
        if (held || DynamicMap.mapMaximized || instance.mapPress) return;
        instance.SelectGround(__state, false, paint, instance.Sight());
    }

    static void AfterMapSelect(bool __state)
    {
        if (!instance || !DynamicMap.mapMaximized) return;
        if (CombatHUD.i && CombatHUD.i.HasTargets) { instance.points.Cancel(); return; }
        instance.mapPress = __state && InSoloFlight() && DynamicMap.i &&
            DynamicMap.i.IsCursorInMapRectangle() && !TextFocused();
        instance.mapCursor = Input.mousePosition;
        instance.pressedId = instance.mapPress && DynamicMap.i.mapImage && DynamicMap.i.mapDimension > 0
            ? instance.NearestId(true, null, instance.mapCursor, null) : -1;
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
        if (batch || released) SelectGround(true, true, batch, batch ? Input.mousePosition : mapCursor);
    }

    void SelectGround(bool wasEmpty, bool map, bool batch, Vector3 cursor)
    {
        if (CombatHUD.i && CombatHUD.i.HasTargets) { points.Cancel(); return; }
        if (!InSoloFlight() || !aircraft || aircraft.disabled || !DynamicMap.i || !CombatHUD.i ||
            Time.timeScale <= 0 || !wasEmpty || TextFocused()) return;
        if (points.Count == 0) return;
        Camera camera = Cockpit();
        if (map ? (!DynamicMap.i.mapImage || DynamicMap.i.mapDimension <= 0 ||
            !DynamicMap.i.IsCursorInMapRectangle()) : !camera) return;
        float[] distances = batch ? new float[points.Count] : null;
        int id = NearestId(map, camera, cursor, distances);
        if (batch)
        {
            int added = points.SelectNearby(distances, Mathf.Clamp(batchRadius.Value, 16, 300));
            if (added > 0) Notify("Added " + added + " / " + points.Remaining + " selected");
            return;
        }
        int nearest = points.ResolveTap(pressedId, id);
        pressedId = -1;
        if (nearest < 0) return;
        points.Toggle(nearest);
        Notify((points.Selected(nearest) ? "Selected G" : "Deselected G") +
            points.Number(nearest).ToString("00"));
    }

    int NearestId(bool map, Camera camera, Vector3 cursor, float[] distances)
    {
        int nearest = -1;
        float distance = Mathf.Pow(Mathf.Max(24f, 26f * MarkerScale), 2);
        for (int i = 0; i < points.Count; i++)
        {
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

    void Notify(string message)
    {
        notice = "GPD: " + message;
        expiry = Time.unscaledTime + 3;
        Logger.LogInfo(notice);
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
            supported = !info.gun && !info.nuclear && info.fireInterval > 0 &&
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
        if (!info || info.nuclear || !salvoInfo ||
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
        watch.Add(missile, number, destination, Time.time, atlatl);
        if (loftMode)
        {
            loftAwayUntil = Time.time + 2f;
            if (loftStation == salvoStation && loftRevision == points.Revision && Time.time-loftUpdated < .35f)
                Logger.LogInfo("LOFT release G" + number.ToString("00") + ": " + loftSample);
        }
        salvo.Confirm();
        nextRelease = Time.time + salvoStation.WeaponInfo.fireInterval * 1.1f;
        releaseDeadline = nextRelease + 2f;
        Notify("Assigned G" + number.ToString("00") + " / " + salvo.Index + " of " + points.Remaining);
    }

    static void BeforeDetonation(Missile __instance, bool hitTerrain, bool hitArmor)
    {
        var self = instance;
        if (!self || self.watch.First == null || !__instance || __instance.disabled || !InSoloFlight()) return;
        var shot = self.watch.End(__instance, Time.time);
        if (shot == null) return;
        float distance = (__instance.transform.position.ToGlobalPosition() - shot.Point).magnitude;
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
        self.Logger.LogInfo(self.results[0] + "; flight=" + (Time.time-shot.Started).ToString("F1") + "s");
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
            watch.Clear();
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
                points.Clear();
                watch.Clear();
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
            mapPress = heldSelect = false;
            pressedId = -1;
            salvo.Stop();
            salvo.ReleaseButton();
            CloseMonitor();
            points.Clear();
            watch.Clear();
            cameraFailed = false;
            monitorFailed = false;
            System.Array.Clear(results, 0, results.Length);
            notice = null;
            aircraft = current;
            loftMode = false;
            loftAwayUntil = 0;
            checkedStation = null;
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

    void ReadMarkerKeys()
    {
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
            if (Input.GetKey(loftModifier.Value) && InSoloFlight())
            {
                loftMode = !loftMode;
                Notify(loftMode ? "LOFT on / manual release" : "LOFT off");
                return;
            }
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
        int active = points.Active;
        // Prefer the active marker, then other selected points, then map-only labels.
        for (int pass = 0; pass < (map ? 3 : 2); pass++)
        for (int i = 0; i < points.Count; i++)
        {
            if ((i == active ? 0 : points.Selected(i) ? 1 : 2) != pass) continue;
            var screen = Project(points[i], map, cam);
            if ((!map && screen.z <= 0) || screen.x < 0 || screen.y < 0 ||
                screen.x > Screen.width || screen.y > Screen.height) continue;
            groups.Add(i, screen.x, screen.y, scale);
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
            if (points.Count > 0 && mapTemplate != DynamicMap.i.targetMarker)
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
            if ((points.Count == 0 && !loftMode) || DynamicMap.mapMaximized || !cam || !CombatHUD.i)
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
                Logger.LogInfo("Marker font: " + targetStyle.font.name);
            }
            labelCanvas.enabled = true;
            int used = 0;
            float scale = MarkerScale;
            UpdateLegacyIcons(cam);
            GroupCaptions(false, cam, scale);
            Color selected = Color.Lerp(PointMonitor.SelectionColor(), MarkerColor, .88f);
            for (int i = 0; i < points.Count; i++)
            {
                bool locked = points.Selected(i);
                if (locked && NativeCaption()) continue;
                if (!locked && points.Active != i) continue;
                string caption = groups.Label(i, points.Number(i));
                if (caption == null) continue;
                Vector3 screen = Project(points[i], false, cam);
                if (screen.z <= 0) continue;
                float gap = Mathf.Round((locked ? 15f : 7f)*scale) + 9f*scale;
                HudLabel(used++, screen.x, screen.y+gap, caption,
                    locked ? selected : MarkerColor, scale);
                if (!locked) continue;
                float distance = (points[i].ToLocalPosition()-aircraft.transform.position).magnitude;
                HudLabel(used++, screen.x, screen.y-gap, UnitConverter.DistanceReading(distance), selected, scale);
            }
            if ((loftMode || points.Remaining > 0) && InSoloFlight() && aircraft.weaponManager)
            {
                var targets = aircraft.weaponManager.GetTargetList();
                var source = Readout.LoftSource(targets.Count, CombatHUD.i.HasTargets, points.Remaining);
                bool shown = loftMode && source != Readout.Source.None &&
                    ShowLoft(ref used, selected, scale, source, source == Readout.Source.Unit ? targets[0] : null);
                string readout = !shown && targets.Count == 0 && !CombatHUD.i.HasTargets &&
                    points.Remaining > 0 ? LaunchReadout() : null;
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
    bool loftWarned;
    string loftSample;
    WeaponStation loftStation;
    int loftRevision;
    float loftUpdated;

    bool ShowLoft(ref int used, Color tint, float scale, Readout.Source source, Unit unitTarget)
    {
        var station = aircraft.weaponManager.currentWeaponStation;
        if (station == null || !station.WeaponInfo) return false;
        var info = station.WeaponInfo;
        if (!Compatibility.IsPab(info.shortName, info.weaponName) || info.nuclear) return false;
        string cue = "NO DATA", steering = null, readout = null;
        bool native = source == Readout.Source.Unit;
        loftStation = null;
        float turn = 0, progress = 0;
        try
        {
            GlobalPosition point = default(GlobalPosition);
            if (source == Readout.Source.Multiple) cue = "SELECT ONE TARGET";
            else if (native && (!unitTarget || !aircraft.NetworkHQ ||
                !aircraft.NetworkHQ.TryGetKnownPosition(unitTarget, out point))) cue = "NO TRACK";
            else if (!native && Time.time < loftAwayUntil) cue = "AWAY";
            else if (salvo.Active || station.SalvoInProgress) cue = "BUSY";
            else if (station.Ammo <= 0) cue = "EMPTY";
            else if (aircraft.gearDeployed) cue = "GEAR";
            else if (station.SafetyIsOn(aircraft)) cue = "SAFE";
            else if (!station.Ready()) cue = "NOT READY";
            else if (aircraft.rb && CheckStation(station, info) && displayMissile)
            {
                var origin = aircraft.GlobalPosition();
                if (!native) point = points.Selection(0);
                var delta = point - origin;
                var velocity = aircraft.rb.linearVelocity;
                var flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
                var ground = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (flat.magnitude > 1 && ground.magnitude > 1)
                {
                    turn = Vector3.SignedAngle(flat, ground, Vector3.up);
                    float path = Mathf.Atan2(velocity.y, flat.magnitude) * Mathf.Rad2Deg;
                    float goal = Mathf.Clamp(loftAngle.Value, 10, 45);
                    progress = Mathf.Clamp01(path / goal);
                    float height = origin.y - aircraft.definition.spawnOffset.y - point.y - info.airburstHeight;
                    float drag = .5f * LevelInfo.GetAirDensity(origin.y) * displayMissile.GetDragCoef(.008726646f)
                        * displayMissile.GetFinArea() / Mathf.Max(info.massPerRound, 1);
                    Vector3 initial = velocity + aircraft.transform.forward * info.muzzleVelocity;
                    float forward = Vector3.Dot(initial, ground.normalized);
                    float closing = Vector3.Dot(flat, ground.normalized);
                    var now = BombSight.Sample(height, forward, initial.y, drag);
                    BombSight preview;
                    float countdown = BombSight.PullCountdown(ground.magnitude, height, closing, velocity.y,
                        velocity.magnitude, path, goal, Mathf.Clamp(loftSeconds.Value, 1, 8),
                        info.muzzleVelocity, drag, out preview);
                    float release = now.Valid && closing > 1 ? (ground.magnitude-now.Range)/closing : float.NaN;
                    float unused;
                    float max = displayMissile.CalcRange(aircraft.speed, origin.y, point.y,
                        delta.magnitude, 0, out unused);
                    var limits = info.targetRequirements;
                    cue = Readout.LoftCue(turn, path, goal, countdown, delta.magnitude,
                        limits.minRange, max, Vector3.Angle(aircraft.transform.forward, delta) <= limits.minAlignment,
                        aircraft.speed >= limits.minOwnerSpeed, release);
                    if (cue == "RELEASE" && LoftBlocked(point, ground.normalized, height, forward, initial.y, drag, info.airburstHeight))
                        cue = "OBSTRUCTED";
                    var estimate = path >= goal-3 ? now : preview;
                    readout = (native ? "TGT" : "G" + points.SelectionNumber(0).ToString("00")) + "  ToF " +
                        (estimate.Valid && closing > 1 ? "~" + estimate.Seconds.ToString("F1") + "s" : "--");
                    loftUpdated = Time.time;
                    if (!native) loftStation = station;
                    loftRevision = points.Revision;
                    loftSample = cue + "; " + readout + "; ground=" + ground.magnitude.ToString("F0") +
                        "; CCIP=" + now.Range.ToString("F0") + "; path=" + path.ToString("F1") +
                        "; track error=" + turn.ToString("F1") + "; speed=" + velocity.magnitude.ToString("F1");
                    steering = (Mathf.Abs(turn) < .5f ? "ON AXIS" :
                        (turn > 0 ? "R " : "L ") + Mathf.Abs(turn).ToString("F0") + "\u00b0") +
                        "   PATH " + path.ToString("F0") + "/" + goal.ToString("F0") + "\u00b0";
                }
            }
        }
        catch (System.Exception ex)
        {
            if (!loftWarned) Logger.LogWarning("LOFT data unavailable: " + ex);
            loftWarned = true;
        }
        // Center the whole group between the countermeasure and weapon readouts.
        float x = Screen.width*.5f, y = Screen.height*.33f;
        float unit = Mathf.Min(scale * NuclearOption.PhysicalHUD.PhysicalHUDScaling.TextFactor,
            Screen.height / 900f, Screen.width / 670f);
        float top = y + (steering == null ? 12 : 54)*unit;
        if (readout != null) LoftLabel(used++, x, top, readout, tint, unit);
        LoftLabel(used++, x, top-24*unit, "LOFT  " + cue, tint, unit);
        if (steering != null)
        {
            LoftLabel(used++, x, top-48*unit, steering, tint, unit);
            // Screen-fixed steering and path-error cues remain readable with TrackIR.
            LoftLabel(used++, x, top-71*unit, "|", tint, unit);
            LoftLabel(used++, x + Mathf.Clamp(turn,-20,20)*4*unit, top-71*unit, "O", tint, unit);
            LoftLabel(used++, x, top-92*unit, "[        ]", tint, unit);
            LoftLabel(used++, x, top-(92+22*(1-progress))*unit, "---", tint, unit);
        }
        return true;
    }

    bool LoftBlocked(GlobalPosition point, Vector3 direction, float height, float forward, float vertical,
        float drag, float burst)
    {
        var target = point.ToLocalPosition() + Vector3.up * burst;
        var start = aircraft.transform.position;
        start.y = target.y;
        var last = start + Vector3.up * height;
        bool blocked = false;
        var result = BombSight.Sample(height, forward, vertical, drag, (range, altitude) =>
        {
            var next = start + direction * range + Vector3.up * altitude;
            blocked = Physics.Linecast(last, next, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore);
            last = next;
            return blocked;
        });
        if (blocked || !result.Valid) return true;
        // Stop short of the designated surface itself.
        return (last-target).sqrMagnitude > 100 && Physics.Linecast(last,
            Vector3.MoveTowards(target, last, 10), PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore);
    }

    void LoftLabel(int index, float x, float y, string value, Color tint, float unit)
    {
        HudLabel(index, x, y, value, tint, unit);
        var text = labels[index];
        text.fontSize = Mathf.Round(20f*unit);
        text.rectTransform.sizeDelta = new Vector2(340,26)*unit;
    }

    string LaunchReadout()
    {
        var station = aircraft.weaponManager.currentWeaponStation;
        if (station == null || !station.WeaponInfo) return null;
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
        var style = targetStyle;
        text.font = style.font;
        text.fontStyle = style.fontStyle;
        text.fontWeight = style.fontWeight;
        text.characterSpacing = style.characterSpacing;
        text.wordSpacing = style.wordSpacing;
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
        float scale = MarkerScale;
        symbology.fontSize = Mathf.RoundToInt(14f * scale);
        symbology.alignment = TextAnchor.MiddleCenter;
        bool drawLabels = DynamicMap.mapMaximized || !labelCanvas || !labelCanvas.enabled;
        if (drawLabels) GroupCaptions(DynamicMap.mapMaximized, cam, scale);
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 screen = Project(points[i], DynamicMap.mapMaximized, cam);
            if (!DynamicMap.mapMaximized && screen.z <= 0) continue;
            bool locked = points.Selected(i);
            bool nativeIcon = locked && !DynamicMap.mapMaximized && markerFrame == Time.frameCount;
            Color tint = locked ? selected : hud;
            GUI.color = tint;
            float y = Screen.height - screen.y;
            float r = Mathf.Round((locked ? 15f : 7f) * scale);
            if (!nativeIcon) Square(screen.x,y,r,Mathf.Max(1f, (locked ? 1.7f : 1.4f) * scale),locked);
            if (!drawLabels || (locked && !DynamicMap.mapMaximized && NativeCaption())) continue;
            string id = groups.Label(i, points.Number(i));
            if (id == null) continue;
            MapFont(mapName);
            if (locked)
            {
                float h = 18f * scale;
                GUI.Label(new Rect(screen.x-60,y-r-h,120,h), id, symbology);
                float range = (points[i].ToLocalPosition() - aircraft.transform.position).magnitude;
                MapFont(mapRange);
                GUI.Label(new Rect(screen.x-60,y+r,120,h), UnitConverter.DistanceReading(range), symbology);
            }
            if (!locked && (DynamicMap.mapMaximized || points.Active == i))
                GUI.Label(new Rect(screen.x-45,y-r-18*scale,90,18*scale), id, symbology);
        }
        symbology.alignment = TextAnchor.UpperLeft;
        MapFont(null);
        GUI.color = old;
    }
}

using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.UI;
using Manager = NuclearOption.PhysicalHUD.PhysicalHUDMarkerManager;

public sealed partial class GroundPointDesignator
{
    int markerFrame = -1;
    bool physicalInfo, legacyInfo, markerError;
    Sprite buildingIcon;
    TMPro.TMP_Text hmdWeaponStyle, hmdBearingStyle;
    float buildingScale = 1f;
    readonly List<Image> legacyIcons = new List<Image>();

    void InstallMarkers()
    {
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(PhysicalWeaponIndicator), "Initialize"),
                postfix: Hook("CaptureWeaponStyle"));
        }
        catch (System.Exception ex) { Logger.LogWarning("HMD weapon font unavailable: " + ex.Message); }
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Manager), "Refresh"),
                prefix: Hook("AppendPointMarkers"), finalizer: Hook("RestoreMarkerCount"));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(PhysicalHMDCenter), "UpdateTargetInfo"),
                postfix: Hook("PhysicalPointInfo"));
            physicalInfo = true;
        }
        catch (System.Exception ex) { Logger.LogWarning("Physical point markers: " + ex); }
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(CombatHUD), "ShowTargetInfo"),
                postfix: Hook("LegacyPointInfo"));
            legacyInfo = true;
        }
        catch (System.Exception ex) { Logger.LogWarning("Legacy point info: " + ex); }
    }

    bool PointView()
    {
        return aircraft && InSoloFlight() && points.Remaining > 0 && !DynamicMap.mapMaximized &&
            CombatHUD.i && !CombatHUD.i.HasTargets && Cockpit();
    }

    bool NativeCaption()
    {
        return CombatHUD.i && (CombatHUD.i.drawUnitMarkers ? legacyInfo : physicalInfo);
    }

    Sprite BuildingIcon()
    {
        if (buildingIcon) return buildingIcon;
        var book = Encyclopedia.i;
        if (book != null)
        {
            FindBuilding(book.buildings);
            if (!buildingIcon) FindBuilding(book.otherUnits);
        }
        if (!buildingIcon && GameAssets.i) buildingIcon = GameAssets.i.targetUnitSprite;
        if (buildingIcon) Logger.LogInfo("Native point icon: " + buildingIcon.name + "; size=" + buildingScale);
        return buildingIcon;
    }

    void FindBuilding(IEnumerable<UnitDefinition> definitions)
    {
        if (definitions == null) return;
        foreach (var def in definitions)
            if (def && def.code == "BLD" && def.hostileIcon)
            {
                buildingIcon = def.hostileIcon;
                buildingScale = def.iconSize > 0 ? def.iconSize : 1f;
                return;
            }
    }

    // Refresh uploads the completed list to the game's marker material. Append
    // only during that upload; unit lookup and selection never see point IDs.
    static void AppendPointMarkers(ref JobHandle ___jobHandle,
        ref NativeList<Manager.MarkerData> ___activeMarkers, float ___markerSizeFactor,
        float ___markerScaleMultiplier, Color ___cachedSelectedColor, out int __state)
    {
        __state = -1;
        var self = instance;
        if (!self || self.markerError || !self.PointView() || CombatHUD.i.drawUnitMarkers ||
            !___activeMarkers.IsCreated) return;
        try
        {
            var sprite = self.BuildingIcon();
            if (!sprite || !PhysicalHUDMarkerAtlas.TextureArray) return;
            var cam = self.Cockpit();
            int count = self.points.Remaining;
            ___jobHandle.Complete();
            __state = ___activeMarkers.Length;
            int total = __state + count;
            if (___activeMarkers.Capacity < total) ___activeMarkers.Capacity = total;
            var inputs = new NativeArray<Manager.MarkerInput>(count, Allocator.Temp);
            try
            {
                var job = new Manager.FindMarkersJob {
                    viewProjMatrix = GL.GetGPUProjectionMatrix(cam.projectionMatrix, false) * cam.worldToCameraMatrix,
                    screenWidth = cam.pixelWidth, screenHeight = cam.pixelHeight,
                    baseMarkerSize = 30f * ___markerSizeFactor * ___markerScaleMultiplier,
                    defaultIconSizePx = 30f, currentTime = Time.timeSinceLevelLoad,
                    inputs = inputs, screenData = ___activeMarkers.AsParallelWriter()
                };
                int slice = PhysicalHUDMarkerAtlas.GetSliceIndex(sprite);
                for (int i = 0; i < count; i++)
                {
                    inputs[i] = new Manager.MarkerInput {
                        worldPos = self.points.Selection(i).ToLocalPosition(),
                        baseIconSize = self.buildingScale, color = ___cachedSelectedColor.a > 0
                            ? ___cachedSelectedColor : PointMonitor.SelectionColor().linear,
                        firstSpottedTime = -100f, iconIndex = slice, isSelected = 1, drawState = 1
                    };
                    job.Execute(i);
                }
                self.markerFrame = Time.frameCount;
            }
            finally { inputs.Dispose(); }
        }
        catch (System.Exception ex)
        {
            if (__state >= 0) ___activeMarkers.Length = __state;
            __state = -1;
            self.markerError = true;
            self.Logger.LogWarning("Point marker fallback: " + ex);
        }
    }

    static void RestoreMarkerCount(ref NativeList<Manager.MarkerData> ___activeMarkers, int __state)
    {
        if (__state >= 0 && ___activeMarkers.IsCreated) ___activeMarkers.Length = __state;
    }

    bool FirstPointInfo(TMPro.TMP_Text text, bool physical)
    {
        if (!text || !PointView()) return false;
        var cam = Cockpit();
        var point = points.Selection(0);
        var screen = cam.WorldToScreenPoint(point.ToLocalPosition());
        if (screen.z <= 0 || !cam.pixelRect.Contains(screen)) return false;
        if (physical)
        {
            if (!PhysicalHUDRoot.i) return false;
            text.transform.localPosition = CameraHelper.ScreenToCollimatedLocal(cam, screen,
                PhysicalHUDRoot.i.CollimationDistance);
        }
        else text.transform.position = screen;
        float distance = (point - aircraft.GlobalPosition()).magnitude;
        text.text = Readout.PointInfo(points.SelectionNumber(0), UnitConverter.DistanceReading(distance));
        return true;
    }

    static void CaptureWeaponStyle(TMPro.TextMeshPro ___weaponNameText)
    {
        if (!instance || !___weaponNameText) return;
        instance.hmdWeaponStyle = ___weaponNameText;
        if (___weaponNameText.font) instance.Logger.LogInfo("LOFT HMD font: " + ___weaponNameText.font.name);
    }

    static void PhysicalPointInfo(TMPro.TextMeshPro ___targetInfo, TMPro.TextMeshPro ___bearingReadout)
    {
        if (instance) instance.hmdBearingStyle = ___bearingReadout;
        if (instance && CombatHUD.i && !CombatHUD.i.drawUnitMarkers &&
            instance.FirstPointInfo(___targetInfo, true)) ___targetInfo.enabled = true;
    }

    static void LegacyPointInfo(TMPro.TextMeshProUGUI ___targetInfo, ref bool __result)
    {
        if (!__result && instance && CombatHUD.i && CombatHUD.i.drawUnitMarkers)
            __result = instance.FirstPointInfo(___targetInfo, false);
    }

    void UpdateLegacyIcons(Camera cam)
    {
        int used = 0;
        if (CombatHUD.i.drawUnitMarkers && PointView() && BuildingIcon())
        {
            for (int i = 0; i < points.Remaining; i++)
            {
                var screen = cam.WorldToScreenPoint(points.Selection(i).ToLocalPosition());
                if (screen.z <= 0) continue;
                if (used == legacyIcons.Count)
                {
                    var go = new GameObject("Point icon", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(labelCanvas.transform, false);
                    var item = go.GetComponent<Image>();
                    item.raycastTarget = false;
                    legacyIcons.Add(item);
                }
                var image = legacyIcons[used++];
                image.enabled = true;
                image.sprite = buildingIcon;
                image.color = PointMonitor.SelectionColor();
                image.rectTransform.sizeDelta = Vector2.one * (30f * buildingScale * Screen.height / 1080f);
                image.transform.position = screen;
            }
            markerFrame = Time.frameCount;
        }
        for (int i = used; i < legacyIcons.Count; i++) legacyIcons[i].enabled = false;
    }
}

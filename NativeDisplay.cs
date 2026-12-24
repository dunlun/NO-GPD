using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using NuclearOption.PhysicalHUD;

public sealed partial class GroundPointDesignator
{
    object pointDisplay;
    bool displayWarning;

    void InstallDisplays()
    {
        foreach (var type in new[] {typeof(HUDBombingState), typeof(PhysicalHUDBombingState)})
        {
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(type, "UpdateWeaponDisplay"),
                    transpiler: Hook("BombingTargets"));
                Logger.LogInfo("Native point bombing sight ready: " + type.Name);
            }
            catch (System.Exception ex) { Logger.LogWarning(type.Name + " unavailable: " + ex); }
        }
        foreach (var type in new[] {typeof(HUDMissileState), typeof(PhysicalHUDMissileState)})
        {
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(type, "DisplayText"), transpiler: Hook("DisplayCounts"));
                harmony.Patch(AccessTools.DeclaredMethod(type, "ResetRange"), prefix: Hook("AllowRangeReset"));
                harmony.Patch(AccessTools.DeclaredMethod(type, "UpdateWeaponDisplay"),
                    prefix: Hook("BeginPointDisplay"), finalizer: Hook("EndPointDisplay"));
                Logger.LogInfo("Native point ladder ready: " + type.Name);
            }
            catch (System.Exception ex) { Logger.LogWarning(type.Name + " unavailable: " + ex); }
        }
    }

    WeaponStation bombingStation;
    int bombingFrame;
    int bombingRevision = -1;
    GlobalPosition bombingCenter;
    bool bombingWarning;

    // Both sights initialize a local position sum and count immediately
    // before enumerating units. Leave the loop and all subsequent HUD logic intact.
    static IEnumerable<CodeInstruction> BombingTargets(IEnumerable<CodeInstruction> instructions,
        System.Reflection.MethodBase original)
    {
        var code = new List<CodeInstruction>(instructions);
        int i = code.FindIndex(c => c.opcode == OpCodes.Ldarg_2);
        var locals = original.GetMethodBody().LocalVariables;
        if (i < 4 || i+1 >= code.Count ||
            !code[i-4].Calls(AccessTools.PropertyGetter(typeof(Vector3), "zero")) ||
            code[i-2].opcode != OpCodes.Ldc_I4_0 ||
            !code[i+1].Calls(AccessTools.Method(typeof(List<Unit>), "GetEnumerator")))
            throw new System.InvalidOperationException("Unexpected bombing target loop");
        int sum = BombLocal(code[i-3]), count = BombLocal(code[i-1]);
        if (locals[sum].LocalType != typeof(Vector3) || locals[count].LocalType != typeof(int))
            throw new System.InvalidOperationException("Unexpected bombing sight locals");
        code.InsertRange(i+1, new[] {
            new CodeInstruction(OpCodes.Dup),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(original.DeclaringType, "weaponStation")),
            new CodeInstruction(OpCodes.Ldloca, (short)sum),
            new CodeInstruction(OpCodes.Ldloca, (short)count),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GroundPointDesignator), "AddBombPoints"))
        });
        return code;
    }

    static int BombLocal(CodeInstruction store)
    {
        if (store.opcode == OpCodes.Stloc_1) return 1;
        if (store.opcode == OpCodes.Stloc_2) return 2;
        if (store.opcode == OpCodes.Stloc_S || store.opcode == OpCodes.Stloc)
            return store.operand is LocalBuilder ? ((LocalBuilder)store.operand).LocalIndex :
                System.Convert.ToInt32(store.operand);
        throw new System.InvalidOperationException("Missing bombing sight accumulator");
    }

    static void AddBombPoints(List<Unit> units, Aircraft owner, WeaponStation station,
        ref Vector3 sum, ref int count)
    {
        var self = instance;
        if (!self || !owner || owner != self.aircraft || units == null || units.Count != 0 ||
            self.points.Remaining == 0 || !InSoloFlight() || !owner.weaponManager ||
            station == null || station != owner.weaponManager.currentWeaponStation ||
            !station.WeaponInfo || (CombatHUD.i && CombatHUD.i.HasTargets)) return;
        try
        {
            if (!self.CheckStation(station, station.WeaponInfo)) return;
            // Fixed points only move in local space when Unity shifts origin.
            if (self.bombingRevision != self.points.Revision)
            {
                var first = self.points.Selection(0);
                Vector3 offsets = Vector3.zero;
                for (int j = 1; j < self.points.Remaining; j++)
                    offsets += self.points.Selection(j) - first;
                self.bombingCenter = first + offsets / self.points.Remaining;
                self.bombingRevision = self.points.Revision;
            }
            var center = self.bombingCenter.ToLocalPosition();
            if (self.bombingStation != station || Time.frameCount - self.bombingFrame > 60)
                self.Logger.LogInfo("Native bombing sight: " + station.WeaponInfo.shortName +
                    "; selected points=" + self.points.Remaining);
            self.bombingStation = station;
            self.bombingFrame = Time.frameCount;
            sum = center * self.points.Remaining;
            count = self.points.Remaining;
        }
        catch (System.Exception ex)
        {
            if (!self.bombingWarning) self.Logger.LogWarning("Native bombing sight: " + ex);
            self.bombingWarning = true;
        }
    }

    // Only the visibility checks in DisplayText need a count. Keep the actual
    // unit list empty so the game skips its Unit and faction lookups.
    static IEnumerable<CodeInstruction> DisplayCounts(IEnumerable<CodeInstruction> instructions)
    {
        int checks = 0;
        var count = AccessTools.PropertyGetter(typeof(List<Unit>), "Count");
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(count)) continue;
            checks++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call,
                AccessTools.Method(typeof(GroundPointDesignator), "VisibleTargets"));
        }
        if (checks != 2) throw new System.InvalidOperationException("Unexpected HUD visibility checks");
    }

    static int VisibleTargets(int count, object display)
    {
        return count == 0 && instance && ReferenceEquals(instance.pointDisplay, display)
            ? instance.points.Remaining : count;
    }

    static bool AllowRangeReset(object __instance)
    {
        return !instance || !ReferenceEquals(instance.pointDisplay, __instance);
    }

    static void EndPointDisplay(object __instance)
    {
        if (instance && ReferenceEquals(instance.pointDisplay, __instance)) instance.pointDisplay = null;
    }

    static void BeginPointDisplay(object __instance, Aircraft __0, List<Unit> __1,
        WeaponStation ___weaponStation, Missile ___prefabMissile, ref float ___minTargetDist,
        ref float ___maxTargetDist, ref float ___maxTargetAngle, ref float ___maxRange,
        ref float ___noEscapeRange)
    {
        var self = instance;
        if (!self || !InSoloFlight() || !__0 || __0 != self.aircraft || __1 == null || __1.Count != 0 ||
            self.points.Remaining == 0 || !__0.weaponManager || ___weaponStation == null ||
            __0.weaponManager.currentWeaponStation != ___weaponStation || !___weaponStation.WeaponInfo ||
            (CombatHUD.i && CombatHUD.i.HasTargets)) return;
        try
        {
            if (!self.CheckStation(___weaponStation, ___weaponStation.WeaponInfo)) return;
            var missile = ___prefabMissile ? ___prefabMissile : self.displayMissile;
            if (!missile) return;
            var origin = __0.GlobalPosition();
            float near = float.MaxValue, far = 0, angle = 0, altitude = 0;
            for (int i = 0; i < self.points.Remaining; i++)
            {
                var point = self.points.Selection(i);
                var delta = point - origin;
                float distance = delta.magnitude;
                near = Mathf.Min(near, distance);
                if (distance > far) { far = distance; altitude = point.y; }
                angle = Mathf.Max(angle, Vector3.Angle(delta, __0.transform.forward));
            }
            float nez;
            float max = missile.CalcRange(__0.speed, origin.y, altitude, far, 0, out nez);
            if (!Readout.Valid(max)) return;
            ___minTargetDist = near;
            ___maxTargetDist = far;
            ___maxTargetAngle = angle;
            ___maxRange = max;
            ___noEscapeRange = Readout.Valid(nez) ? nez : max;
            self.pointDisplay = __instance;
        }
        catch (System.Exception ex)
        {
            if (!self.displayWarning) self.Logger.LogWarning("Native point ladder: " + ex);
            self.displayWarning = true;
        }
    }

    bool atlatlReady = false;

    void InstallAtlatl()
    {
#if ARYX
        try
        {
            var type = typeof(OpticalSeekerCruiseMissile);
            harmony.Patch(AccessTools.DeclaredMethod(type, "PreTerminalMode"), prefix: Hook("PointApproach"));
            harmony.Patch(AccessTools.DeclaredMethod(type, "SlowChecks"), transpiler: Hook("CruiseChecks"));
            atlatlReady = true;
            Logger.LogInfo("AGM-76 Atlatl point hooks ready");
        }
        catch (System.Exception ex) { Logger.LogWarning("Atlatl unavailable: " + ex); }
#endif
    }

    bool IsAtlatl(WeaponInfo info, MissileSeeker seeker)
    {
        return atlatlReady && seeker is OpticalSeekerCruiseMissile &&
            Compatibility.Atlatl(info.shortName, info.weaponName);
    }

    // Keep the game's speed, terrain, and missed-target checks. A tracked point
    // satisfies only SlowChecks' missing-unit test on an assigned Atlatl.
    static IEnumerable<CodeInstruction> CruiseChecks(IEnumerable<CodeInstruction> instructions)
    {
        int checks = 0;
        var equality = AccessTools.Method(typeof(Object), "op_Equality");
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(equality)) continue;
            checks++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(MissileSeeker), "missile"));
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GroundPointDesignator), "MissingTarget"));
        }
        if (checks != 1) throw new System.InvalidOperationException("Unexpected cruise checks");
    }

    static bool MissingTarget(bool missing, Missile missile)
    {
        return missing && (!instance || !InSoloFlight() || instance.watch.Cruise(missile) == null);
    }

    static bool PointApproach(Missile ___missile, float ___terminalRange, Unit ___targetUnit)
    {
        if (!instance || !InSoloFlight() || !___missile || ___targetUnit) return true;
        var shot = instance.watch.Cruise(___missile);
        if (shot == null) return true;
        // Leave the native terrain waypoints active until the usual transition.
        // The unit-only terminal branch would detonate immediately on a null Unit.
        if (!shot.Terminal)
        {
            if (___missile.timeSinceSpawn <= 6f ||
                !FastMath.InRange(___missile.transform.GlobalPosition(), shot.Point, ___terminalRange)) return true;
            shot.Terminal = true;
            ___missile.Arm();
            instance.Logger.LogInfo("Atlatl point approach G" + shot.Number.ToString("00"));
        }
        ___missile.SetAimpoint(shot.Point, Vector3.zero);
        return false;
    }
}

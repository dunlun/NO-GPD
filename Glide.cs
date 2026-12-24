using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

public sealed partial class GroundPointDesignator
{
    Action<OpticalSeeker> refreshGlide;
    System.Reflection.FieldInfo glideDistance;

    void InstallGlide()
    {
        try
        {
            Type type = typeof(OpticalSeeker);
            var calculate = (Action<OpticalSeeker>)Delegate.CreateDelegate(typeof(Action<OpticalSeeker>),
                AccessTools.DeclaredMethod(type, "CalcDistAndTimeToTarget"));
            glideDistance = AccessTools.Field(type, "targetDist");
            harmony.Patch(AccessTools.DeclaredMethod(type, "SlowChecks"), prefix: Hook("RefreshGlidePoint"));
            harmony.Patch(AccessTools.DeclaredMethod(type, "SendTargetInfo"), transpiler: Hook("GlidePointCheck"));
            refreshGlide = calculate;
            Logger.LogInfo("PAB-80LR native point updates ready");
        }
        catch (Exception ex) { Logger.LogWarning("PAB-80LR point updates unavailable: " + ex); }
    }

    bool InitializeGlide(OpticalSeeker seeker, int number)
    {
        if (refreshGlide == null) return false;
        try
        {
            // Initialize has already cached distance/time for the no-unit fallback.
            float previous = (float)glideDistance.GetValue(seeker);
            refreshGlide(seeker);
            float current = (float)glideDistance.GetValue(seeker);
            Logger.LogInfo("PAB-80LR G" + number.ToString("00") + " native distance " +
                previous.ToString("F1") + " -> " + current.ToString("F1") + " m");
            return true;
        }
        catch (Exception ex)
        {
            Logger.LogWarning("PAB-80LR point initialization: " + ex);
            return false;
        }
    }

    // Run on the game's slow update even when the prefab has no loftAmount.
    // The wind correction also uses timeToTarget. Keep all original checks.
    static void RefreshGlidePoint(OpticalSeeker __instance, Missile ___missile, Unit ___targetUnit)
    {
        var self = instance;
        if (!self || self.watch.First == null || ___targetUnit || !___missile ||
            ___missile.disabled || !InSoloFlight()) return;
        var shot = self.watch.Glide(___missile);
        if (shot == null) return;
        try
        {
            self.refreshGlide(__instance);
            shot.Refreshes++;
        }
        catch (Exception ex)
        {
            shot.Glide = false;
            self.Logger.LogWarning("PAB-80LR point refresh disabled for G" + shot.Number + ": " + ex);
        }
    }

    // Only the unit-presence test guarding the native loft block accepts a
    // tracked point. Do not change optical acquisition or create dummy units.
    static IEnumerable<CodeInstruction> GlidePointCheck(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var target = AccessTools.Field(typeof(MissileSeeker), "targetUnit");
        var present = AccessTools.Method(typeof(UnityEngine.Object), "op_Inequality");
        int matches = 0;
        for (int i = 0; i < code.Count; i++)
        {
            yield return code[i];
            if (i < 2 || !code[i-2].LoadsField(target) || code[i-1].opcode != OpCodes.Ldnull ||
                !code[i].Calls(present)) continue;
            matches++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(MissileSeeker), "missile"));
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GroundPointDesignator), "HasGlideTarget"));
        }
        if (matches != 1) throw new InvalidOperationException("Unexpected OpticalSeeker target test");
    }

    static bool HasGlideTarget(bool native, Missile missile)
    {
        return native || (instance && instance.watch.First != null && InSoloFlight() &&
            instance.watch.Glide(missile) != null);
    }
}

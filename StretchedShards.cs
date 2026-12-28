using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

[BepInPlugin(Id, "Stretched Shards", "1.0.0")]
[BepInDependency(PrintedShreds, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class StretchedShards : BaseUnityPlugin
{
    const string Id = "local.balloonpump.stretchedshards";
    const string PrintedShreds = "local.balloonpump.printedshreds";
    const float Threshold = .90f;

    // The hose reuses one body. Tied copies can outlive several replacements.
    // A weak key lets the game discard any of them without a cleanup hook.
    static readonly ConditionalWeakTable<Component, object> stretched =
        new ConditionalWeakTable<Component, object>();
    static ConfigEntry<float> multiplier;
    static FieldInfo cutLength;
    [ThreadStatic] static float burstScale;

    static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(StretchedShards), name);

    void Awake()
    {
        multiplier = Config.Bind("Rubber", "SizeMultiplier", 1.5f, new ConfigDescription(
            "Length and width of rubber shards after reaching 90% fill. 1 keeps the usual size.",
            new AcceptableValueRange<float>(1f, 3f)));
        var harmony = new Harmony(Id);
        try {
            var body = typeof(BalloonBodyPhysics);
            foreach (string method in new[] { "ResetBalloon", "ChangeDefinition" })
                harmony.Patch(AccessTools.Method(body, method), prefix: Hook(nameof(Fresh)));
            var pumped = Hook(nameof(Pumped));
            pumped.priority = Priority.First; // Record the fill before any post-stroke venting.
            harmony.Patch(AccessTools.Method(body, "Pump"), postfix: pumped);
            harmony.Patch(AccessTools.Method(typeof(TiedBalloon), "Create"), postfix: Hook(nameof(Tied)));
            foreach (var source in new[] { body, typeof(TiedBalloon) })
                harmony.Patch(AccessTools.Method(typeof(BalloonDebris), "Build", new[] { source, typeof(BasementRoom) }),
                              prefix: Hook(nameof(BeginBurst)), finalizer: Hook(nameof(EndBurst)));
            harmony.Patch(AccessTools.Method(typeof(BalloonDebris), "CreateFragment", new[] { typeof(float), typeof(float) }),
                          prefix: Hook(nameof(Enlarge)));
        } catch (Exception e) {
            harmony.UnpatchSelf();
            Logger.LogError("Cannot install Stretched Shards on this game version: " + e);
            return;
        }

        if (!Chainloader.PluginInfos.TryGetValue(PrintedShreds, out var plugin)) return;
        try {
            var scrap = plugin.Instance.GetType().Assembly.GetType("PrintedShreds.Scrap", true);
            var shape = AccessTools.Method(scrap, "Shape");
            cutLength = AccessTools.Field(shape.GetParameters()[0].ParameterType, "Length");
            if (cutLength?.FieldType != typeof(float)) throw new MissingFieldException("PrintedShreds.Cut.Length");
            harmony.Patch(shape, prefix: Hook(nameof(EnlargePrint)));
        } catch (Exception e) {
            Logger.LogWarning("Unknown Printed Shreds version. Only plain pieces will be enlarged. " + e);
        }
    }

    static void Fresh(BalloonBodyPhysics __instance) => stretched.Remove(__instance);

    static void Pumped(BalloonBodyPhysics __instance)
    {
        if (__instance.Fill >= Threshold) stretched.GetOrCreateValue(__instance);
    }

    static bool WasStretched(Component source) =>
        stretched.TryGetValue(source, out _) || (source is BalloonBodyPhysics body && body.Fill >= Threshold);

    static void Tied(BalloonBodyPhysics physics, TiedBalloon __result)
    {
        if (__result && WasStretched(physics)) stretched.GetOrCreateValue(__result);
    }

    // CreateFragment is static. Scope its multiplier to this Build, including
    // its postfixes, and restore it even if a nested burst or exception occurs.
    static void BeginBurst(Component __0, out float __state)
    {
        __state = burstScale;
        burstScale = WasStretched(__0) ? multiplier.Value : 1f;
    }

    static void EndBurst(float __state) => burstScale = __state;

    // Let the game build the mesh, collision bounds and resting spring lengths
    // from the enlarged dimensions so the pieces keep their size as they fall.
    static void Enlarge(ref float length, ref float width)
    {
        if (burstScale > 1f) {
            length *= burstScale;
            width *= burstScale;
        }
    }

    // Printed Shreds replaces some pieces during Build. Its cut length sets
    // both relaxed dimensions while the original image coordinates stay fixed.
    static void EnlargePrint(object __0)
    {
        if (burstScale > 1f) cutLength.SetValue(__0, (float)cutLength.GetValue(__0) * burstScale);
    }

    void OnDestroy() => new Harmony(Id).UnpatchSelf();
}

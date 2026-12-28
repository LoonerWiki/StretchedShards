using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

// Loaded only in the disposable game copy.
[BepInPlugin("local.balloonpump.checkstretchedshards", "Check Stretched Shards", "1.0.0")]
public sealed class CheckStretchedShards : BaseUnityPlugin
{
    BalloonSimulator sim;
    BalloonBodyPhysics body;
    Camera view;
    float[] baseline;
    static readonly List<float> cuts = new List<float>();
    static T Get<T>(object obj, string name) => (T)AccessTools.Field(obj.GetType(), name).GetValue(obj);
    object Call(string method, params object[] args) =>
        AccessTools.Method(typeof(BalloonSimulator), method).Invoke(sim, args);
    GameObject Group => Get<GameObject>(sim, "shardGroup");
    static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception(why);
    }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        var test = Run();
        while (true) {
            try {
                if (!test.MoveNext()) break;
            } catch (Exception e) {
                File.WriteAllText("result.txt", "FAIL: " + e + "\n");
                Application.Quit(1);
                yield break;
            }
            yield return test.Current;
        }
        File.WriteAllText("result.txt", "PASS: threshold, deflation, reset, tying, automatic burst, size setting and Rubber toggle.\n");
        Application.Quit();
    }

    // Give every burst the same tear pattern so the relaxed sizes of all
    // pieces can be compared independently of their orientation and motion.
    static void Seed() => UnityEngine.Random.InitState(3217);
    static void ObservePrint(object __0) => cuts.Add(Get<float>(__0, "Length"));

    // Use the same angle and framing for both pops.
    void Capture(string name)
    {
        var folder = Environment.GetEnvironmentVariable("STRETCHED_SHARDS_IMAGES");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        var target = RenderTexture.GetTemporary(1440, 1080, 24);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        var active = RenderTexture.active;
        var original = view.targetTexture;
        var position = view.transform.position;
        var rotation = view.transform.rotation;
        var fov = view.fieldOfView;
        try {
            view.targetTexture = target;
            view.fieldOfView = 38;
            view.transform.position = body.Center + new Vector3(.25f, .8f, -.55f).normalized * (3.9f * body.Radius);
            view.transform.LookAt(body.Center);
            view.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        } finally {
            view.targetTexture = original;
            view.fieldOfView = fov;
            view.transform.SetPositionAndRotation(position, rotation);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            Destroy(image);
        }
    }

    void Measure(GameObject group, float radius, float factor, string label, bool printed = false)
    {
        Check(group && group.GetComponent<BalloonDebris>(), "Missing burst: " + label);
        var pieces = Get<Array>(group.GetComponent<BalloonDebris>(), "pieces");
        Check(pieces.Length == 28, "Piece count changed");
        float radiusScale = Mathf.Clamp(Mathf.Pow(radius, .6f), .7f, 2.8f);
        var sizes = new float[pieces.Length];
        int inked = 0;
        for (int i = 0; i < pieces.Length; ++i) {
            var piece = pieces.GetValue(i);
            var mesh = Get<Mesh>(piece, "mesh");
            Check(mesh && mesh.vertexCount == 98 && mesh.bounds.size.magnitude > .001f, "Invalid shard");
            if (mesh.subMeshCount == 2) { ++inked; continue; }
            foreach (var link in Get<Array>(piece, "links"))
                sizes[i] += Get<float>(link, "length") / radiusScale;
            if (baseline == null) continue;
            float ratio = sizes[i] / baseline[i];
            Check(Mathf.Abs(ratio - factor) < .001f, $"{label}: shard {i}: {ratio:F5}×, expected {factor}×");
        }
        if (baseline == null) baseline = sizes;
        Check((printed ? inked >= 3 : inked == 0) && cuts.Count == inked, "Unexpected print count");
        foreach (float length in cuts)
            Check(Mathf.Abs(length - .7f * BalloonImagePrints.SizeFor(body.Definition) * radiusScale * factor) < .0001f,
                  "Incorrect printed shard size");
        cuts.Clear();
        Logger.LogInfo($"{label}: {pieces.Length} shards at {factor}×, {inked} printed.");
    }

    void PumpTo(float target)
    {
        float empty = Get<float>(body, "restVolume");
        float wanted = empty + target * (body.Definition.maximumVolume - empty);
        for (int i = 0; i < 100 && body.Fill < target; ++i) {
            float remaining = wanted - Get<float>(body, "requestedVolume");
            body.Pump(Mathf.Min(1, remaining / body.Definition.maximumPumpVolumePerStroke), false);
        }
        Check(Mathf.Abs(body.Fill - target) < .000001f, $"Wanted {target:R}, got {body.Fill:R}");
    }

    void Pin(float factor, string label, bool printed = false)
    {
        float radius = body.Radius;
        Call("UseToolAt", (Vector2)view.WorldToScreenPoint(body.Center));
        Check(Get<bool>(sim, "isPopped"), "Needle missed: " + label);
        Measure(Group, radius, factor, label, printed);
    }

    IEnumerator Run()
    {
        while (!(sim = FindAnyObjectByType<BalloonSimulator>()) || (bool)Call("get_IsLoading")) yield return null;
        Time.captureFramerate = 30;
        var config = Chainloader.PluginInfos["local.balloonpump.stretchedshards"].Instance.Config;
        Check((float)config["Rubber", "SizeMultiplier"].BoxedValue == 1.5f, "Wrong default size");
        var tests = new Harmony("local.balloonpump.checkstretchedshards");
        foreach (var source in new[] { typeof(BalloonBodyPhysics), typeof(TiedBalloon) })
            tests.Patch(AccessTools.Method(typeof(BalloonDebris), "Build", new[] { source, typeof(BasementRoom) }),
                        prefix: new HarmonyMethod(typeof(CheckStretchedShards), nameof(Seed)));
        PluginInfo plugin;
        bool prints = Chainloader.PluginInfos.TryGetValue("local.balloonpump.printedshreds", out plugin);
        if (prints) {
            var scrap = plugin.Instance.GetType().Assembly.GetType("PrintedShreds.Scrap", true);
            tests.Patch(AccessTools.Method(scrap, "Shape"),
                        postfix: new HarmonyMethod(typeof(CheckStretchedShards), nameof(ObservePrint)));
        }

        view = Get<Camera>(sim, "simulationCamera");
        body = Get<BalloonBodyPhysics>(sim, "balloonPhysics");
        BalloonPopEffects.Set(BalloonPopEffects.Confetti, false);
        BalloonPopEffects.Set(BalloonPopEffects.SlowMo, false);
        BalloonPopEffects.Set(BalloonPopEffects.Rubber, true);
        var types = Get<BalloonDefinition[]>(sim, "balloonTypes");
        int round = Array.FindIndex(types, d => d.name.Replace("(Clone)", "") == "Round");
        Call("SetBalloonChoicesVisible", true);
        Call("SelectBalloonType", round);
        if (body.Definition != types[round]) Call("SelectBalloonType", round);
        Call("SetBalloonChoicesVisible", false);
        Call("SelectTool", Enum.Parse(Get<object>(sim, "selectedTool").GetType(), "Needle"));
        body.Definition.color = new Color(.04f, .65f, .88f);
        Call("ResetGame");
        body.Pump(5, false);
        yield return new WaitForSeconds(.55f);
        PumpTo(.8999f);
        body.Deflate(1.2f);
        Pin(1f, $"Pin after 89.99% → {body.Fill:P1}");
        Capture("original");
        Call("ResetGame");
        Call("CleanUp");

        body.Pump(5, false);
        yield return new WaitForSeconds(.55f);
        PumpTo(.90f);
        Check(body.Fill == .90f, "Boundary setup missed 90%: " + body.Fill.ToString("R"));
        body.Deflate(1.2f);
        Check(body.Fill < .5f, "Valve did not deflate the balloon");
        Pin(1.5f, $"Pin after 90% → {body.Fill:P1}");
        Capture("stretched");
        var enlarged = Group;
        yield return new WaitForSeconds(.65f);
        var meshes = enlarged.GetComponentsInChildren<MeshFilter>();
        Check(meshes.Length == 28 && meshes.All(m => m.sharedMesh.bounds.size.magnitude > .001f), "Collapsed shards");
        Call("ResetGame");
        Call("CleanUp");
        yield return null;
        Check(!enlarged, "Clean Up left the shards behind");

        body.Pump(5, false);
        yield return new WaitForSeconds(.5f);
        PumpTo(.8999f);
        Pin(1, "Fresh replacement at 89.99%");
        Call("ResetGame");
        PumpTo(.94f);
        body.Deflate(9);
        yield return new WaitForSeconds(.55f);
        Check(body.Fill < .5f, "Tied test did not deflate");
        Call("TieBalloon");
        var tied = Get<List<TiedBalloon>>(sim, "tiedBalloons").Single();
        Call("ResetGame");
        body.Pump(4, false);
        // During the game's hold and slide away from a new balloon, the
        // tied copy's colliders are temporarily disabled.
        yield return new WaitForSeconds(1.5f);
        Check(tied.Colliders.Any(c => c && c.enabled), "Tied balloon still moving clear of the pump");
        float tiedRadius = tied.Radius;
        Call("PlaceNeedle", tied.Center, Vector3.up);
        Call("PrickOnPlacedNeedles");
        Call("ClearPlacedNeedles");
        Measure(Get<List<GameObject>>(sim, "tiedPops").LastOrDefault(), tiedRadius, 1.5f, "Placed pin, tied after deflation");
        // Unity removes the tied collider at frame end. Pop the new balloon
        // directly so the old collider cannot block a second screen ray.
        Check(!Get<bool>(sim, "isPopped"), "Placed pin also struck the new balloon");
        Call("PopBalloon");
        Measure(Group, body.Radius, 1, "Same frame, new balloon");
        Call("ResetGame");
        Call("CleanUp");

        body.Pump(5, false);
        yield return new WaitForSeconds(.55f);
        body.Pump(2000, false);
        yield return new WaitForSeconds(.15f);
        Check(Get<bool>(sim, "isPopped"), "Did not burst at full inflation");
        Measure(Group, body.Radius, 1.5f, "Automatic burst");
        Call("ResetGame");

        config["Rubber", "SizeMultiplier"].BoxedValue = 1f;
        PumpTo(.95f);
        Call("PopBalloon");
        Measure(Group, body.Radius, 1, "Stock size setting at 95%");
        Call("ResetGame");

        config["Rubber", "SizeMultiplier"].BoxedValue = 2f;
        if (prints) {
            BalloonImagePrints.SetSize(body.Definition, .7f);
            Call("SetBalloonImage", "builtin:smile_black");
        }
        body.Pump(5, true);
        yield return new WaitForSeconds(.55f);
        PumpTo(.95f);
        body.Deflate(20);
        body.Pump(5, false);
        Check(body.Fill < .90f, "Refill too high");
        Pin(2, "Full deflation and refill with custom setting", prints);
        yield return new WaitForSeconds(.25f);
        Call("ResetGame");
        BalloonPopEffects.Set(BalloonPopEffects.Rubber, false);
        PumpTo(.95f);
        Call("PopBalloon");
        Check(Group && !Group.GetComponent<BalloonDebris>(), "Rubber off produced shards");
    }
}

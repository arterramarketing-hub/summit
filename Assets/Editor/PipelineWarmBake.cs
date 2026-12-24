using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

/// <summary>
/// Merges the pipeline recordings made on the phone (*.graphicsstate, from GraphicsStateCollection.BeginTrace in a
/// development build) into the one list the game warms at start-up (Summit.PipelineWarm).
/// Run: Unity -batchmode -quit -projectPath . -executeMethod PipelineWarmBake.Run -warmdir <folder> -logFile warm.log
/// </summary>
public static class PipelineWarmBake
{
    const string Out = "Assets/Summit/Resources/Warm/Phone.graphicsstate";

    public static void Run()
    {
        var args = System.Environment.GetCommandLineArgs(); string dir = args[System.Array.IndexOf(args, "-warmdir") + 1];
        var all = new GraphicsStateCollection(); bool first = true;
        var files = Directory.GetFiles(dir, "*.graphicsstate"); System.Array.Sort(files, System.StringComparer.Ordinal);
        foreach (var f in files)
        {
            var c = new GraphicsStateCollection();
            if (!c.LoadFromFile(f)) { Debug.LogError("WARMBAKE cannot read " + f); EditorApplication.Exit(1); return; }
            if (first) { all.runtimePlatform = c.runtimePlatform; all.graphicsDeviceType = c.graphicsDeviceType; all.qualityLevelName = c.qualityLevelName; first = false; }
            int before = all.totalGraphicsStateCount, lost = 0;
            var vs = new List<GraphicsStateCollection.ShaderVariant>(); c.GetVariants(vs);
            foreach (var v in vs)
            {
                if (v.shader == null) { lost++; continue; }
                all.AddVariant(v.shader, v.passId, v.keywords);
                var gs = new List<GraphicsStateCollection.GraphicsState>(); c.GetGraphicsStatesForVariant(v, gs);
                foreach (var g in gs) all.AddGraphicsStateForVariant(v, g);
            }
            Debug.Log($"WARMBAKE {Path.GetFileName(f)}: {c.totalGraphicsStateCount} pipelines, {all.totalGraphicsStateCount - before} new, {lost} variants whose shader is not in the project ({c.runtimePlatform}, {c.graphicsDeviceType}, {c.qualityLevelName})");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        bool ok = all.SaveToFile(Out); AssetDatabase.ImportAsset(Out);
        var back = AssetDatabase.LoadAssetAtPath<GraphicsStateCollection>(Out);
        ok &= back != null && back.totalGraphicsStateCount == all.totalGraphicsStateCount && back.totalGraphicsStateCount > 0;
        var names = new SortedSet<string>(); var av = new List<GraphicsStateCollection.ShaderVariant>(); if (back != null) back.GetVariants(av);
        foreach (var v in av) names.Add(v.shader != null ? v.shader.name : "?");
        Debug.Log($"WARMBAKE saved {ok}: {all.totalGraphicsStateCount} pipelines, {all.variantCount} variants, read back {(back != null ? back.totalGraphicsStateCount : -1)}; shaders: {string.Join(", ", names)}");
        EditorApplication.Exit(ok ? 0 : 1);
    }
}

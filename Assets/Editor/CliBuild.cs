using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CliBuild
{
    public const string IconPath = "Assets/Summit/Icon/AppIcon.png";

    /// <summary>
    /// The placeholder icon (only drawn when there is no AppIcon.png: a hand-made one is never overwritten).
    /// A sky going pale toward the snow, a sun, a small peak standing behind a big one (lit face and shaded face),
    /// and a snowfield in front of both. Opaque RGB, no alpha: the App Store's 1024 marketing icon must have none.
    /// Each pixel is 4x4 supersampled so the ridges are smooth.
    /// </summary>
    static Texture2D MakeIcon()
    {
        const int N = 1024, S = 4;
        Color top = new Color(0.10f, 0.20f, 0.45f), bot = new Color(0.62f, 0.80f, 0.95f);
        Color snow = new Color(0.97f, 0.98f, 1f), shade = new Color(0.72f, 0.80f, 0.92f);
        Color far = new Color(0.62f, 0.71f, 0.87f), field = Color.Lerp(snow, shade, 0.5f), sun = new Color(1f, 0.92f, 0.65f);
        // (y counts up from the bottom of the image)
        Color At(float x, float y)
        {
            if (y <= 330f) return field;                                                        // the snowfield, in front
            if (y < 760f - Mathf.Abs(x - 480f) * 1.04f) return x < 480f ? snow : shade;          // the big peak
            if (y < 520f - Mathf.Abs(x - 800f) * 1.1f) return far;                              // the small peak, behind it
            float dx = x - 740f, dy = y - 760f;
            if (dx * dx + dy * dy < 90f * 90f) return sun;
            return Color.Lerp(bot, top, y / N);
        }
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
        for (int x = 0; x < N; x++)
        {
            Color c = Color.clear;
            for (int j = 0; j < S; j++)
            for (int i = 0; i < S; i++)
                c += At(x + (i + 0.5f) / S, y + (j + 0.5f) / S);
            c /= S * S; c.a = 1f;
            px[y * N + x] = c;
        }
        var t = new Texture2D(N, N, TextureFormat.RGB24, false);
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    /// <summary>The icon to build with: AppIcon.png as it is, or the placeholder written there first if it is missing.</summary>
    static Texture2D EnsureIcon()
    {
        if (!File.Exists(IconPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(IconPath));
            File.WriteAllBytes(IconPath, MakeIcon().EncodeToPNG());
            AssetDatabase.ImportAsset(IconPath);
            Debug.Log("CLIBUILD no " + IconPath + ": wrote the placeholder icon");
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
    }

    /// <summary>
    /// Redraws the placeholder over AppIcon.png on purpose (BuildIOS never does: it keeps whatever icon is there).
    /// Run: Unity -batchmode -projectPath . -executeMethod CliBuild.RedrawIcon -logFile icon.log
    /// </summary>
    public static void RedrawIcon()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(IconPath));
        File.WriteAllBytes(IconPath, MakeIcon().EncodeToPNG());
        AssetDatabase.ImportAsset(IconPath);
        Debug.Log("CLIBUILD redrew " + IconPath);
        TestHarness.Exit(0);
    }

    public static void BuildIOS()
    {
        // (--burst-disable-compilation, or UNITY_BURST_DISABLE_COMPILATION, is for test rounds: it also leaves Burst
        // out of the player, so the phone build would run its jobs as plain C#)
        if (TestHarness.BurstOff)
        {
            Debug.LogError("CLIBUILD result: Failed (Burst is turned off for this editor: --burst-disable-compilation or UNITY_BURST_DISABLE_COMPILATION is set; that is for test runs, the phone build needs Burst)");
            EditorApplication.Exit(2);
            return;
        }
        SummitImport.EnsureImprintMaterial();
        SummitImport.EnsureVertexColorMaterial();
        SummitImport.EnsureSnowTextures();
        SummitImport.EnsureSky();
        SummitImport.EnsureBackdrop();
        SummitImport.EnsureRealTrees();
        PlayerSettings.productName = "Vertigo";
        PlayerSettings.enableFrameTimingStats = true;   // GPU frame times for on-device benchmarks (TreeBench)
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.paulartuso.summit");
        var tex = EnsureIcon();
        var target = NamedBuildTarget.iOS;
        var sizes = PlayerSettings.GetIcons(target, IconKind.Application);
        var arr = new Texture2D[sizes.Length];
        for (int i = 0; i < arr.Length; i++) arr[i] = tex;
        PlayerSettings.SetIcons(target, arr, IconKind.Application);
        // the App Store's 1024x1024 marketing icon (without it App Store Connect refuses the upload)
        var store = new Texture2D[PlayerSettings.GetIconSizes(target, IconKind.Store).Length];
        for (int i = 0; i < store.Length; i++) store[i] = tex;
        PlayerSettings.SetIcons(target, store, IconKind.Store);
        AssetDatabase.SaveAssets();

        if (Directory.Exists("iOSBuild")) Directory.Delete("iOSBuild", true);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Summit/Summit.unity" },
            locationPathName = "iOSBuild",
            target = BuildTarget.iOS,
            options = BuildOptions.None
        });
        // (a build that lacks shader variants the game draws with comes out blank or wrong on the device, and one with
        // a shader that failed for Metal, or that leaves out a shader the game looks up, draws magenta there; not here:
        // InstancedAssets checks what went in)
        if (report.summary.result == BuildResult.Succeeded && !InstancedAssets.Verified)
        {
            Debug.LogError("CLIBUILD result: Failed (shaders or shader variants the game needs missing from the build, or failed; see Logs/shader-variants.txt):\n" + InstancedAssets.Problems);
            TestHarness.Exit(1);
            return;
        }
        Debug.Log("CLIBUILD result: " + report.summary.result + " icons=" + sizes.Length + " store icons=" + store.Length + " build=" + IosPlist.LastBuildNumber);
        TestHarness.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}

/// <summary>
/// Info.plist for iOS builds, after Unity writes it:
/// - CFBundleVersion (the build number) goes up with every build, from the UTC time: yyMMdd.HHmmss as two integers
///   (e.g. 261221.183005, or 261222.507 just after midnight), so App Store Connect never sees the same build twice.
///   CFBundleShortVersionString (PlayerSettings.bundleVersion, the marketing version) is left as it is. Written here
///   rather than through PlayerSettings.iOS.buildNumber, so a build does not change ProjectSettings.asset.
/// - ITSAppUsesNonExemptEncryption = false: the game uses no encryption of its own (it makes no network calls), so
///   TestFlight builds do not wait at "Missing Compliance".
/// </summary>
public class IosPlist : IPostprocessBuildWithReport
{
    public int callbackOrder => 100;
    public static string LastBuildNumber = "unset";

    public static string BuildNumber(System.DateTime utc) => utc.ToString("yyMMdd") + "." + int.Parse(utc.ToString("HHmmss"));

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.iOS) return;
        string path = Path.Combine(report.summary.outputPath, "Info.plist");
        var plist = new UnityEditor.iOS.Xcode.PlistDocument();
        plist.ReadFromFile(path);
        LastBuildNumber = BuildNumber(System.DateTime.UtcNow);
        plist.root.SetString("CFBundleVersion", LastBuildNumber);
        plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
        plist.WriteToFile(path);
        Debug.Log("IOSPLIST CFBundleVersion=" + LastBuildNumber + " ITSAppUsesNonExemptEncryption=false");
    }
}

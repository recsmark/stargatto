using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildAutomator
{
    private const string ExtendedSymbol = "EXTENDED_BUILD";
    private const string ReleaseFolder = "Release";
    private const string ExtendedFolder = "Extended";
    private static readonly string[] Scenes = { "Assets/Scenes/SkyMap2D.unity", "Assets/Scenes/Constellation3D.unity" };

    public enum PlatformOption
    {
        Windows32,
        Windows64,
        Linux,
        WebGL
    }

    // --- Windows 32-bit ---
    [MenuItem("Build/Windows 32-bit/" + ReleaseFolder)]
    public static void BuildWin32Release() => ExecuteBuild(PlatformOption.Windows32, includeExtraFeatures: false);

    [MenuItem("Build/Windows 32-bit/" + ExtendedFolder)]
    public static void BuildWin32Extra() => ExecuteBuild(PlatformOption.Windows32, includeExtraFeatures: true);

    // --- Windows 64-bit ---
    [MenuItem("Build/Windows 64-bit/" + ReleaseFolder)]
    public static void BuildWin64Release() => ExecuteBuild(PlatformOption.Windows64, includeExtraFeatures: false);

    [MenuItem("Build/Windows 64-bit/" + ExtendedFolder)]
    public static void BuildWin64Extra() => ExecuteBuild(PlatformOption.Windows64, includeExtraFeatures: true);

    // --- Linux ---
    [MenuItem("Build/Linux/" + ReleaseFolder)]
    public static void BuildLinuxRelease() => ExecuteBuild(PlatformOption.Linux, includeExtraFeatures: false);

    [MenuItem("Build/Linux/" + ExtendedFolder)]
    public static void BuildLinuxExtra() => ExecuteBuild(PlatformOption.Linux, includeExtraFeatures: true);

    // --- WebGL ---
    [MenuItem("Build/WebGL/" + ReleaseFolder)]
    public static void BuildWebGLRelease() => ExecuteBuild(PlatformOption.WebGL, includeExtraFeatures: false);

    [MenuItem("Build/WebGL/" + ExtendedFolder)]
    public static void BuildWebGLExtra() => ExecuteBuild(PlatformOption.WebGL, includeExtraFeatures: true);

    public static void ExecuteBuild(PlatformOption platformOption, bool includeExtraFeatures)
    {
        BuildTarget buildTarget = ToBuildTarget(platformOption);
        NamedBuildTarget namedTarget = ToNamedBuildTarget(buildTarget);
        string variantName = includeExtraFeatures ? ExtendedFolder : ReleaseFolder;
        string outputPath = GetOutputPath(platformOption, variantName);

        PlayerSettings.GetScriptingDefineSymbols(namedTarget, out string[] originalDefines);

        try
        {
            if (includeExtraFeatures)
                AddDefineSymbol(namedTarget, ExtendedSymbol);
            else
                RemoveDefineSymbol(namedTarget, ExtendedSymbol);

            if (EditorUserBuildSettings.activeBuildTarget != buildTarget)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(namedTarget, buildTarget);
            }

            AssetDatabase.Refresh();

            var options = new BuildPlayerOptions
            {
                //scenes = platformOption == PlatformOption.WebGL
                //         ? new[] { Scenes[0] } //only the main scene in WebGL build
                //         : Scenes,
                scenes = Scenes,
                locationPathName = outputPath,
                target = buildTarget,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception($"Build fallita [{platformOption} - {variantName}]: {outputPath}");
            }
        }
        finally
        {
            PlayerSettings.SetScriptingDefineSymbols(namedTarget, originalDefines);
        }
    }

    private static BuildTarget ToBuildTarget(PlatformOption option)
    {
        return option switch
        {
#pragma warning disable CS0618 // StandaloneWindows può risultare obsoleto a seconda della versione di Unity
            PlatformOption.Windows32 => BuildTarget.StandaloneWindows,
#pragma warning restore CS0618
            PlatformOption.Windows64 => BuildTarget.StandaloneWindows64,
            PlatformOption.Linux => BuildTarget.StandaloneLinux64,
            PlatformOption.WebGL => BuildTarget.WebGL,
            _ => BuildTarget.StandaloneWindows64
        };
    }

    private static NamedBuildTarget ToNamedBuildTarget(BuildTarget target)
    {
        BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
        return NamedBuildTarget.FromBuildTargetGroup(group);
    }

    private static string GetOutputPath(PlatformOption option, string variantName)
    {
        return option switch
        {
            PlatformOption.Windows32 => $"Builds/Win32/{variantName}/Game.exe",
            PlatformOption.Windows64 => $"Builds/Win64/{variantName}/Game.exe",
            PlatformOption.Linux => $"Builds/Linux/{variantName}/Game.x86_64",
            PlatformOption.WebGL => $"Builds/WebGL/{variantName}",
            _ => $"Builds/Other/{variantName}/Game"
        };
    }

    private static void AddDefineSymbol(NamedBuildTarget target, string symbol)
    {
        PlayerSettings.GetScriptingDefineSymbols(target, out string[] defines);
        var list = new List<string>(defines);

        if (!list.Contains(symbol))
        {
            list.Add(symbol);
            PlayerSettings.SetScriptingDefineSymbols(target, list.ToArray());
        }
    }

    private static void RemoveDefineSymbol(NamedBuildTarget target, string symbol)
    {
        PlayerSettings.GetScriptingDefineSymbols(target, out string[] defines);
        var list = new List<string>(defines);

        if (list.Remove(symbol))
        {
            PlayerSettings.SetScriptingDefineSymbols(target, list.ToArray());
        }
    }
}

public class PlatformExcludeProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    //Define which class have to be removed from each builds
    private static readonly Dictionary<BuildTarget, System.Type[]> ExclusionsByPlatform = new()
    {
        {
            BuildTarget.WebGL,
            new[] { typeof(ExcludeFromWebGL) }
        }
        //other possible cases
        //,
        //{
        //    BuildTarget.Android,
        //    new[] { typeof(ExcludeFromMobile), typeof(DebugPanelMarker) }
        //},
        //{
        //    BuildTarget.StandaloneWindows64,
        //    new[] { typeof(MobileOnlyControls) }
        //}
    };

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        // Play in editor: report is null
        if (report == null)
            return;

        if (!ExclusionsByPlatform.TryGetValue(report.summary.platform, out System.Type[] typesToExclude))
            return;

        ExcludeTypesFromScene(scene, typesToExclude);
    }

    private static void ExcludeTypesFromScene(Scene scene, System.Type[] typesToExclude)
    {
        GameObject[] roots = scene.GetRootGameObjects();

        foreach (System.Type type in typesToExclude)
        {
            foreach (GameObject root in roots)
            {
                if (root == null) //has already been destroyed?
                    continue;

                //check all gameobject that have a component of [type] in hierarchy
                Component[] targets = root.GetComponentsInChildren(type, true);

                foreach (Component target in targets)
                {
                    if (target != null && target.gameObject != null)
                    {
                        UnityEngine.Object.DestroyImmediate(target.gameObject);
                    }
                }
            }
        }
    }
}
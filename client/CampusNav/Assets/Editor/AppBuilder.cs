using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>一键生成 App 场景 / 打包 Android</summary>
public class AppBuilder
{
    const string ScenePath = "Assets/Scenes/App.unity";

    [MenuItem("CampusNav/① 生成 App 场景（App.unity）", false, 1)]
    public static void BuildScene()
    {
        if (!File.Exists("Assets/Resources/CampusNav/campus.json"))
        {
            EditorUtility.DisplayDialog("缺少数据", "找不到 Assets/Resources/CampusNav/campus.json\n请先复制数据文件。", "好");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("App");
        go.AddComponent<AppRoot>();

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);

        // Build Settings 只留 App.unity，避免把旧 Demo / 空场景一起打进包
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("完成",
            "已生成并保存：" + ScenePath + "\n\n已设为 Build Settings 的第一个场景。\n直接点 Play，或打开 Build Settings 打包。", "好");
    }

    [MenuItem("CampusNav/② 打包 Android APK", false, 2)]
    public static void BuildApk()
    {
        if (!File.Exists(ScenePath))
        {
            EditorUtility.DisplayDialog("还没生成场景", "请先执行 CampusNav → ① 生成 App 场景。", "好");
            return;
        }

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        // 只出 ARM64：主流手机都支持，打包时间大约减半
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

        string outDir = "D:/U_Navigation/build";
        if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
        string path = outDir + "/CampusNav_v1.apk";

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorUtility.DisplayDialog("打包成功", path + "\n\n大小 " +
                (report.summary.totalSize / 1024 / 1024) + " MB\n耗时 " +
                Mathf.RoundToInt((float)report.summary.totalTime.TotalMinutes) + " 分钟", "好");
        else
            EditorUtility.DisplayDialog("打包失败", "请看 Console 的报错信息。", "好");
    }

    [MenuItem("CampusNav/③ 打开 Build Settings", false, 3)]
    public static void OpenBuildSettings()
    {
        EditorApplication.ExecuteMenuItem("File/Build Settings...");
    }
}

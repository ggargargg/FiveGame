using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.IO;
public static class FiveBuild
{
    [MenuItem("FiveGame/Build Android APK")]
    public static void Build()
    {
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android,"com.yunzhou.fivegame");
        PlayerSettings.defaultInterfaceOrientation=UIOrientation.Portrait;
        PlayerSettings.Android.forceInternetPermission=true;
        PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel23;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64|AndroidArchitecture.ARMv7;
        EditorUserBuildSettings.buildAppBundle=false;
        Directory.CreateDirectory("Builds");
        // The UI is composed at runtime, including components absent from the scene.
        bool strip=PlayerSettings.stripEngineCode;
        try{
            PlayerSettings.stripEngineCode=false;
            var r=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/SampleScene.unity"},"Builds/FiveGame.apk",BuildTarget.Android,BuildOptions.None);
            if(r.summary.result!=BuildResult.Succeeded)throw new System.Exception("Android build failed");
        }finally{PlayerSettings.stripEngineCode=strip;}
    }
}

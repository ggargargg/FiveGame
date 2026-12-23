using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.IO;
using System.Xml.Linq;
using UnityEditor.Android;
public sealed class MoveHapticPermission : IPostGenerateGradleAndroidProject
{
    public int callbackOrder=>0;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string file=Path.Combine(path,"src/main/AndroidManifest.xml");
        var manifest=XDocument.Load(file);
        XName name=XNamespace.Get("http://schemas.android.com/apk/res/android")+"name";
        const string permission="android.permission.VIBRATE";
        foreach(var item in manifest.Root.Elements("uses-permission"))
            if((string)item.Attribute(name)==permission)return;
        manifest.Root.AddFirst(new XElement("uses-permission",new XAttribute(name,permission)));
        manifest.Save(file);
    }
}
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

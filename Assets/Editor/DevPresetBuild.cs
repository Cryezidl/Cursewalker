using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

internal sealed class DevPresetBuild : BuildPlayerProcessor
{
    public override int callbackOrder => 0;

    public override void PrepareForBuild(BuildPlayerContext context)
    {
        if ((context.BuildPlayerOptions.options & BuildOptions.Development) == 0) return;
        string source = Path.Combine(Application.dataPath, "Data", "DevSaves", "BuiltIn");
        foreach (string path in Directory.GetFiles(source, "*.json"))
            context.AddAdditionalPathToStreamingAssets(path, "DevSaves/" + Path.GetFileName(path));
    }
}


using UnityEditor;
using UnityEditor.Callbacks;
using System.IO;
using UnityEngine;
public static class CopyOfflineCoach {
    [PostProcessBuild(125)]
    public static void Copy(BuildTarget target,string output){
        if(target!=BuildTarget.StandaloneWindows64)return;
        var from=Path.GetFullPath(Path.Combine(Application.dataPath,"../OfflineCoach/win"));
        var dest=Path.Combine(Path.GetDirectoryName(output),Path.GetFileNameWithoutExtension(output)+"_Data","OfflineCoach");
        Directory.CreateDirectory(dest);
        foreach(var name in new[]{"Coach.exe","onnxruntime.dll","onnxruntime_providers_shared.dll","model.int8.onnx",
            "sounds.bin","EnglishPhones.txt","CMU-License.txt","multilingual.onnx","en.bin","ar.bin","es.bin","zh.bin","Whisper-License.txt","Model-License.txt","Model-Notice.txt","ORT-License.txt","ThirdPartyNotices.txt"})
            File.Copy(Path.Combine(from,name),Path.Combine(dest,name),true);
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal sealed class Aim2CandidateSeedProcessor : BuildPlayerProcessor
{
    public override int callbackOrder => 0;
    public override void PrepareForBuild(BuildPlayerContext context)
    {
        var seed=SessionState.GetString("UTTVR.AIM2.BuildSeed","");
        if(!string.IsNullOrEmpty(seed))
            context.AddAdditionalPathToStreamingAssets(seed,"AIM2_BusinessShadow_v4.seed");
    }
}

public static class Aim2CandidateBuild
{
    const string Viewer="Assets/ProjectLopHoc/Scenes/QuanLyVongDoiTaiSan.unity";
    public static void Queue(string platform) => Queue(platform,"AIM2_CP04");

    public static void Queue(string platform,string outputGroup) =>
        QueueBuild(platform,outputGroup,"Temp/AIM2_BusinessShadow_v4.sqlite.gz",false);

    public static void QueueTraining(string platform,string outputGroup) =>
        QueueBuild(platform,outputGroup,"Temp/BIM_Lifecycle_Training.sqlite.gz",true);

    static void QueueBuild(string platform,string outputGroup,string candidateSeed,bool training)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Editor đang chạy hoặc đang build.");
        var target=(BuildTarget)Enum.Parse(typeof(BuildTarget),platform);
        var seed=Path.GetFullPath(candidateSeed);
        if(!File.Exists(seed))throw new FileNotFoundException("Thiếu seed AIM2 v4.",seed);
        var group=BuildPipeline.GetBuildTargetGroup(target);
        if(!BuildPipeline.IsBuildTargetSupported(group,target))
            throw new InvalidOperationException("Thiếu module "+platform);
        if(EditorUserBuildSettings.activeBuildTarget!=target)
            throw new InvalidOperationException("Active target cần là "+platform+" trước khi chạy build.");
        if(string.IsNullOrWhiteSpace(outputGroup)||!outputGroup.All(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-'))
            throw new ArgumentException("Tên nhóm build chỉ gồm chữ, số, dấu gạch ngang hoặc gạch dưới.",nameof(outputGroup));
        string folder=Path.GetFullPath(Path.Combine("Builds",outputGroup,platform));
        if(Directory.Exists(folder))throw new IOException("Thư mục bản ứng viên đã tồn tại.");
        var included=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path);
        string[] scenes=new[]{Viewer}.Concat(included.Where(s=>s!=Viewer)).Distinct().ToArray();
        EditorApplication.delayCall+=()=>Build(target,group,seed,folder,scenes,outputGroup,training);
    }

    static void Build(BuildTarget target,BuildTargetGroup group,string seed,string folder,string[] scenes,string outputGroup,bool training)
    {
        string log=Path.GetFullPath($"Temp/{outputGroup}_Build_{target}.txt");
        string output=target switch {BuildTarget.StandaloneWindows64=>Path.Combine(folder,"AIM2.exe"),
            BuildTarget.Android=>Path.Combine(folder,"AIM2.apk"),_=>folder};
        Directory.CreateDirectory(folder);
        File.WriteAllText(log,"START "+target+"\n");
        try
        {
            SessionState.SetString("UTTVR.AIM2.BuildSeed",seed);
            var opts=new BuildPlayerOptions{scenes=scenes,target=target,targetGroup=group,
                locationPathName=output,options=BuildOptions.None,
                extraScriptingDefines=training?new[]{"UTT_AIM2_CANDIDATE","UTT_BIM_TRAINING"}:new[]{"UTT_AIM2_CANDIDATE"}};
            BuildReport report=BuildPipeline.BuildPlayer(opts);
            var summary=report.summary;
            File.AppendAllText(log,$"{summary.result} | errors {summary.totalErrors} | {summary.totalTime} | {summary.totalSize} bytes\n");
            foreach(var step in report.steps)
                foreach(var message in step.messages.Where(m=>m.type==LogType.Error||m.type==LogType.Exception))
                    File.AppendAllText(log,message.content+"\n");
            File.AppendAllText(log,"OUTPUT "+output+"\n");
        }
        catch(Exception error) { File.AppendAllText(log,"FAILED\n"+error); Debug.LogException(error); }
        finally { SessionState.EraseString("UTTVR.AIM2.BuildSeed"); }
    }
}

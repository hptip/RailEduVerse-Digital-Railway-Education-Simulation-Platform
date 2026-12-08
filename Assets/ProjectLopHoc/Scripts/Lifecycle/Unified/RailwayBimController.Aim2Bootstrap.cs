using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Linq;
using SQLite;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class RailwayBimController
{
    internal const string Aim2SeedFile = "AIM2_BusinessShadow_v4.seed";
    const string FinalContent = "RailwayLifecycle/Final106/";
    internal string Aim2StartupIssue { get; private set; }
    internal bool InformationOnly { get; set; }

    void InitializeAim2Candidate()
    {
#if UNITY_EDITOR
        try { Aim2Candidate=Aim2CandidateRepository.Configured(); }
        catch(Exception error) { Aim2StartupIssue=error.Message; Debug.LogWarning("AIM 2.0: "+error.Message); }
        if (!InformationOnly && Aim2Candidate == null && Aim2StartupIssue == null)
            StartCoroutine(OpenAim2Player(true));
#else
        StartCoroutine(OpenAim2Player(!InformationOnly));
#endif
    }

    static bool WantsAim2Player()
    {
#if UTT_BIM_TRAINING
        return true;
#elif UNITY_WEBGL
        return Uri.TryCreate(Application.absoluteURL,UriKind.Absolute,out var url) &&
            url.Query.TrimStart('?').Split('&').Contains("aim2=preview",StringComparer.Ordinal);
#elif UNITY_STANDALONE
        return Array.Exists(Environment.GetCommandLineArgs(),arg=>arg=="-aim2-candidate");
#elif UNITY_ANDROID && UTT_AIM2_CANDIDATE
        return true;
#else
        return false;
#endif
    }

    IEnumerator OpenAim2Player(bool final)
    {
        Aim2StartupIssue=final?"Đang mở hồ sơ BIM.":"Đang khởi tạo kho dữ liệu AIM 2.0.";
        string working=Application.persistentDataPath;
#if UNITY_EDITOR
        if(final) working=Path.GetFullPath(Path.Combine(Application.dataPath,"../UserData/BIM_Final_106"));
#endif
        string path=Path.Combine(working,final?"BIM_Final_106.sqlite":"AIM2_Working_v4.sqlite");
        if(!Aim2CandidateRepository.DatabaseExists(path))
        {
            using var request=UnityWebRequest.Get(Aim2ContentUrl(final ? FinalContent+"BIM_Final_106.seed" : Aim2SeedFile));
            request.timeout=90;
            yield return request.SendWebRequest();
            if(request.result!=UnityWebRequest.Result.Success)
            {
                Aim2StartupIssue="Không mở được seed v4: "+request.error;
                Changed?.Invoke();
                yield break;
            }
            try { InstallAim2Seed(path,request.downloadHandler.data,final); }
            catch(Exception error)
            {
                Aim2StartupIssue="Không khởi tạo được kho v4: "+error.Message;
                Debug.LogError("[AIM2] "+Aim2StartupIssue);
                Changed?.Invoke();
                yield break;
            }
        }
        try
        {
            var candidate=new Aim2CandidateRepository(path);
            if(candidate.Version!=4 || final && !candidate.IsFinal106)
            {
                candidate.Dispose();
                throw new InvalidDataException("Đường dẫn ứng viên phải dùng schema v4.");
            }
            if(final)
            {
                // Publish the store after its shipped image files are ready.
                pendingAim2Candidate=candidate;
            }
            else Aim2Candidate=candidate;
            Aim2StartupIssue=null;
            Debug.Log("[AIM2] SQLite v4 ready.");
        }
        catch(Exception error) { Aim2StartupIssue=error.Message; Debug.LogError("[AIM2] "+Aim2StartupIssue); }
        if (pendingAim2Candidate != null)
        {
            var candidate=pendingAim2Candidate;
            foreach (var item in candidate.TrainingMedia().GroupBy(media=>media.MediaId).Select(group=>group.First()))
            {
                if (candidate.HasTrainingMediaFile(item)) continue;
                using var image=UnityWebRequest.Get(Aim2ContentUrl(FinalContent+"BIM_Media/"+item.RelativePath));
                image.timeout=15;
                yield return image.SendWebRequest();
                if (image.result != UnityWebRequest.Result.Success) continue;
                try { candidate.InstallTrainingMedia(item,image.downloadHandler.data); }
                catch (Exception error) { Debug.LogWarning("[BIM] "+error.Message); }
            }
            Aim2Candidate=candidate;
            pendingAim2Candidate=null;
        }
        Changed?.Invoke();
    }

    Aim2CandidateRepository pendingAim2Candidate;

    static string Aim2ContentUrl(string relative)
    {
        string path=Application.streamingAssetsPath.TrimEnd('/','\\')+"/"+relative;
        return path.Contains("://") ? path : new Uri(Path.GetFullPath(path)).AbsoluteUri;
    }

    static void InstallAim2Seed(string destination,byte[] compressed,bool final)
    {
        const int maxBytes=160*1024*1024;
        if(compressed==null||compressed.Length==0||compressed.Length>48*1024*1024)
            throw new InvalidDataException("Seed quá lớn hoặc rỗng.");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        var pending=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using var input=new MemoryStream(compressed,false);
            using var gzip=new GZipStream(input,CompressionMode.Decompress);
#if UNITY_WEBGL && !UNITY_EDITOR
            using var output=new MemoryStream();
            CopyBounded(gzip,output,maxBytes);
            var bytes=output.ToArray();
            var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try
            {
                using var db=new SQLiteConnection(":memory:");
                db.Deserialize(bytes,"main",SQLite3.DeserializeFlags.ReadOnly);
                ValidateAim2Seed(db,final);
                db.Backup(pending);
            }
            finally { pin.Free(); }
            using(var installed=new SQLiteConnection(pending,SQLiteOpenFlags.ReadOnly)) ValidateAim2Seed(installed,final);
            if(!Aim2CandidateRepository.DatabaseExists(destination))
            {
                // idbvfs stores a database as a directory of committed pages.
                Directory.Move(pending,destination);
                UttSyncAim2Seed();
            }
#else
            using(var output=new FileStream(pending,FileMode.CreateNew)) CopyBounded(gzip,output,maxBytes);
            using(var db=new SQLiteConnection(pending,SQLiteOpenFlags.ReadOnly)) ValidateAim2Seed(db,final);
            if(!File.Exists(destination)) File.Move(pending,destination);
#endif
        }
        finally
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if(Directory.Exists(pending)) Directory.Delete(pending,true);
#else
            if(File.Exists(pending)) File.Delete(pending);
#endif
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    static extern void UttSyncAim2Seed();
#endif

    static void CopyBounded(Stream input,Stream output,int limit)
    {
        var chunk=new byte[65536];
        int n,total=0;
        while((n=input.Read(chunk,0,chunk.Length))>0)
        {
            total+=n;
            if(total>limit) throw new InvalidDataException("Seed sau giải nén vượt giới hạn.");
            output.Write(chunk,0,n);
        }
    }

    static void ValidateAim2Seed(SQLiteConnection db,bool final)
    {
        if(db.ExecuteScalar<int>("PRAGMA user_version")!=4 ||
           db.ExecuteScalar<string>("SELECT RegistryHash FROM RegistrySnapshot")!=Aim2CandidateRepository.RegistryFingerprint ||
           final && (db.ExecuteScalar<int>("SELECT Version FROM TrainingSchema")!=3 ||
            db.ExecuteScalar<int>("SELECT count(*) FROM TrainingRepresentatives")!=106) ||
           db.ExecuteScalar<string>("PRAGMA quick_check")!="ok")
            throw new InvalidDataException("Seed không khớp schema hoặc danh mục AIM2 v4.");
    }
}

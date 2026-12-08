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
    internal string Aim2StartupIssue { get; private set; }
    internal bool InformationOnly { get; set; }

    void InitializeAim2Candidate()
    {
#if UNITY_EDITOR
        try { Aim2Candidate=Aim2CandidateRepository.Configured(); }
        catch(Exception error) { Aim2StartupIssue=error.Message; Debug.LogWarning("AIM 2.0: "+error.Message); }
#else
        if(InformationOnly||WantsAim2Player()) StartCoroutine(OpenAim2Player());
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

    IEnumerator OpenAim2Player()
    {
        Aim2StartupIssue="Đang khởi tạo kho thử AIM 2.0 v4.";
#if UTT_BIM_TRAINING
        string path=Path.Combine(Application.persistentDataPath,"BIM_Lifecycle_Training_v1.sqlite");
#else
        string path=Path.Combine(Application.persistentDataPath,"AIM2_Working_v4.sqlite");
#endif
        if(!Aim2CandidateRepository.DatabaseExists(path))
        {
            string requestPath=Application.streamingAssetsPath.TrimEnd('/','\\')+"/"+Aim2SeedFile;
            if(!requestPath.Contains("://")) requestPath=new Uri(Path.GetFullPath(requestPath)).AbsoluteUri;
            using var request=UnityWebRequest.Get(requestPath);
            request.timeout=90;
            yield return request.SendWebRequest();
            if(request.result!=UnityWebRequest.Result.Success)
            {
                Aim2StartupIssue="Không mở được seed v4: "+request.error;
                Changed?.Invoke();
                yield break;
            }
            try { InstallAim2Seed(path,request.downloadHandler.data); }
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
            if(candidate.Version!=4
#if UTT_BIM_TRAINING
                || !candidate.IsTraining
#endif
            )
            {
                candidate.Dispose();
                throw new InvalidDataException("Đường dẫn ứng viên phải dùng schema v4.");
            }
            Aim2Candidate=candidate;
            Aim2StartupIssue=null;
            Debug.Log("[AIM2] SQLite v4 ready.");
        }
        catch(Exception error) { Aim2StartupIssue=error.Message; Debug.LogError("[AIM2] "+Aim2StartupIssue); }
        Changed?.Invoke();
    }

    static void InstallAim2Seed(string destination,byte[] compressed)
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
                ValidateAim2Seed(db);
                db.Backup(pending);
            }
            finally { pin.Free(); }
            using(var installed=new SQLiteConnection(pending,SQLiteOpenFlags.ReadOnly)) ValidateAim2Seed(installed);
            if(!Aim2CandidateRepository.DatabaseExists(destination))
            {
                // idbvfs stores a database as a directory of committed pages.
                Directory.Move(pending,destination);
                UttSyncAim2Seed();
            }
#else
            using(var output=new FileStream(pending,FileMode.CreateNew)) CopyBounded(gzip,output,maxBytes);
            using(var db=new SQLiteConnection(pending,SQLiteOpenFlags.ReadOnly)) ValidateAim2Seed(db);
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

    static void ValidateAim2Seed(SQLiteConnection db)
    {
        if(db.ExecuteScalar<int>("PRAGMA user_version")!=4 ||
           db.ExecuteScalar<string>("SELECT RegistryHash FROM RegistrySnapshot")!=Aim2CandidateRepository.RegistryFingerprint ||
           db.ExecuteScalar<string>("PRAGMA quick_check")!="ok")
            throw new InvalidDataException("Seed không khớp schema hoặc danh mục AIM2 v4.");
    }
}

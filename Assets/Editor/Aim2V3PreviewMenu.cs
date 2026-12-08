using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using SQLite;
using UnityEditor;
using UnityEngine;

internal static class Aim2V3PreviewMenu
{
    const string Key = "UTTVR.AIM2.V3Candidate";

    [MenuItem("Tools/UTT/BIM/AIM 2.0 · Bật bản thử")]
    static void Enable()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        string source=EditorUtility.OpenFilePanel("Chọn SQLite AIM 2.0 v3/v4 đã giải nén",Application.dataPath,"sqlite");
        if(string.IsNullOrEmpty(source)) return;
        try
        {
            string name="AIM2_V3_Preview_"+Guid.NewGuid().ToString("N")+".sqlite";
            string dest=Path.GetFullPath(Path.Combine(Application.dataPath,"../Temp",name));
            using(var db=new SQLiteConnection(source,SQLiteOpenFlags.ReadOnly))
            {
                int version=db.ExecuteScalar<int>("PRAGMA user_version");
                if((version!=3&&version!=4) ||
                   db.ExecuteScalar<int>("SELECT count(*) FROM TypeFactProvenance")<=0)
                    throw new InvalidDataException("Tệp này không phải dữ liệu AIM 2.0 v3/v4.");
                if(db.ExecuteScalar<int>("SELECT count(*) FROM sqlite_schema WHERE type='table' AND name='Media'")==1)
                    CopyMedia(db,source,dest);
                db.Backup(dest);
            }
            SessionState.SetString(Key,name);
            EditorUtility.DisplayDialog("AIM 2.0", "Đã tạo bản thử riêng. Mở Viewer và chạy Play Mode.", "Đóng");
        }
        catch(Exception error) { EditorUtility.DisplayDialog("AIM 2.0",error.Message,"Đóng"); }
    }

    sealed class MediaFile
    {
        public string RelativePath {get;set;}
        public string Hash {get;set;}
        public int SizeBytes {get;set;}
    }

    static void CopyMedia(SQLiteConnection db,string source,string dest)
    {
        var sourceRoot=Path.Combine(Path.GetDirectoryName(source),"BIM_Media");
        var destRoot=Path.Combine(Path.GetDirectoryName(dest),"BIM_Media");
        foreach(var media in db.Query<MediaFile>("SELECT RelativePath,Hash,SizeBytes FROM Media WHERE Status='Active'"))
        {
            if(media.RelativePath==null||!Regex.IsMatch(media.RelativePath,@"\AOriginals/[0-9a-f]{64}\.(png|jpg)\z"))
                throw new InvalidDataException("Đường dẫn ảnh ứng viên không hợp lệ.");
            string from=Path.Combine(sourceRoot,media.RelativePath), to=Path.Combine(destRoot,media.RelativePath);
            Validate(from);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            RejectLink(destRoot);
            RejectLink(Path.GetDirectoryName(to));
            if(File.Exists(to)){Validate(to);continue;}
            string pending=to+"."+Guid.NewGuid().ToString("N")+".tmp";
            try { File.Copy(from,pending);Validate(pending);File.Move(pending,to); }
            finally { if(File.Exists(pending))File.Delete(pending); }

            void Validate(string path)
            {
                RejectLink(Path.GetDirectoryName(Path.GetDirectoryName(path)));
                RejectLink(Path.GetDirectoryName(path));
                RejectLink(path);
                var file=new FileInfo(path);
                if(!file.Exists||media.SizeBytes<1||media.SizeBytes>16*1024*1024||file.Length!=media.SizeBytes)
                    throw new InvalidDataException("Thiếu ảnh ứng viên hoặc dung lượng ảnh không khớp.");
                using var stream=file.OpenRead();
                using var sha=SHA256.Create();
                var actual=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
                if(actual!=media.Hash)throw new InvalidDataException("Mã kiểm tra ảnh ứng viên không khớp.");
            }
        }
    }

    static void RejectLink(string path)
    {
        if((Directory.Exists(path)||File.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Kho ảnh ứng viên không được chứa liên kết hệ thống.");
    }

    [MenuItem("Tools/UTT/BIM/AIM 2.0 · Tắt bản thử")]
    static void Disable()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode) SessionState.EraseString(Key);
    }
}

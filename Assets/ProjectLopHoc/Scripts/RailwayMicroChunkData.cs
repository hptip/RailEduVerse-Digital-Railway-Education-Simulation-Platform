using System;
using UnityEngine;

[CreateAssetMenu(menuName="UTT/Railway Micro Chunk Data")]
public sealed class RailwayMicroChunkData : ScriptableObject
{
    [Serializable] public sealed class Track
    {
        public string meshResource;
        /// <summary>Lưới chi tiết (kẹp, bu lông, đệm ray…) chỉ tải khi đoạn ray ở gần; để trống nếu không có.</summary>
        public string detailResource;
        /// <summary>Module SKL dùng chung: mỗi module 5 số (x, y, z cục bộ, góc quay độ, hệ số dọc).</summary>
        public float[] modules;
        public Vector3 position, scale=Vector3.one;
        public Quaternion rotation=Quaternion.identity;
        public Material[] materials;
    }
    [Serializable] public sealed class Chunk
    {
        public float start, end;
        public Track right, left;
    }
    public Chunk[] chunks=Array.Empty<Chunk>();
    [Tooltip("Module SKL dùng chung (vẽ bằng GPU instancing) cho các khúc có danh sách module.")]
    public Mesh sklMain, sklDetail;
    public float length, originalStart, originalEnd;
}

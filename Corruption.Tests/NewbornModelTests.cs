using System.Numerics;
using System.Text;
using Corruption.Core;
using Xunit;

namespace Corruption.Tests;

public class NewbornModelTests
{
    /// Reads a model file the way the game's own minion files are laid out, section by section.
    private sealed class Read
    {
        public uint Version, StackSize, RuntimeSize;
        public uint[] VertexOffset = new uint[3], IndexOffset = new uint[3], VertexSize = new uint[3], IndexSize = new uint[3];
        public int Meshes, Bones, BoneTables, Materials, RuntimeEnd, RuntimeStart;
        public string Names = "";
        public List<(ushort Vertices, uint Indices, ushort BoneTable, uint Stream1, byte Stride0, byte Stride1)> Mesh = [];
        public List<(ushort Mesh, uint VertexBytes, uint IndexBytes, uint VertexAt, uint IndexAt)> Lod = [];
        public Vector3 Min, Max;

        public Read(byte[] b)
        {
            var p = 0;
            uint U32() { var v = BitConverter.ToUInt32(b, p); p += 4; return v; }
            ushort U16() { var v = BitConverter.ToUInt16(b, p); p += 2; return v; }
            float F() { var v = BitConverter.ToSingle(b, p); p += 4; return v; }
            Version = U32(); StackSize = U32(); RuntimeSize = U32();
            var declarations = U16(); U16();
            for (var i = 0; i < 3; i++) VertexOffset[i] = U32();
            for (var i = 0; i < 3; i++) IndexOffset[i] = U32();
            for (var i = 0; i < 3; i++) VertexSize[i] = U32();
            for (var i = 0; i < 3; i++) IndexSize[i] = U32();
            p += 4;
            Assert.Equal(GameModel.FileHeaderSize, p);
            for (var d = 0; d < declarations; d++)
            {
                Assert.Equal(255, b[p + 7 * 8]);
                p += 136;
            }
            RuntimeStart = p;
            U16(); U16();
            var nameBytes = (int)U32();
            Names = Encoding.ASCII.GetString(b, p, nameBytes);
            p += nameBytes;
            F();
            Meshes = U16(); var attributes = U16(); var submeshes = U16(); Materials = U16(); Bones = U16(); BoneTables = U16();
            p += 6 + 2 + 2 + 2 + 8 + 2 + 2 + 4 + 6 + 6;
            for (var l = 0; l < 3; l++)
            {
                var mesh = U16(); U16(); p += 8 + 16 + 16;
                Lod.Add((mesh, U32(), U32(), U32(), U32()));
            }
            for (var m = 0; m < Meshes; m++)
            {
                var vertices = U16(); U16(); var indices = U32(); U16(); U16(); U16(); var table = U16(); U32();
                U32(); var stream1 = U32(); U32();
                Mesh.Add((vertices, indices, table, stream1, b[p], b[p + 1]));
                p += 4;
            }
            p += attributes * 4 + submeshes * 16 + Materials * 4 + Bones * 4;
            var counts = new List<int>();
            for (var t = 0; t < BoneTables; t++) { U16(); counts.Add(U16()); }
            foreach (var count in counts) p += (count * 2 + 3) / 4 * 4;
            var mapBytes = (int)U32();
            p += mapBytes;
            p += 1 + b[p];
            Assert.Equal(0, (p - RuntimeStart) % 16);
            Min = new Vector3(F(), F(), F()); F();
            Max = new Vector3(F(), F(), F()); F();
            p += 32 * 3 + 32 * Bones;
            RuntimeEnd = p;
        }
    }

    private static readonly byte[] File = GameModel.Write(NewbornModel.Build(), "j_kosi", "/mt_m8288b0001_a.mtrl");

    [Fact]
    public void TheFileIsLaidOutAsTheGamesOwnMinionModelsAre()
    {
        var read = new Read(File);
        Assert.Equal(GameModel.Version, read.Version);
        Assert.Equal(3u * 136u, read.StackSize);
        Assert.Equal((uint)(read.RuntimeEnd - read.RuntimeStart), read.RuntimeSize);
        Assert.Equal((uint)read.RuntimeEnd, read.VertexOffset[0]);
        Assert.Equal("j_kosi\0/mt_m8288b0001_a.mtrl\0", read.Names.TrimEnd('\0') + "\0");
        Assert.Equal(0, read.Names.Length % 4);
        Assert.Equal((3, 1, 3, 1), (read.Meshes, read.Bones, read.BoneTables, read.Materials));
    }

    [Fact]
    public void EachDistanceHasItsOwnCopyOneAfterAnotherToTheEndOfTheFile()
    {
        var read = new Read(File);
        var at = read.VertexOffset[0];
        for (var l = 0; l < 3; l++)
        {
            var (mesh, vertexBytes, indexBytes, vertexAt, indexAt) = read.Lod[l];
            Assert.Equal(l, mesh);
            Assert.Equal(at, vertexAt);
            Assert.Equal(read.VertexOffset[l], vertexAt);
            Assert.Equal(read.IndexOffset[l], indexAt);
            Assert.Equal(read.VertexSize[l], vertexBytes);
            Assert.Equal(read.IndexSize[l], indexBytes);
            var m = read.Mesh[l];
            Assert.Equal((uint)(m.Vertices * (m.Stride0 + m.Stride1)), vertexBytes);
            Assert.Equal((uint)(m.Vertices * m.Stride0), m.Stream1);
            Assert.Equal(vertexAt + vertexBytes, indexAt);
            Assert.True(indexBytes >= m.Indices * 2 && indexBytes % 16 == 0);
            Assert.Equal(l, m.BoneTable);
            at = indexAt + indexBytes;
        }
        Assert.Equal((uint)File.Length, at);
    }

    [Fact]
    public void WhatIsWrittenIsTheMeshThatWasBuilt()
    {
        var mesh = NewbornModel.Build();
        var read = new Read(File);
        var at = (int)read.VertexOffset[2];
        var last = mesh.Vertices[^1];
        var p = at + (mesh.Vertices.Count - 1) * 16;
        Assert.Equal(last.At.Y, (float)BitConverter.ToHalf(File, p + 2), 3);
        Assert.Equal(1f, (float)BitConverter.ToHalf(File, p + 6));
        Assert.Equal(255, File[p + 8]);
        var n = at + mesh.Vertices.Count * 16 + (mesh.Vertices.Count - 1) * 24;
        Assert.Equal(last.Normal.Z, (float)BitConverter.ToHalf(File, n + 4), 2);
        Assert.Equal(last.Uv.Y, (float)BitConverter.ToHalf(File, n + 18), 3);
        var indices = (int)read.IndexOffset[2];
        for (var i = 0; i < mesh.Indices.Count; i++) Assert.Equal(mesh.Indices[i], BitConverter.ToUInt16(File, indices + i * 2));
        Assert.True(Vector3.Distance(read.Min, new Vector3(-0.088f, 0f, -0.085f)) < 0.01f, read.Min.ToString());
        Assert.True(read.Max.Y is > 0.41f and < 0.43f);
    }

    [Fact]
    public void TheShapeStandsOnTheGroundAndEveryTriangleFacesOutward()
    {
        var mesh = NewbornModel.Build();
        Assert.True(mesh.Vertices.Count < 2000);
        Assert.Equal(0, mesh.Indices.Count % 3);
        var top = 0f;
        foreach (var v in mesh.Vertices)
        {
            Assert.True(v.At.Y >= -1e-4f);
            Assert.Equal(1f, v.Normal.Length(), 3);
            top = MathF.Max(top, v.At.Y);
        }
        Assert.Equal(NewbornModel.Height, top, 2);
        for (var i = 0; i < mesh.Indices.Count; i += 3)
        {
            var (a, b, c) = (mesh.Vertices[mesh.Indices[i]], mesh.Vertices[mesh.Indices[i + 1]], mesh.Vertices[mesh.Indices[i + 2]]);
            var face = Vector3.Cross(b.At - a.At, c.At - a.At);
            Assert.True(Vector3.Dot(face, a.Normal + b.Normal + c.Normal) > 0);
        }
    }

    [Fact]
    public void TheHeadIsSkinAndTheRestIsCloth()
    {
        var mesh = NewbornModel.Build();
        Assert.Contains(mesh.Vertices, v => v.Uv.Y > 0.5f && v.At.Y > 0.3f);
        Assert.DoesNotContain(mesh.Vertices, v => v.Uv.Y > 0.5f && v.At.Y < 0.25f);
        Assert.Contains(mesh.Vertices, v => v.Uv.Y < 0.5f && v.At.Y < 0.1f);
    }

    [Fact]
    public void ATextureIsAHeaderAndItsPixelsBlueFirst()
    {
        var file = NewbornModel.Diffuse((10, 20, 30), (40, 50, 60));
        Assert.Equal(GameTexture.HeaderSize + 8 * 8 * 4, file.Length);
        Assert.Equal(0x00800000u, BitConverter.ToUInt32(file, 0));
        Assert.Equal(0x1450u, BitConverter.ToUInt32(file, 4));
        Assert.Equal((8, 8, 1, 1), (BitConverter.ToUInt16(file, 8), BitConverter.ToUInt16(file, 10), BitConverter.ToUInt16(file, 12), BitConverter.ToUInt16(file, 14)));
        Assert.Equal(80u, BitConverter.ToUInt32(file, 28));
        Assert.Equal(new byte[] { 30, 20, 10, 255 }, file[80..84]);
        Assert.Equal(new byte[] { 60, 50, 40, 255 }, file[^4..]);
    }
}

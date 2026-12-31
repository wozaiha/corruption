using System.Numerics;
using System.Text;

namespace Corruption.Core;

/// The swaddled newborn's shape, made here from a few rounded pieces: a wrapped bundle, a head, and the wrap's hood
/// round the back of it. It stands on the ground at height 0, up is Y, and it faces along Z, like the game's models.
/// One texture colours it: the upper half is the cloth and the lower half the skin.
public static class NewbornModel
{
    /// How tall it stands, in yalms.
    public const float Height = 0.42f;

    public readonly record struct Vertex(Vector3 At, Vector3 Normal, Vector2 Uv);

    public sealed record Mesh(IReadOnlyList<Vertex> Vertices, IReadOnlyList<ushort> Indices);

    private static readonly Vector2 Cloth = new(0.5f, 0.25f);
    private static readonly Vector2 Skin = new(0.5f, 0.75f);

    public static Mesh Build()
    {
        var vertices = new List<Vertex>();
        var indices = new List<ushort>();
        // The bundle: an egg, narrower at the feet.
        Round(vertices, indices, new Vector3(0, 0.155f, 0), new Vector3(0.088f, 0.155f, 0.078f), Vector3.UnitY, MathF.PI, 0.3f, Cloth, 14, 12);
        // The head, and the hood over the back of it, open to the front.
        Round(vertices, indices, new Vector3(0, 0.345f, 0.006f), new Vector3(0.068f, 0.072f, 0.068f), Vector3.UnitY, MathF.PI, 0f, Skin, 14, 10);
        Round(vertices, indices, new Vector3(0, 0.343f, -0.006f), new Vector3(0.079f, 0.082f, 0.079f), -Vector3.UnitZ, MathF.PI * 0.6f, 0f, Cloth, 14, 8);
        return new Mesh(vertices, indices);
    }

    /// A ball, or the part of one within an angle of its pole, stretched to its radii and narrowed toward the end
    /// away from the pole. Every triangle faces outward, counter-clockwise as the game has them.
    private static void Round(List<Vertex> vertices, List<ushort> indices, Vector3 centre, Vector3 radii, Vector3 pole, float reach, float taper, Vector2 uv, int around, int along)
    {
        var turn = LabourLie.FromTo(Vector3.UnitY, pole);
        var first = vertices.Count;
        for (var ring = 0; ring <= along; ring++)
        {
            var angle = reach * ring / along;
            var (sin, cos) = MathF.SinCos(angle);
            // 1 at the pole, narrower toward the far end.
            var narrow = 1f - taper * (1f - cos) / 2f;
            for (var step = 0; step < around; step++)
            {
                var (s, c) = MathF.SinCos(MathF.Tau * step / around);
                var unit = new Vector3(sin * c, cos, sin * s);
                var at = new Vector3(unit.X * radii.X * narrow, unit.Y * radii.Y, unit.Z * radii.Z * narrow);
                var normal = Vector3.Normalize(new Vector3(unit.X / radii.X, unit.Y / radii.Y, unit.Z / radii.Z));
                vertices.Add(new Vertex(centre + Vector3.Transform(at, turn), Vector3.Normalize(Vector3.Transform(normal, turn)), uv));
            }
        }
        for (var ring = 0; ring < along; ring++)
            for (var step = 0; step < around; step++)
            {
                var a = first + ring * around + step;
                var b = first + ring * around + (step + 1) % around;
                var c = a + around;
                var d = b + around;
                Face(vertices, indices, a, b, c);
                Face(vertices, indices, b, d, c);
            }
    }

    /// One triangle, turned to face the way its corners' normals point. One with no area, at a pole, is left out.
    private static void Face(List<Vertex> vertices, List<ushort> indices, int a, int b, int c)
    {
        var face = Vector3.Cross(vertices[b].At - vertices[a].At, vertices[c].At - vertices[a].At);
        if (face.LengthSquared() < 1e-14f) return;
        var outward = Vector3.Dot(face, vertices[a].Normal + vertices[b].Normal + vertices[c].Normal) > 0;
        indices.Add((ushort)a);
        indices.Add((ushort)(outward ? b : c));
        indices.Add((ushort)(outward ? c : b));
    }

    /// The colours, as the game's plain 32-bit texture: cloth above, skin below.
    public static byte[] Diffuse((byte R, byte G, byte B) cloth, (byte R, byte G, byte B) skin)
        => GameTexture.Write(8, 8, (_, y) => y < 4 ? (cloth.R, cloth.G, cloth.B, (byte)255) : (skin.R, skin.G, skin.B, (byte)255));

    /// A surface with no bumps.
    public static byte[] FlatNormal() => GameTexture.Write(4, 4, (_, _) => (128, 128, 255, 255));

    /// Hardly any shine.
    public static byte[] Matte() => GameTexture.Write(4, 4, (_, _) => (40, 40, 40, 255));
}

/// The game's texture file with one plain 32-bit image and no smaller copies.
public static class GameTexture
{
    public const int HeaderSize = 80;
    private const uint Type2D = 0x00800000;
    private const uint Bgra = 0x1450;

    public static byte[] Write(int width, int height, Func<int, int, (byte R, byte G, byte B, byte A)> pixel)
    {
        var data = new byte[HeaderSize + width * height * 4];
        using var stream = new MemoryStream(data);
        using var w = new BinaryWriter(stream);
        w.Write(Type2D);
        w.Write(Bgra);
        w.Write((ushort)width);
        w.Write((ushort)height);
        w.Write((ushort)1);   // depth
        w.Write((ushort)1);   // one image, no smaller copies
        w.Write(0u); w.Write(0u); w.Write(0u);
        w.Write((uint)HeaderSize);
        stream.Position = HeaderSize;
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var (r, g, b, a) = pixel(x, y);
                w.Write(b); w.Write(g); w.Write(r); w.Write(a);
            }
        return data;
    }
}

/// Writes the game's model file for one rigid mesh hung on one bone, with one material: the layout of the game's own
/// minion models (version 6), which have three copies of the mesh for three distances and two vertex streams.
public static class GameModel
{
    public const uint Version = 0x01000006;
    public const int FileHeaderSize = 68;
    private const int DeclarationSize = 136;
    private const int Lods = 3;
    private const int Stride0 = 16;
    private const int Stride1 = 24;

    /// One vertex element: stream, offset, type, usage.
    private static readonly (byte Stream, byte Offset, byte Type, byte Usage)[] Elements =
    [
        (0, 0, 14, 0),    // position, four halves
        (0, 8, 5, 1),     // bone weights
        (0, 12, 5, 2),    // bone indices
        (1, 0, 14, 3),    // normal, four halves
        (1, 8, 8, 6),     // tangent
        (1, 12, 8, 7),    // colour
        (1, 16, 14, 4),   // texture coordinates, four halves
    ];

    public static byte[] Write(NewbornModel.Mesh mesh, string bone, string material)
    {
        var vertexCount = mesh.Vertices.Count;
        var indexCount = mesh.Indices.Count;
        if (vertexCount is 0 or > ushort.MaxValue || indexCount == 0) throw new ArgumentException("The mesh is empty or too big.", nameof(mesh));

        var vertexBytes = vertexCount * (Stride0 + Stride1);
        var indexBytes = (indexCount * 2 + 15) / 16 * 16;

        // The names: the bone, then the material.
        var names = new MemoryStream();
        var boneOffset = (uint)names.Position;
        names.Write(Encoding.ASCII.GetBytes(bone)); names.WriteByte(0);
        var materialOffset = (uint)names.Position;
        names.Write(Encoding.ASCII.GetBytes(material)); names.WriteByte(0);
        while (names.Length % 4 != 0) names.WriteByte(0);

        var (min, max) = Bounds(mesh);
        var radius = MathF.Max(min.Length(), max.Length());

        var stream = new MemoryStream();
        var w = new BinaryWriter(stream);
        stream.Position = FileHeaderSize;

        for (var d = 0; d < Lods; d++)
        {
            var start = stream.Position;
            foreach (var (s, offset, type, usage) in Elements)
            {
                w.Write(s); w.Write(offset); w.Write(type); w.Write(usage);
                w.Write(0u);
            }
            w.Write((byte)255);
            stream.Position = start + DeclarationSize;
            stream.SetLength(Math.Max(stream.Length, stream.Position));
        }
        var runtimeStart = stream.Position;

        w.Write((ushort)2); w.Write((ushort)0);
        w.Write((uint)names.Length);
        w.Write(names.ToArray());

        // The model's header.
        w.Write(radius);
        w.Write((ushort)Lods);      // meshes
        w.Write((ushort)0);         // attributes
        w.Write((ushort)Lods);      // submeshes
        w.Write((ushort)1);         // materials
        w.Write((ushort)1);         // bones
        w.Write((ushort)Lods);      // bone tables
        w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)0);   // shapes
        w.Write((byte)Lods);
        w.Write((byte)4);           // as the game's minions have it
        w.Write((ushort)0);         // element ids
        w.Write((byte)0);           // terrain shadow meshes
        w.Write((byte)0);
        w.Write(0f); w.Write(0f);   // clip distances
        w.Write((ushort)0);
        w.Write((ushort)0);         // terrain shadow submeshes
        w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0);
        w.Write((ushort)Lods);      // bone table entries in all
        w.Write((ushort)0); w.Write((ushort)0);
        w.Write(new byte[6]);

        // Where each distance's vertices and indices are, known once the rest is written.
        var lodsAt = stream.Position;
        w.Write(new byte[Lods * 60]);

        for (var m = 0; m < Lods; m++)
        {
            w.Write((ushort)vertexCount); w.Write((ushort)0);
            w.Write((uint)indexCount);
            w.Write((ushort)0);          // material
            w.Write((ushort)m);          // its submesh
            w.Write((ushort)1);
            w.Write((ushort)m);          // its bone table
            w.Write(0u);                 // first index
            w.Write(0u); w.Write((uint)(vertexCount * Stride0)); w.Write(0u);
            w.Write((byte)Stride0); w.Write((byte)Stride1); w.Write((byte)0);
            w.Write((byte)2);
        }
        for (var s = 0; s < Lods; s++)
        {
            w.Write(0u);
            w.Write((uint)indexCount);
            w.Write(0u);
            w.Write((ushort)s);          // its bone, in the list after the tables
            w.Write((ushort)1);
        }
        w.Write(materialOffset);
        w.Write(boneOffset);

        // Bone tables: where each one's entries are, counted in fours of bytes from its own line, then the entries.
        for (var t = 0; t < Lods; t++)
        {
            w.Write((ushort)Lods);
            w.Write((ushort)1);
        }
        for (var t = 0; t < Lods; t++)
        {
            w.Write((ushort)0);
            w.Write((ushort)0);          // one entry, filled out to four bytes
        }

        w.Write((uint)(Lods * 2));
        for (var s = 0; s < Lods; s++) w.Write((ushort)0);

        var padding = (int)((16 - (stream.Position + 1 - runtimeStart) % 16) % 16);
        w.Write((byte)padding);
        w.Write(new byte[padding]);

        // The box round the whole model, twice, then none for water and fog, then the bone's.
        for (var box = 0; box < 2; box++)
        {
            w.Write(min.X); w.Write(min.Y); w.Write(min.Z); w.Write(1f);
            w.Write(max.X); w.Write(max.Y); w.Write(max.Z); w.Write(1f);
        }
        w.Write(new byte[64]);
        w.Write(-BoneReach); w.Write(-BoneReach); w.Write(-BoneReach); w.Write(1f);
        w.Write(BoneReach); w.Write(BoneReach); w.Write(BoneReach); w.Write(1f);

        var runtimeSize = stream.Position - runtimeStart;

        var vertexOffsets = new uint[Lods];
        var indexOffsets = new uint[Lods];
        for (var l = 0; l < Lods; l++)
        {
            vertexOffsets[l] = (uint)stream.Position;
            foreach (var v in mesh.Vertices)
            {
                Half4(w, v.At, 1f);
                w.Write((byte)255); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0);
                w.Write(0u);
            }
            foreach (var v in mesh.Vertices)
            {
                Half4(w, v.Normal, 0f);
                var tangent = Tangent(v.Normal);
                w.Write(Unit(tangent.X)); w.Write(Unit(tangent.Y)); w.Write(Unit(tangent.Z)); w.Write((byte)255);
                w.Write((byte)255); w.Write((byte)255); w.Write((byte)128); w.Write((byte)255);
                w.Write((Half)v.Uv.X); w.Write((Half)v.Uv.Y); w.Write((Half)0f); w.Write((Half)0f);
            }
            indexOffsets[l] = (uint)stream.Position;
            foreach (var index in mesh.Indices) w.Write(index);
            w.Write(new byte[indexBytes - indexCount * 2]);
        }

        stream.Position = lodsAt;
        for (var l = 0; l < Lods; l++)
        {
            w.Write((ushort)l); w.Write((ushort)1);
            // Seen from this far it's the next copy: all three are the same, so the distances only have to rise.
            var range = l == 0 ? 4f : l == 1 ? 12f : 0f;
            w.Write(range); w.Write(range);
            for (var other = 0; other < 4; other++)
            {
                // Water, shadow, terrain shadow and fog meshes: none. The game's own files point past the mesh.
                w.Write((ushort)(other == 2 ? 0 : l + 1));
                w.Write((ushort)0);
            }
            w.Write(0u);
            w.Write(indexOffsets[l]);    // edge geometry: none, pointing where the indices start
            w.Write(0u); w.Write(0u);
            w.Write((uint)vertexBytes);
            w.Write((uint)indexBytes);
            w.Write(vertexOffsets[l]);
            w.Write(indexOffsets[l]);
        }

        stream.Position = 0;
        w.Write(Version);
        w.Write((uint)(Lods * DeclarationSize));
        w.Write((uint)runtimeSize);
        w.Write((ushort)Lods);
        w.Write((ushort)1);
        foreach (var offset in vertexOffsets) w.Write(offset);
        foreach (var offset in indexOffsets) w.Write(offset);
        for (var l = 0; l < Lods; l++) w.Write((uint)vertexBytes);
        for (var l = 0; l < Lods; l++) w.Write((uint)indexBytes);
        w.Write((byte)Lods);
        w.Write((byte)1);                // indices can be loaded later, as the game's minions say
        w.Write((byte)0);
        w.Write((byte)0);
        w.Flush();
        return stream.ToArray();
    }

    /// How far from its bone the mesh may be, with room to spare.
    private const float BoneReach = 1f;

    private static (Vector3 Min, Vector3 Max) Bounds(NewbornModel.Mesh mesh)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var v in mesh.Vertices)
        {
            min = Vector3.Min(min, v.At);
            max = Vector3.Max(max, v.At);
        }
        return (min, max);
    }

    private static void Half4(BinaryWriter w, Vector3 v, float last)
    {
        w.Write((Half)v.X); w.Write((Half)v.Y); w.Write((Half)v.Z); w.Write((Half)last);
    }

    /// A direction along the surface, for the shading: any one will do on a surface with no bumps.
    private static Vector3 Tangent(Vector3 normal)
    {
        var across = Vector3.Cross(Vector3.UnitY, normal);
        if (across.LengthSquared() < 1e-6f) across = Vector3.Cross(Vector3.UnitX, normal);
        return Vector3.Normalize(across);
    }

    /// -1 to 1 as a byte.
    private static byte Unit(float value) => (byte)Math.Clamp(MathF.Round((value * 0.5f + 0.5f) * 255f), 0f, 255f);
}

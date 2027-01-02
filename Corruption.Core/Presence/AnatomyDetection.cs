using System.Text;

namespace Corruption.Core;

public sealed record AnatomyDetection(BodyFlags Flags, string[] Bones)
{
    // IVCS names in the model string table are zero-terminated.
    public static AnatomyDetection Scan(ReadOnlySpan<byte> data)
    {
        var flags = BodyFlags.None;
        var bones = new List<string>();
        int start;
        while ((start = data.IndexOf("iv_"u8)) >= 0)
        {
            var name = data[start..];
            data = name[3..];
            var end = name[..Math.Min(64, name.Length)].IndexOf((byte)0);
            if (end < 0) continue;
            name = name[..end];
            if (name.StartsWith("iv_ochinko_"u8) || name.StartsWith("iv_funyachin_"u8))
                flags |= BodyFlags.Penis;
            else if (name.StartsWith("iv_omanko"u8) || name.StartsWith("iv_kuritto"u8))
                flags |= BodyFlags.Vagina;
            else continue;
            var bone = Encoding.ASCII.GetString(name);
            if (!bones.Contains(bone)) bones.Add(bone);
        }
        return new(flags, bones.ToArray());
    }
}

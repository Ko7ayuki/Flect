using System.Buffers.Binary;
using System.IO.Hashing;

namespace Flect.Font.Sfnt;

internal static class FontCollection
{
    public const uint Signature = 0x74746366;

    private const int MaxFaces = 4096;

    public static bool IsCollection(ReadOnlySpan<byte> data) =>
        data.Length >= 4 && BinaryPrimitives.ReadUInt32BigEndian(data) == Signature;

    public static List<SfntFont> Read(byte[] data)
    {
        var reader = new FontReader(data);
        if (reader.U32() != Signature) throw FontError.Damaged();
        reader.U16();
        reader.U16();
        var count = reader.U32();
        if (count == 0 || count > MaxFaces) throw FontError.Damaged();

        var faces = new List<SfntFont>((int)count);
        for (int index = 0; index < count; index++)
        {
            var offset = reader.U32();
            if (offset >= data.Length) throw FontError.Damaged();
            faces.Add(SfntFont.Read(data, (int)offset));
        }
        return faces;
    }

    public static (byte[] Data, int SharedTables) Write(IReadOnlyList<SfntFont> faces)
    {
        if (faces.Count == 0) throw FontError.Damaged();

        var directorySize = 0;
        foreach (var face in faces) directorySize += 12 + 16 * face.Tables.Count;
        var headerSize = 12 + 4 * faces.Count;

        var unique = new List<byte[]>();
        var byHash = new Dictionary<ulong, List<int>>();
        var references = new List<int[]>(faces.Count);
        var shared = 0;
        foreach (var face in faces)
        {
            var slots = new int[face.Tables.Count];
            var position = 0;
            foreach (var data in face.Tables.Values)
            {
                var hash = XxHash64.HashToUInt64(data);
                if (!byHash.TryGetValue(hash, out var candidates)) byHash[hash] = candidates = [];

                var match = candidates.FirstOrDefault(candidate => unique[candidate].AsSpan().SequenceEqual(data), -1);
                if (match < 0)
                {
                    match = unique.Count;
                    unique.Add(data);
                    candidates.Add(match);
                }
                else
                {
                    shared++;
                }
                slots[position++] = match;
            }
            references.Add(slots);
        }

        var offsets = new uint[unique.Count];
        long cursor = headerSize + directorySize;
        for (int index = 0; index < unique.Count; index++)
        {
            cursor = (cursor + 3) & ~3L;
            if (cursor > uint.MaxValue) throw FontError.Damaged();
            offsets[index] = (uint)cursor;
            cursor += unique[index].Length;
        }

        var writer = new FontWriter((int)Math.Min(int.MaxValue, cursor + 4));
        writer.U32(Signature);
        writer.U16(1);
        writer.U16(0);
        writer.U32((uint)faces.Count);

        var directoryOffset = headerSize;
        foreach (var face in faces)
        {
            writer.U32((uint)directoryOffset);
            directoryOffset += 12 + 16 * face.Tables.Count;
        }

        for (int faceIndex = 0; faceIndex < faces.Count; faceIndex++)
        {
            var face = faces[faceIndex];
            var count = face.Tables.Count;
            var (searchRange, entrySelector, rangeShift) = SfntFont.SearchParameters(count, 16);
            writer.U32(face.Version);
            writer.U16(count);
            writer.U16(searchRange);
            writer.U16(entrySelector);
            writer.U16(rangeShift);

            var position = 0;
            foreach (var (tag, data) in face.Tables)
            {
                var slot = references[faceIndex][position++];
                writer.U32(SfntFont.TagValue(tag));
                writer.U32(TableChecksum(tag, data));
                writer.U32(offsets[slot]);
                writer.U32((uint)data.Length);
            }
        }

        for (int index = 0; index < unique.Count; index++)
        {
            writer.Align(4);
            if (writer.Length != offsets[index]) throw new InvalidOperationException("Collection layout mismatch.");
            writer.Bytes(unique[index]);
        }
        writer.Align(4);
        return (writer.ToArray(), shared);
    }

    private static uint TableChecksum(string tag, byte[] data)
    {
        if (tag != "head" || data.Length < 12) return SfntFont.Checksum(data);
        var copy = (byte[])data.Clone();
        copy.AsSpan(8, 4).Clear();
        return SfntFont.Checksum(copy);
    }
}

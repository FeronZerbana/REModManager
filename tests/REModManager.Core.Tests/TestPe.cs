using System.Buffers.Binary;
using System.Text;

namespace REModManager.Core.Tests;

/// <summary>Writes the smallest PE file the inspector can read: headers, one section, an export table.</summary>
internal static class TestPe
{
    private const int SectionOffset = 0x200;
    private const int SectionAddress = 0x1000;

    public static byte[] Build(bool x64 = false, string payload = "", params string[] exports)
    {
        var section = Section(exports, payload);
        var optionalSize = x64 ? 240 : 224;
        var file = new byte[SectionOffset + Align(section.Length)];
        var span = file.AsSpan();
        "MZ"u8.CopyTo(span);
        Write32(span, 0x3C, 0x40);
        "PE\0\0"u8.CopyTo(span[0x40..]);
        Write16(span, 0x44, x64 ? 0x8664 : 0x014C);
        Write16(span, 0x46, 1);
        Write16(span, 0x54, optionalSize);
        Write16(span, 0x56, 0x2102);

        const int optional = 0x58;
        Write16(span, optional, x64 ? 0x20B : 0x10B);
        Write32(span, optional + 32, 0x1000);
        Write32(span, optional + 36, 0x200);
        Write32(span, optional + 56, 0x2000);
        Write32(span, optional + 60, SectionOffset);
        var directories = optional + (x64 ? 112 : 96);
        Write32(span, directories - 4, 16);
        if (exports.Length > 0)
        {
            Write32(span, directories, SectionAddress);
            Write32(span, directories + 4, section.Length);
        }

        var header = optional + optionalSize;
        ".rdata"u8.CopyTo(span[header..]);
        Write32(span, header + 8, section.Length);
        Write32(span, header + 12, SectionAddress);
        Write32(span, header + 16, Align(section.Length));
        Write32(span, header + 20, SectionOffset);
        section.CopyTo(span[SectionOffset..]);
        return file;
    }

    private static byte[] Section(string[] exports, string payload)
    {
        const int directorySize = 40;
        var namesOffset = directorySize + 4 * exports.Length;
        var strings = new MemoryStream();
        var pointers = new int[exports.Length];
        for (var i = 0; i < exports.Length; i++)
        {
            pointers[i] = SectionAddress + namesOffset + (int)strings.Length;
            strings.Write(Encoding.ASCII.GetBytes(exports[i] + "\0"));
        }

        strings.Write(Encoding.ASCII.GetBytes("\0" + payload + "\0"));
        var section = new byte[namesOffset + strings.Length];
        Write32(section, 24, exports.Length);
        Write32(section, 32, SectionAddress + directorySize);
        for (var i = 0; i < exports.Length; i++) Write32(section, directorySize + 4 * i, pointers[i]);
        strings.ToArray().CopyTo(section, namesOffset);
        return section;
    }

    private static int Align(int length) => (length + 0x1FF) & ~0x1FF;

    private static void Write16(Span<byte> span, int offset, int value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(span[offset..], (ushort)value);

    private static void Write32(Span<byte> span, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(span[offset..], value);
}

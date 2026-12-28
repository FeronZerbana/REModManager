using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Text;
using REModManager.Core.Common;
using REModManager.Core.Games;

namespace REModManager.Infrastructure.Games;

public sealed record PeInfo(
    BinaryArchitecture Architecture,
    IReadOnlyList<string> Exports,
    string? ProductName,
    Version? Version);

public interface IPeInspector
{
    PeInfo Inspect(string path);
}

/// <summary>Reads Windows binaries without loading them.</summary>
public sealed class PeInspector : IPeInspector
{
    private const int MaximumExports = 8192;

    public PeInfo Inspect(string path)
    {
        try
        {
            using var reader = new PEReader(File.OpenRead(path));
            var headers = reader.PEHeaders;
            var architecture = headers.CoffHeader.Machine switch
            {
                Machine.I386 => BinaryArchitecture.X86,
                Machine.Amd64 => BinaryArchitecture.X64,
                _ => BinaryArchitecture.Unknown,
            };
            // Version resources are only readable on Windows; elsewhere both values are null.
            var info = FileVersionInfo.GetVersionInfo(path);
            var version = info.FileVersion is null
                ? null
                : new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);
            return new PeInfo(architecture, ReadExports(reader), info.ProductName, version);
        }
        catch (BadImageFormatException exception)
        {
            throw new ModManagerException($"{Path.GetFileName(path)} is not a valid Windows binary.", exception);
        }
    }

    private static List<string> ReadExports(PEReader reader)
    {
        var names = new List<string>();
        var directory = reader.PEHeaders.PEHeader?.ExportTableDirectory;
        if (directory is not { RelativeVirtualAddress: > 0, Size: > 0 }) return names;

        var table = reader.GetSectionData(directory.Value.RelativeVirtualAddress).GetReader();
        table.Offset = 24;
        var count = table.ReadInt32();
        table.Offset = 32;
        var namesAddress = table.ReadInt32();
        if (count is <= 0 or > MaximumExports) return names;

        var pointers = reader.GetSectionData(namesAddress).GetReader();
        for (var i = 0; i < count; i++)
        {
            var text = reader.GetSectionData(pointers.ReadInt32()).GetReader();
            var length = text.IndexOf(0);
            if (length > 0) names.Add(Encoding.ASCII.GetString(text.ReadBytes(length)));
        }

        return names;
    }
}

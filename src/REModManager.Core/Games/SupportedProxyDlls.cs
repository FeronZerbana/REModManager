namespace REModManager.Core.Games;

/// <summary>Official proxy DLL names published by ThirteenAG/Ultimate-ASI-Loader.</summary>
public static class SupportedProxyDlls
{
    public static IReadOnlyList<string> Win32 { get; } =
    [
        "bink2w32.dll",
        "binkw32.dll",
        "d3d8.dll",
        "d3d9.dll",
        "d3d10.dll",
        "d3d11.dll",
        "d3d12.dll",
        "ddraw.dll",
        "dinput.dll",
        "dinput8.dll",
        "dsound.dll",
        "dxgi.dll",
        "msacm32.dll",
        "msvfw32.dll",
        "version.dll",
        "vorbisFile.dll",
        "winhttp.dll",
        "wininet.dll",
        "winmm.dll",
        "xinput1_1.dll",
        "xinput1_2.dll",
        "xinput1_3.dll",
        "xinput1_4.dll",
        "xinput9_1_0.dll",
        "xinputuap.dll",
        "xlive.dll",
    ];

    public static IReadOnlyList<string> X64 { get; } =
    [
        "bink2w64.dll",
        "binkw64.dll",
        "d3d9.dll",
        "d3d10.dll",
        "d3d11.dll",
        "d3d12.dll",
        "dinput8.dll",
        "dsound.dll",
        "dxgi.dll",
        "version.dll",
        "winhttp.dll",
        "wininet.dll",
        "winmm.dll",
        "xinput1_1.dll",
        "xinput1_2.dll",
        "xinput1_3.dll",
        "xinput1_4.dll",
        "xinput9_1_0.dll",
        "xinputuap.dll",
    ];

    public static IReadOnlyList<string> ForArchitecture(BinaryArchitecture architecture) => architecture switch
    {
        BinaryArchitecture.X86 => Win32,
        BinaryArchitecture.X64 => X64,
        _ => Win32,
    };

    public static bool IsSupported(BinaryArchitecture architecture, string proxyDll) =>
        ForArchitecture(architecture).Contains(proxyDll, StringComparer.OrdinalIgnoreCase);
}

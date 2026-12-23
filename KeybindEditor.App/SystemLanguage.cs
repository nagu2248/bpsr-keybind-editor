using System.Runtime.InteropServices;
using KeybindEditor.Core;

namespace KeybindEditor.App;

/// <summary>OS の表示言語。<c>InvariantGlobalization</c> の下では <c>CultureInfo</c> から読めない。</summary>
internal static class SystemLanguage
{
    private const int PrimaryLanguageMask = 0x3FF;

    /// <summary>Win32 の <c>LANG_JAPANESE</c></summary>
    private const int LangJapanese = 0x11;

    public static Language Get() =>
        !OperatingSystem.IsWindows() || (GetUserDefaultUILanguage() & PrimaryLanguageMask) == LangJapanese ? Language.Japanese : Language.English;

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();
}

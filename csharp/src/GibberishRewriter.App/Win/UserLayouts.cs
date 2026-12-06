using System.Globalization;
using System.Security;
using Microsoft.Win32;

namespace GibberishRewriter.App.Win;

/// <summary>The layouts the user chose, read from HKCU\Control Panel\International\User Profile. GetKeyboardLayoutList
/// also returns layouts Windows loaded from the sign-in screen after a resume through the lock screen, so "auto"
/// prefers the layouts listed here.</summary>
internal static class UserLayouts
{
    public const string ProfileKey = @"Control Panel\International\User Profile";
    public const string KeyboardLayoutsKey = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";

    private const uint ImeMask = 0xF0000000;
    private const uint ImePrefix = 0xE0000000;
    private const uint BaseLayoutMask = 0xFFFF0000;

    /// <summary>The HKL of an input method tip <c>LANG:KLID</c> (four and eight hex digits), or null when
    /// <paramref name="tip"/> is not a tip or its variant has no usable Layout Id. A base layout and an IME need no
    /// lookup; a variant such as 00010409 asks <paramref name="layoutIdOf"/> for the Layout Id of its KLID (eight
    /// uppercase hex digits).</summary>
    public static uint? ToHkl(string tip, Func<string, string?> layoutIdOf)
    {
        if (tip.Length != 13 || tip[4] != ':' || !IsHex(tip.AsSpan(0, 4)) || !IsHex(tip.AsSpan(5)))
        {
            return null;
        }
        var lang = uint.Parse(tip.AsSpan(0, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        var klid = uint.Parse(tip.AsSpan(5), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        if ((klid & ImeMask) == ImePrefix)
        {
            return klid;
        }
        if ((klid & BaseLayoutMask) == 0)
        {
            return (klid << 16) | lang;
        }
        var layoutId = layoutIdOf(klid.ToString("X8", CultureInfo.InvariantCulture));
        if (layoutId is null || layoutId.Length is 0 or > 4 || !IsHex(layoutId))
        {
            return null;
        }
        var id = uint.Parse(layoutId, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return ((0xF000u | (id & 0x0FFF)) << 16) | lang;
    }

    /// <summary>The HKLs of every tip under every language of the user profile. Read-only; a missing key, denied access
    /// or a value of another type gives fewer HKLs, so this never throws.</summary>
    public static IReadOnlySet<uint> Read()
    {
        var result = new HashSet<uint>();
        try
        {
            using var profile = Registry.CurrentUser.OpenSubKey(ProfileKey);
            if (profile is not null)
            {
                foreach (var language in profile.GetSubKeyNames())
                {
                    AddLanguage(profile, language, result);
                }
            }
        }
        catch (Exception exception) when (IsRegistryProblem(exception))
        {
        }
        return result;
    }

    private static void AddLanguage(RegistryKey profile, string language, HashSet<uint> result)
    {
        try
        {
            using var key = profile.OpenSubKey(language);
            foreach (var name in key?.GetValueNames() ?? [])
            {
                if (ToHkl(name, LayoutIdOf) is { } hkl)
                {
                    result.Add(hkl);
                }
            }
        }
        catch (Exception exception) when (IsRegistryProblem(exception))
        {
        }
    }

    private static string? LayoutIdOf(string klid)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"{KeyboardLayoutsKey}\{klid}");
            return key?.GetValue("Layout Id") as string;
        }
        catch (Exception exception) when (IsRegistryProblem(exception))
        {
            return null;
        }
    }

    private static bool IsRegistryProblem(Exception exception) =>
        exception is UnauthorizedAccessException or SecurityException or IOException;

    private static bool IsHex(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }
        return true;
    }
}

using System.Globalization;

namespace GibberishRewriter.App.Win;

/// <summary>Either a pair or the notification that explains why there is none.</summary>
internal sealed record PairResolution(LayoutPair? Pair, string? Error);

/// <summary>The <c>layouts</c> setting: "auto" or explicit HKL values, checked against the installed layouts. "auto"
/// takes the one layout of the script among the user's own layouts, or among all installed layouts when the user has
/// none of that script loaded. Explicit values ignore the user's list. Pure.</summary>
internal static class LayoutPairResolver
{
    /// <param name="installed">Each installed layout with what its KeyA types plain.</param>
    /// <param name="userLayouts">The HKLs of the layouts the user chose (<see cref="UserLayouts.Read"/>); null means none.</param>
    public static PairResolution Resolve(
        string latinSetting,
        string arabicSetting,
        IReadOnlyList<(uint Hkl, string KeyA)> installed,
        IReadOnlySet<uint>? userLayouts = null)
    {
        var (latin, latinError) = Pick(latinSetting, installed, userLayouts, char.IsAsciiLetter);
        if (latinError is not null)
        {
            return new PairResolution(null, latinError);
        }
        var (arabic, arabicError) = Pick(arabicSetting, installed, userLayouts, IsArabicLetter);
        if (arabicError is not null)
        {
            return new PairResolution(null, arabicError);
        }
        return latin == arabic
            ? new PairResolution(null, AppMessages.LayoutsSame)
            : new PairResolution(new LayoutPair(latin, arabic), null);
    }

    private static (uint Hkl, string? Error) Pick(
        string setting,
        IReadOnlyList<(uint Hkl, string KeyA)> installed,
        IReadOnlySet<uint>? userLayouts,
        Func<char, bool> isScriptLetter)
    {
        if (setting == "auto")
        {
            var matches = installed.Where(layout => layout.KeyA.Length == 1 && isScriptLetter(layout.KeyA[0])).ToList();
            var own = matches.Where(layout => userLayouts?.Contains(layout.Hkl) == true).ToList();
            var candidates = own.Count > 0 ? own : matches;
            return candidates.Count == 1 ? (candidates[0].Hkl, null) : (0, AppMessages.LayoutsNotFound);
        }
        var hkl = Hkl.Parse(setting);
        return installed.Any(layout => layout.Hkl == hkl) ? (hkl, null) : (0, AppMessages.LayoutNotInstalled(setting));
    }

    /// <summary>The same test as TextConverter: U+0600–U+06FF with a letter category.</summary>
    private static bool IsArabicLetter(char c) =>
        c is >= '؀' and <= 'ۿ'
        && CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.UppercaseLetter
            or UnicodeCategory.LowercaseLetter
            or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter
            or UnicodeCategory.OtherLetter;
}

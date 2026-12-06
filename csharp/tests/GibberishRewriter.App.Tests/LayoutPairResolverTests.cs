using GibberishRewriter.App.Win;

namespace GibberishRewriter.App.Tests;

public class LayoutPairResolverTests
{
    private const uint English = 0x04090409;
    private const uint Arabic = 0x04012C01;
    private const uint German = 0x04070407;
    private const uint Russian = 0x04190419;

    private static readonly (uint Hkl, string KeyA)[] UserLayouts = [(English, "a"), (Arabic, "ش")];

    [Fact]
    public void Auto_picks_the_one_Latin_and_the_one_Arabic_layout()
    {
        var result = LayoutPairResolver.Resolve("auto", "auto", UserLayouts);
        Assert.Equal(new LayoutPair(English, Arabic), result.Pair);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Auto_ignores_layouts_of_other_scripts() =>
        Assert.Equal(
            new LayoutPair(English, Arabic),
            LayoutPairResolver.Resolve("auto", "auto", [(Russian, "ф"), .. UserLayouts]).Pair);

    [Fact]
    public void Auto_with_two_Latin_layouts_asks_for_explicit_values()
    {
        var result = LayoutPairResolver.Resolve("auto", "auto", [(German, "a"), .. UserLayouts]);
        Assert.Null(result.Pair);
        Assert.Equal(AppMessages.LayoutsNotFound, result.Error);
    }

    [Fact]
    public void Auto_without_an_Arabic_layout_asks_for_explicit_values() =>
        Assert.Equal(AppMessages.LayoutsNotFound, LayoutPairResolver.Resolve("auto", "auto", [(English, "a")]).Error);

    [Fact]
    public void An_explicit_value_chooses_among_several_Latin_layouts() =>
        Assert.Equal(
            new LayoutPair(German, Arabic),
            LayoutPairResolver.Resolve("04070407", "auto", [(German, "a"), .. UserLayouts]).Pair);

    [Fact]
    public void An_explicit_layout_that_is_not_installed_keeps_the_app_disabled() =>
        Assert.Equal(
            AppMessages.LayoutNotInstalled("040C040C"),
            LayoutPairResolver.Resolve("040C040C", "auto", UserLayouts).Error);

    [Fact]
    public void The_same_layout_twice_is_rejected() =>
        Assert.Equal(AppMessages.LayoutsSame, LayoutPairResolver.Resolve("04090409", "04090409", UserLayouts).Error);

    /// <summary>What GetKeyboardLayoutList returns after a resume through the lock screen: the user's two layouts
    /// plus two en-GB layouts that Windows loaded from the sign-in screen.</summary>
    private static readonly (uint Hkl, string KeyA)[] Phantom =
        [(English, "a"), (Arabic, "ش"), (0x08090809, "a"), (0x04090809, "a")];

    private static readonly HashSet<uint> Own = [English, Arabic];

    [Fact]
    public void Auto_picks_from_the_users_own_layouts_when_others_were_loaded_too()
    {
        var result = LayoutPairResolver.Resolve("auto", "auto", Phantom, Own);
        Assert.Equal(new LayoutPair(English, Arabic), result.Pair);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Auto_without_the_users_layouts_still_sees_the_phantom_layouts_as_ambiguous()
    {
        var result = LayoutPairResolver.Resolve("auto", "auto", Phantom);
        Assert.Null(result.Pair);
        Assert.Equal(AppMessages.LayoutsNotFound, result.Error);
    }

    [Fact]
    public void Auto_falls_back_to_all_loaded_layouts_of_a_script_the_user_has_none_of() =>
        Assert.Equal(
            new LayoutPair(English, Arabic),
            LayoutPairResolver.Resolve("auto", "auto", UserLayouts, new HashSet<uint> { English }).Pair);

    [Fact]
    public void Auto_ignores_user_layouts_that_are_not_loaded() =>
        Assert.Equal(
            new LayoutPair(English, Arabic),
            LayoutPairResolver.Resolve("auto", "auto", UserLayouts, new HashSet<uint> { German, English, Arabic }).Pair);

    [Fact]
    public void Auto_with_two_Latin_layouts_the_user_really_has_asks_for_explicit_values()
    {
        var result = LayoutPairResolver.Resolve(
            "auto", "auto", [(German, "a"), .. UserLayouts], new HashSet<uint> { German, English, Arabic });
        Assert.Null(result.Pair);
        Assert.Equal(AppMessages.LayoutsNotFound, result.Error);
    }

    [Fact]
    public void An_explicit_value_ignores_the_users_list() =>
        Assert.Equal(new LayoutPair(0x08090809, Arabic), LayoutPairResolver.Resolve("08090809", "auto", Phantom, Own).Pair);
}

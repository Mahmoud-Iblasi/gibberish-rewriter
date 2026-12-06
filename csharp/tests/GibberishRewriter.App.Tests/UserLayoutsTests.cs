using GibberishRewriter.App.Win;

namespace GibberishRewriter.App.Tests;

public class UserLayoutsTests
{
    private static string? NoLookup(string klid) => throw new InvalidOperationException($"Unexpected lookup of {klid}.");

    [Theory]
    [InlineData("0409:00000409", 0x04090409u)]
    [InlineData("2C01:00000401", 0x04012C01u)]
    [InlineData("2c01:00000401", 0x04012C01u)]
    [InlineData("0809:00000409", 0x04090809u)]
    [InlineData("0809:00000809", 0x08090809u)]
    public void A_base_layout_puts_its_KLID_in_the_high_word_and_the_language_in_the_low_word(string tip, uint expected) =>
        Assert.Equal(expected, UserLayouts.ToHkl(tip, NoLookup));

    [Theory]
    [InlineData("0409:00010409", "0002", 0xF0020409u)]
    [InlineData("0401:00010401", "0028", 0xF0280401u)]
    [InlineData("0401:00010401", "28", 0xF0280401u)]
    public void A_variant_layout_takes_its_Layout_Id_from_the_registry(string tip, string layoutId, uint expected) =>
        Assert.Equal(expected, UserLayouts.ToHkl(tip, _ => layoutId));

    [Fact]
    public void The_lookup_receives_the_KLID_as_eight_uppercase_hex_digits()
    {
        string? received = null;
        var hkl = UserLayouts.ToHkl("0409:00010409", klid =>
        {
            received = klid;
            return "0002";
        });
        Assert.Equal(0xF0020409u, hkl);
        Assert.Equal("00010409", received);

        UserLayouts.ToHkl("0407:0001040a", klid =>
        {
            received = klid;
            return "0002";
        });
        Assert.Equal("0001040A", received);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("zz")]
    [InlineData("12345")]
    [InlineData("")]
    public void A_variant_layout_without_a_usable_Layout_Id_has_no_HKL(string? layoutId) =>
        Assert.Null(UserLayouts.ToHkl("0409:00010409", _ => layoutId));

    [Fact]
    public void An_IME_layout_is_its_own_HKL_without_a_lookup() =>
        Assert.Equal(0xE0010411u, UserLayouts.ToHkl("0411:E0010411", NoLookup));

    [Theory]
    [InlineData("CachedLanguageName")]
    [InlineData("FeaturesToInstall")]
    [InlineData("0411:{03B5835F-F03C-411B-9CE2-AA23E1171E36}{A76C93D9-5523-4E90-AAFA-4DB112F9AC76}")]
    [InlineData("0409")]
    [InlineData("0409:0409")]
    [InlineData("04090:00000409")]
    [InlineData("")]
    [InlineData("0409:000004090")]
    [InlineData("0409-00000409")]
    [InlineData("0409:0000040٩")]
    public void A_name_that_is_not_a_tip_has_no_HKL(string name) =>
        Assert.Null(UserLayouts.ToHkl(name, NoLookup));

    [IntegrationFact]
    public void Read_shares_a_layout_with_the_installed_ones()
    {
        var own = UserLayouts.Read();
        Assert.Contains(LayoutReader.InstalledLayouts(), own.Contains);
    }
}

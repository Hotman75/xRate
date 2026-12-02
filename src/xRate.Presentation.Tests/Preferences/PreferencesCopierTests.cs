using xRate.Core.Settings;
using xRate.Presentation.Preferences;

namespace xRate.Presentation.Tests.Preferences;

/// <summary>The deep copy goes through the tolerant <see cref="FeePresetJsonConverter"/> (SYSLIB1220 fix, phase 7b).</summary>
public class PreferencesCopierTests
{
    [Fact]
    public void Copy_UnknownFeePreset_IsWrittenAsNoneInsteadOfANumber()
    {
        var source = new AppPreferences { Fees = new FeePreferences { Enabled = true, Percent = 1.5, Preset = (FeePreset)99 } };

        var copy = PreferencesCopier.Copy(source);

        Assert.Equal(FeePreset.None, copy.Fees.Preset);
        Assert.True(copy.Fees.Enabled);
        Assert.Equal(1.5, copy.Fees.Percent);
    }

    [Theory]
    [InlineData(FeePreset.None)]
    [InlineData(FeePreset.Bank)]
    [InlineData(FeePreset.Custom)]
    public void Copy_KnownFeePreset_IsKept(FeePreset preset)
    {
        var source = new AppPreferences { Fees = new FeePreferences { Preset = preset } };

        Assert.Equal(preset, PreferencesCopier.Copy(source).Fees.Preset);
    }
}

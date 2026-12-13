using GreekFlow.Core;

namespace GreekFlow.Tests;

/// <summary>Loads the embedded dictionaries once for all tests in a class.</summary>
public sealed class ConverterFixture
{
    public GreeklishConverter Converter { get; } = GreeklishConverter.LoadEmbedded();

    public string? Convert(string typed) => Converter.Convert(typed)?.Text;
}

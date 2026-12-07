using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;
using StackDuel.Api.Configuration;

namespace StackDuel.Api.Tests.Configuration;

public class KeyVaultConfigurationTests
{
    private const string VaultUri = "https://kv-sd-prod-centralus-01.vault.azure.net/";

    private static IConfigurationBuilder WithUri(string? uri)
    {
        ConfigurationBuilder builder = new();

        if (uri is not null)
            builder.AddInMemoryCollection([new KeyValuePair<string, string?>("KeyVault:Uri", uri)]);

        return builder;
    }

    private static int SourcesAddedFor(string? uri)
    {
        IConfigurationBuilder builder = WithUri(uri);
        int before = builder.Sources.Count;

        builder.AddKeyVaultIfConfigured();

        return builder.Sources.Count - before;
    }

    [Fact]
    public void NoUriConfigured_AddsNothing()
    {
        Assert.Equal(0, SourcesAddedFor(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void BlankUri_AddsNothing(string uri)
    {
        Assert.Equal(0, SourcesAddedFor(uri));
    }

    [Theory]
    [InlineData("not-a-uri")]
    [InlineData("/relative/path")]
    [InlineData("vault.azure.net")]
    public void UriThatIsNotAbsolute_AddsNothing(string uri)
    {
        Assert.Equal(0, SourcesAddedFor(uri));
    }

    [Fact]
    public void AbsoluteUri_AddsOneConfigurationSource()
    {
        Assert.Equal(1, SourcesAddedFor(VaultUri));
    }

    [Fact]
    public void AbsoluteUri_KeepsTheExistingSources()
    {
        IConfigurationBuilder builder = WithUri(VaultUri);

        builder.AddKeyVaultIfConfigured();

        Assert.Equal(2, builder.Sources.Count);
        Assert.IsType<MemoryConfigurationSource>(builder.Sources[0]);
    }

    [Fact]
    public void AbsoluteUri_AddsTheVaultAfterTheExistingSources()
    {
        IConfigurationBuilder builder = WithUri(VaultUri);

        builder.AddKeyVaultIfConfigured();

        Assert.IsNotType<MemoryConfigurationSource>(builder.Sources[^1]);
    }
}
using StackDuel.Domain.ExecutionAssets.Entities;
using StackDuel.Domain.ExecutionAssets.Exceptions;
using StackDuel.Domain.ExecutionAssets.ValueObjects;

namespace StackDuel.Domain.Tests.ExecutionAssets;

public class AdditionalFileBundleNameTests
{
    [Fact]
    public void Constructor_ValidValue_SetsValue()
    {
        Assert.Equal("fixtures.zip", new AdditionalFileBundleName("fixtures.zip").Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_EmptyOrWhitespace_Throws(string value)
    {
        Assert.Throws<InvalidAdditionalFileBundleNameException>(() => new AdditionalFileBundleName(value));
    }

    [Fact]
    public void Constructor_AtMinLength_Succeeds()
    {
        Assert.Equal("a", new AdditionalFileBundleName(new string('a', AdditionalFileBundleName.MinLength)).Value);
    }

    [Fact]
    public void Constructor_AtMaxLength_Succeeds()
    {
        var name = new AdditionalFileBundleName(new string('a', AdditionalFileBundleName.MaxLength));

        Assert.Equal(AdditionalFileBundleName.MaxLength, name.Value.Length);
    }

    [Fact]
    public void Constructor_OneAboveMaxLength_Throws()
    {
        Assert.Throws<InvalidAdditionalFileBundleNameException>(() =>
            new AdditionalFileBundleName(new string('a', AdditionalFileBundleName.MaxLength + 1))
        );
    }

    [Fact]
    public void ImplicitOperator_ReturnsTheStringValue()
    {
        string value = new AdditionalFileBundleName("fixtures.zip");

        Assert.Equal("fixtures.zip", value);
    }

    [Fact]
    public void ToString_MatchesTheValue()
    {
        Assert.Equal("fixtures.zip", new AdditionalFileBundleName("fixtures.zip").ToString());
    }

    [Fact]
    public void Equality_SameValue_AreEqual()
    {
        Assert.Equal(new AdditionalFileBundleName("fixtures.zip"), new AdditionalFileBundleName("fixtures.zip"));
    }

    [Fact]
    public void Equality_DifferentValue_AreNotEqual()
    {
        Assert.NotEqual(new AdditionalFileBundleName("fixtures.zip"), new AdditionalFileBundleName("other.zip"));
    }
}

public class AdditionalFileBundleTests
{
    private static readonly AdditionalFileBundleName Name = new("fixtures.zip");

    [Fact]
    public void Constructor_ValidContent_SetsNameContentAndCreatedAt()
    {
        var bundle = new AdditionalFileBundle(Name, [1, 2, 3]);

        Assert.Equal(Name, bundle.Name);
        Assert.Equal<byte[]>([1, 2, 3], bundle.Content);
        Assert.NotEqual(default, bundle.CreatedAt);
    }

    [Fact]
    public void Constructor_NullName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new AdditionalFileBundle(null!, [1]));
    }

    [Fact]
    public void Constructor_EmptyContent_Throws()
    {
        Assert.Throws<InvalidAdditionalFileBundleContentException>(() => new AdditionalFileBundle(Name, []));
    }

    [Fact]
    public void Constructor_NullContent_Throws()
    {
        Assert.Throws<InvalidAdditionalFileBundleContentException>(() => new AdditionalFileBundle(Name, null!));
    }

    [Fact]
    public void UpdateContent_ReplacesTheContent()
    {
        var bundle = new AdditionalFileBundle(Name, [1]);

        bundle.UpdateContent([9, 8]);

        Assert.Equal<byte[]>([9, 8], bundle.Content);
    }

    [Fact]
    public void UpdateContent_EmptyContent_ThrowsAndLeavesTheOriginal()
    {
        var bundle = new AdditionalFileBundle(Name, [1]);

        Assert.Throws<InvalidAdditionalFileBundleContentException>(() => bundle.UpdateContent([]));
        Assert.Equal<byte[]>([1], bundle.Content);
    }
}
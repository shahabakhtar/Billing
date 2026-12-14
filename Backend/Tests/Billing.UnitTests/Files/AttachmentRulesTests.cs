using Billing.Application.Exceptions;
using Billing.Application.Files;

namespace Billing.UnitTests.Files;

public class AttachmentRulesTests
{
    private static readonly byte[] Pdf = "%PDF-1.7 receipt"u8.ToArray();
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0];

    [Fact]
    public void Pdf_Png_AndJpg_AreAccepted()
    {
        Assert.Equal("application/pdf", AttachmentRules.Check("slip.PDF", Pdf, "attachment"));
        Assert.Equal("image/png", AttachmentRules.Check("slip.png", Png, "attachment"));
        Assert.Equal("image/jpeg", AttachmentRules.Check("slip.jpeg", Jpg, "attachment"));
    }

    [Theory]
    [InlineData("slip.exe")]
    [InlineData("slip")]
    [InlineData("slip.png")]
    public void AnotherType_OrContentThatDoesNotMatchTheName_IsRefused(string fileName)
    {
        var error = Assert.Throws<ModelValidationException>(() => AttachmentRules.Check(fileName, Pdf, "receipt"));

        Assert.Equal(AttachmentRules.TypeMessage, Assert.Single(error.Errors));
        Assert.Equal("receipt", Assert.Single(error.Keys));
    }

    [Fact]
    public void AnEmptyOrOversizedFile_IsRefused()
    {
        Assert.Throws<ModelValidationException>(() => AttachmentRules.Check("slip.pdf", [], "attachment"));

        var large = new byte[AttachmentRules.MaxSizeBytes + 1];
        Pdf.CopyTo(large, 0);
        var error = Assert.Throws<ModelValidationException>(() => AttachmentRules.Check("slip.pdf", large, "attachment"));
        Assert.Equal(AttachmentRules.SizeMessage, Assert.Single(error.Errors));
    }

    [Theory]
    [InlineData("deposit slip.PDF", "deposit-slip.pdf")]
    [InlineData("..\\..\\secret.png", "secret.png")]
    [InlineData("../../.jpg", "file.jpg")]
    public void TheStoredName_HasNoFoldersOrSpecialCharacters(string uploaded, string expected)
    {
        Assert.Equal(expected, AttachmentPath.SafeName(uploaded));
    }

    [Fact]
    public void ThePath_IsOrganizationThenFolderThenEntity()
    {
        Guid organization = Guid.NewGuid(), payment = Guid.NewGuid(), file = Guid.NewGuid();

        Assert.Equal($"{organization}/Payments/{payment}/{file:N}_slip.pdf",
            AttachmentPath.For(organization, AttachmentFolders.Payments, payment, file, "slip.pdf"));
    }
}

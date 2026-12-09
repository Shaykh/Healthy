using Healthy.Compliance.Domain;
using Shouldly;

namespace Healthy.Compliance.Domain.Tests;

public sealed class DocumentFileRulesTests
{
    [Fact]
    public void Given_PdfSignature_When_Detecting_Then_ApplicationPdf() =>
        DocumentFileRules.DetectContentType("%PDF-1.7"u8).ShouldBe("application/pdf");

    [Fact]
    public void Given_PngSignature_When_Detecting_Then_ImagePng() =>
        DocumentFileRules.DetectContentType([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]).ShouldBe("image/png");

    [Fact]
    public void Given_JpegSignature_When_Detecting_Then_ImageJpeg() =>
        DocumentFileRules.DetectContentType([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]).ShouldBe("image/jpeg");

    [Theory]
    [InlineData("MZ\u0090\u0000\u0003\u0000\u0000\u0000")]
    [InlineData("<html><bo")]
    [InlineData("PK\u0003\u0004")]
    [InlineData("")]
    public void Given_OtherContent_When_Detecting_Then_Null(string content) =>
        DocumentFileRules.DetectContentType(System.Text.Encoding.Latin1.GetBytes(content)).ShouldBeNull();

    [Fact]
    public void Given_ExecutableRenamedAsPdf_When_Detecting_Then_TheExtensionIsIgnoredAndTheContentIsRefused() =>
        DocumentFileRules.DetectContentType([0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00]).ShouldBeNull();

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("C:\\temp\\diplome.pdf", "diplome.pdf")]
    [InlineData("dipl<o>me?.pdf", "dipl_o_me_.pdf")]
    [InlineData("  ", "document")]
    [InlineData(null, "document")]
    [InlineData("...", "document")]
    [InlineData(".hidden.pdf", "hidden.pdf")]
    [InlineData("Diplôme de médecine.pdf", "Diplôme de médecine.pdf")]
    public void Given_ClientFileName_When_Sanitizing_Then_NoPathNoSpecialCharacters(string? input, string expected) =>
        DocumentFileRules.SanitizeFileName(input).ShouldBe(expected);

    [Fact]
    public void Given_VeryLongName_When_Sanitizing_Then_Truncated() =>
        DocumentFileRules.SanitizeFileName(new string('a', 500)).Length.ShouldBe(DocumentFileRules.MaxFileNameLength);

    [Fact]
    public void Given_Limit_When_Reading_Then_TenMegabytes() => DocumentFileRules.MaxSizeBytes.ShouldBe(10 * 1024 * 1024);
}

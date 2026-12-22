using System.IO.Compression;
using ModularBlazor.Module.ERP.Payroll.UseCases.Runs;

namespace ModularBlazor.Module.ERP.Payroll.UnitTests;

public sealed class WorkbookWriterTests
{
    private static Dictionary<string, string> Unzip(byte[] file)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        return zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var reader = new StreamReader(e.Open());
            return reader.ReadToEnd();
        });
    }

    [Fact]
    public void NumbersAreNumbersTextIsEscapedAndNeverAFormula()
    {
        var file = WorkbookWriter.Write([new("S", [new(["=1+1", "a<b & \u0001c", 12.5m, 3, null], true)])], rightToLeft: false);

        var sheet = Unzip(file)["xl/worksheets/sheet1.xml"];
        sheet.ShouldContain("<t>=1+1</t>");        // text, not a formula
        sheet.ShouldContain("<t>a&lt;b &amp; c</t>"); // escaped, control character dropped
        sheet.ShouldContain("<v>12.5</v>");
        sheet.ShouldContain("<v>3</v>");
        sheet.ShouldNotContain("<f>");
        sheet.ShouldNotContain("rightToLeft");
    }

    [Fact]
    public void ArabicSheetsReadRightToLeftAndSheetNamesAreMadeValid()
    {
        var file = WorkbookWriter.Write([new("A/B: " + new string('x', 40), []), new("", [])], rightToLeft: true);

        var parts = Unzip(file);
        parts["xl/worksheets/sheet1.xml"].ShouldContain("rightToLeft=\"1\"");
        parts["xl/workbook.xml"].ShouldContain("name=\"AB " + new string('x', 28) + "\""); // 31 characters, no / or :
        parts["xl/workbook.xml"].ShouldContain("name=\"Sheet\"");
        parts.ShouldContainKey("xl/styles.xml");
    }
}

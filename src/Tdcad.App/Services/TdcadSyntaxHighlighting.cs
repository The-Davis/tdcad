using System.IO;
using System.Text;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace Tdcad.App.Services;

public static class TdcadSyntaxHighlighting
{
    private const string XshdXml = """
        <?xml version="1.0"?>
        <SyntaxDefinition name="TDCAD" xmlns="http://icsharpcode.net/sharpdevelop/syntaxdefinition/2008">
          <Color name="Comment" foreground="#6A778C" fontStyle="italic" />
          <Color name="String" foreground="#98D68D" />
          <Color name="HexColor" foreground="#F5A97F" fontWeight="bold" />
          <Color name="SubmodelRef" foreground="#C6A0F6" fontWeight="bold" />
          <Color name="Command" foreground="#62C4FF" fontWeight="bold" />
          <Color name="SubKeyword" foreground="#5DE0C8" />
          <Color name="Number" foreground="#F2CD88" />

          <RuleSet ignoreCase="true">
            <Span color="Comment" begin="//" />
            <Span color="Comment" begin="^\s*\#" />
            <Span color="Comment" begin="\s\#\s" />
            <Span color="String" begin="&quot;" end="&quot;" />

            <Rule color="HexColor">\#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?\b</Rule>
            <Rule color="SubmodelRef">\#[A-Za-z_][A-Za-z0-9_\-]*</Rule>

            <Keywords color="Command">
              <Word>UNIT</Word>
              <Word>MAT</Word>
              <Word>LAYER</Word>
              <Word>BEGIN</Word>
              <Word>END</Word>
              <Word>SUBMODEL</Word>
              <Word>PT</Word>
              <Word>POINT</Word>
              <Word>LINE</Word>
              <Word>TRI</Word>
              <Word>QUAD</Word>
              <Word>BOX</Word>
              <Word>WEDGE</Word>
              <Word>CYL</Word>
              <Word>REF</Word>
              <Word>MESH</Word>
              <Word>GREEBLE</Word>
            </Keywords>

            <Keywords color="SubKeyword">
              <Word>POS</Word>
              <Word>SIZE</Word>
              <Word>ROT</Word>
              <Word>SCALE</Word>
              <Word>RAD</Word>
              <Word>LEN</Word>
              <Word>SEG</Word>
              <Word>UV</Word>
              <Word>COLOR</Word>
              <Word>ALPHA</Word>
              <Word>ROUGH</Word>
              <Word>METAL</Word>
              <Word>EMISSIVE</Word>
              <Word>TEXTURE</Word>
              <Word>TILE</Word>
              <Word>CUTAWAY</Word>
              <Word>HIDDEN</Word>
              <Word>STYLE</Word>
              <Word>DENSITY</Word>
              <Word>HEIGHT</Word>
              <Word>SEED</Word>
              <Word>ACCENT</Word>
              <Word>MAT_OVERRIDE</Word>
            </Keywords>

            <Rule color="Number">-?\b\d+(\.\d+)?\b</Rule>
          </RuleSet>
        </SyntaxDefinition>
        """;

    public static IHighlightingDefinition Create()
    {
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(XshdXml));
        using var reader = new XmlTextReader(ms);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}

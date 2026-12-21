using System;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The RDLC report renderer and the report viewer control: XML reading,
/// expressions, tablix rows, groups, aggregates, page breaks and the control.
/// </summary>
public sealed class RdlTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    private static int Parts(string text, string part)
    {
        var count = 0;
        var at = 0;
        while (true)
        {
            var found = text.IndexOf(part, at, StringComparison.Ordinal);
            if (found < 0) return count;
            count++;
            at = found + part.Length;
        }
    }

    [Fact]
    public void AReportDrawsItsPageTitleAndFormat()
    {
        var html = Rdl.Render(SalesReport, null, null, SalesRows());

        Assert.Contains("md-report__page", html, StringComparison.Ordinal);
        Assert.Contains("width:816px;height:1056px", html, StringComparison.Ordinal);
        Assert.Contains("left:96px;top:96px", html, StringComparison.Ordinal);
        Assert.Contains("Quarterly sales", html, StringComparison.Ordinal);
        Assert.Contains("font-size:21.33px", html, StringComparison.Ordinal);
        Assert.Contains("background:#ede7f6", html, StringComparison.Ordinal);
        Assert.Contains(">Region<", html, StringComparison.Ordinal);
        Assert.Contains(">North<", html, StringComparison.Ordinal);
        Assert.Contains(">South<", html, StringComparison.Ordinal);
        Assert.Contains(">East<", html, StringComparison.Ordinal);
        Assert.Contains(">1,200<", html, StringComparison.Ordinal);
        Assert.Contains(">1,450<", html, StringComparison.Ordinal);
        Assert.Contains(">35%<", html, StringComparison.Ordinal);
        Assert.Contains(">Total<", html, StringComparison.Ordinal);
        Assert.Contains(">3,450<", html, StringComparison.Ordinal);
        Assert.Contains(">3<", html, StringComparison.Ordinal);
        // The header row, three detail rows and the total row.
        Assert.Equal(5, Parts(html, "md-report__row"));
    }

    [Fact]
    public void ParametersWinOverDefaultsAndTextIsEscaped()
    {
        var parameters = new System.Collections.Generic.Dictionary<string, string>
        {
            ["Title"] = "<Q1 & Q2>",
        };
        var html = Rdl.Render(SalesReport, parameters, null, SalesRows());

        Assert.Contains("&lt;Q1 &amp; Q2&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Quarterly sales", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ColumnsMapFieldsByNameAndBadXmlDrawsNothing()
    {
        var rows = new[] { new[] { "800", "South" } };
        var html = Rdl.Render(SalesReport, null, new[] { "Amount", "Region" }, rows);

        Assert.Contains(">South<", html, StringComparison.Ordinal);
        Assert.Contains(">800<", html, StringComparison.Ordinal);

        Assert.Equal(string.Empty, Rdl.Render(string.Empty));
        Assert.Equal(string.Empty, Rdl.Render("<Report><Body>"));
        Assert.Equal(string.Empty, Rdl.Render("not xml"));
    }

    [Fact]
    public void AGroupRepeatsItsHeaderAndFooterForEachGroup()
    {
        var rows = new[]
        {
            new[] { "South", "300" },
            new[] { "North", "500" },
            new[] { "North", "700" },
            new[] { "South", "200" },
        };
        var html = Rdl.Render(GroupedReport, null, null, rows);

        Assert.Contains(">Table header<", html, StringComparison.Ordinal);
        Assert.Equal(3, Parts(html, ">North<"));
        Assert.Equal(3, Parts(html, ">South<"));
        Assert.Equal(1, Parts(html, ">1200<"));
        Assert.Equal(2, Parts(html, ">500<"));
        Assert.Equal(2, Parts(html, ">Group footer<"));
        Assert.Equal(2, Parts(html, ">2<"));
        Assert.True(html.IndexOf(">1200<", StringComparison.Ordinal) < html.IndexOf(">500<", StringComparison.Ordinal));
        Assert.True(html.IndexOf(">North<", StringComparison.Ordinal) < html.IndexOf(">South<", StringComparison.Ordinal));
    }

    [Fact]
    public void RowsFlowOntoNewPagesAndRepeatTheHeader()
    {
        var rows = new[]
        {
            new[] { "one" },
            new[] { "two" },
            new[] { "three" },
            new[] { "four" },
        };
        var html = Rdl.Render(LongReport, null, null, rows);

        Assert.Equal(2, Parts(html, "md-report__page"));
        Assert.Equal(2, Parts(html, ">Name 1<") + Parts(html, ">Name 2<"));
        Assert.Contains(">Name 1<", html, StringComparison.Ordinal);
        Assert.Contains(">Name 2<", html, StringComparison.Ordinal);
        Assert.Contains(">one<", html, StringComparison.Ordinal);
        Assert.Contains(">four<", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ALineRectangleAndImageDrawAndAnUnsafeUrlDoesNot()
    {
        const string report = """
<Report Name="Shapes">
  <Body>
    <ReportItems>
      <Line Name="Rule"><Left>0.5in</Left><Top>0.5in</Top><Width>3in</Width><Height>0in</Height></Line>
      <Rectangle Name="Box">
        <Left>0.5in</Left><Top>1in</Top><Width>3in</Width><Height>1in</Height>
        <Style><BackgroundColor>#fff8e1</BackgroundColor></Style>
        <ReportItems>
          <Textbox Name="Note"><Left>0.1in</Left><Top>0.1in</Top><Width>2in</Width><Height>0.3in</Height><Value>Study</Value></Textbox>
        </ReportItems>
      </Rectangle>
      <Image Name="Logo"><Left>4in</Left><Top>0.5in</Top><Width>1in</Width><Height>1in</Height>
        <Source>External</Source><Value>https://example.com/logo.png</Value><Sizing>Fit</Sizing>
      </Image>
      <Image Name="Bad"><Left>4in</Left><Top>2in</Top><Width>1in</Width><Height>1in</Height>
        <Source>External</Source><Value>javascript:alert(1)</Value>
      </Image>
    </ReportItems>
  </Body>
</Report>
""";
        var html = Rdl.Render(report);

        Assert.Contains("md-report__line", html, StringComparison.Ordinal);
        Assert.Contains("md-report__box", html, StringComparison.Ordinal);
        Assert.Contains("background:#fff8e1", html, StringComparison.Ordinal);
        Assert.Contains(">Study<", html, StringComparison.Ordinal);
        Assert.Contains("src=\"https://example.com/logo.png\"", html, StringComparison.Ordinal);
        Assert.Contains("object-fit:contain", html, StringComparison.Ordinal);
        Assert.Equal(1, Parts(html, "<img"));
    }

    [Fact]
    public void AHeaderAndFooterDrawOnEachPageWithPageNumbers()
    {
        var rows = new[]
        {
            new[] { "one" },
            new[] { "two" },
            new[] { "three" },
            new[] { "four" },
        };
        var html = Rdl.Render(HeaderFooterReport, null, null, rows);

        Assert.Equal(4, Parts(html, "md-report__page"));
        Assert.Contains(">Report page 1 of 4<", html, StringComparison.Ordinal);
        Assert.Contains(">Report page 4 of 4<", html, StringComparison.Ordinal);
        Assert.Contains(">Sum 4 rows, page 1<", html, StringComparison.Ordinal);
        Assert.Contains(">Sum 4 rows, page 4<", html, StringComparison.Ordinal);
        // The header is at the top margin, the footer at the bottom, and the
        // body fills the space between them.
        Assert.Contains("left:24px;top:24px;width:528px;height:24px", html, StringComparison.Ordinal);
        Assert.Contains("left:24px;top:48px;width:528px;height:96px", html, StringComparison.Ordinal);
        Assert.Contains("left:24px;top:144px;width:528px;height:24px", html, StringComparison.Ordinal);

        // Without PrintOnFirstPage or PrintOnLastPage, both are hidden on the
        // first and the last page, and their heights stay reserved there.
        var hidden = HeaderFooterReport
            .Replace("<PrintOnFirstPage>true</PrintOnFirstPage>", string.Empty)
            .Replace("<PrintOnLastPage>true</PrintOnLastPage>", string.Empty);
        var hiddenHtml = Rdl.Render(hidden, null, null, rows);
        Assert.Equal(4, Parts(hiddenHtml, "md-report__page"));
        Assert.DoesNotContain(">Report page 1 of 4<", hiddenHtml, StringComparison.Ordinal);
        Assert.DoesNotContain(">Report page 4 of 4<", hiddenHtml, StringComparison.Ordinal);
        Assert.Contains(">Report page 2 of 4<", hiddenHtml, StringComparison.Ordinal);
        Assert.Contains(">Report page 3 of 4<", hiddenHtml, StringComparison.Ordinal);
        Assert.DoesNotContain(">Sum 4 rows, page 1<", hiddenHtml, StringComparison.Ordinal);
        Assert.DoesNotContain(">Sum 4 rows, page 4<", hiddenHtml, StringComparison.Ordinal);
        Assert.Contains("left:24px;top:48px;width:528px;height:96px", hiddenHtml, StringComparison.Ordinal);

        // PrintOnLastPage false keeps both off the last page only.
        var noLast = HeaderFooterReport.Replace(
            "<PrintOnLastPage>true</PrintOnLastPage>",
            "<PrintOnLastPage>false</PrintOnLastPage>");
        var noLastHtml = Rdl.Render(noLast, null, null, rows);
        Assert.Contains(">Report page 1 of 4<", noLastHtml, StringComparison.Ordinal);
        Assert.Contains(">Report page 3 of 4<", noLastHtml, StringComparison.Ordinal);
        Assert.DoesNotContain(">Report page 4 of 4<", noLastHtml, StringComparison.Ordinal);
        Assert.Contains(">Sum 4 rows, page 3<", noLastHtml, StringComparison.Ordinal);
        Assert.DoesNotContain(">Sum 4 rows, page 4<", noLastHtml, StringComparison.Ordinal);
    }

    [Fact]
    public void TheViewerDrawsTheReportAndItsEmptyText()
    {
        var viewer = new ReportViewer("<Report Name=\"Empty\"><Body><ReportItems /></Body></Report>");
        var root = Element(viewer.Root);

        Assert.True(root.HasClass("md-report"));
        Assert.Equal("region", root.Attributes["role"]);
        Assert.Equal("Report", root.Attributes["aria-label"]);
        Assert.Contains("md-report__empty", root.Html, StringComparison.Ordinal);
        Assert.Contains("No report to show.", root.Html, StringComparison.Ordinal);

        viewer.SetDefinition(SalesReport).Parameter("Title", "Q1").Rows(new[] { "North", "10" });

        Assert.Contains("md-report__page", root.Html, StringComparison.Ordinal);
        Assert.Contains("Q1", root.Html, StringComparison.Ordinal);
        Assert.Contains("North", root.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("md-report__empty", root.Html, StringComparison.Ordinal);

        viewer.Label("Sales").EmptyText("Nothing here.").SetDefinition(string.Empty);
        Assert.Equal("Sales", root.Attributes["aria-label"]);
        Assert.Contains("Nothing here.", root.Html, StringComparison.Ordinal);
    }

    private static string[][] SalesRows() => new[]
    {
        new[] { "North", "1200" },
        new[] { "South", "800" },
        new[] { "East", "1450" },
    };

    private const string SalesReport = """
<Report xmlns="http://schemas.microsoft.com/sqlserver/reporting/2008/01/reportdefinition" Name="Sales">
  <DataSets>
    <DataSet Name="Sales">
      <Fields>
        <Field Name="Region"><DataField>Region</DataField></Field>
        <Field Name="Amount"><DataField>Amount</DataField></Field>
      </Fields>
    </DataSet>
  </DataSets>
  <ReportParameters>
    <ReportParameter Name="Title">
      <DataType>String</DataType>
      <DefaultValue><Values><Value>Quarterly sales</Value></Values></DefaultValue>
    </ReportParameter>
  </ReportParameters>
  <Body>
    <ReportItems>
      <Textbox Name="Title">
        <Left>0in</Left><Top>0in</Top><Width>6.5in</Width><Height>0.45in</Height>
        <Style><FontSize>16pt</FontSize><FontWeight>Bold</FontWeight><Color>#1d1b20</Color></Style>
        <CanGrow>true</CanGrow>
        <Value>=Parameters!Title.Value</Value>
      </Textbox>
      <Tablix Name="SalesTable">
        <TablixBody>
          <TablixColumns>
            <TablixColumn><Width>3.25in</Width></TablixColumn>
            <TablixColumn><Width>1.625in</Width></TablixColumn>
            <TablixColumn><Width>1.625in</Width></TablixColumn>
          </TablixColumns>
          <TablixRows>
            <TablixRow>
              <Height>0.35in</Height>
              <TablixCells>
                <TablixCell><CellContents><Textbox Name="HeadRegion"><Left>0in</Left><Top>0in</Top><Width>3.25in</Width><Height>0.35in</Height><Style><FontWeight>Bold</FontWeight><BackgroundColor>#ede7f6</BackgroundColor><PaddingLeft>4pt</PaddingLeft><Border><Style>Solid</Style><Color>#cac4d0</Color></Border></Style><Value>Region</Value></Textbox></CellContents></TablixCell>
                <TablixCell><CellContents><Textbox Name="HeadAmount"><Left>0in</Left><Top>0in</Top><Width>1.625in</Width><Height>0.35in</Height><Style><FontWeight>Bold</FontWeight><TextAlign>Right</TextAlign><BackgroundColor>#ede7f6</BackgroundColor><PaddingRight>4pt</PaddingRight><Border><Style>Solid</Style><Color>#cac4d0</Color></Border></Style><Value>Amount</Value></Textbox></CellContents></TablixCell>
                <TablixCell><CellContents><Textbox Name="HeadShare"><Left>0in</Left><Top>0in</Top><Width>1.625in</Width><Height>0.35in</Height><Style><FontWeight>Bold</FontWeight><TextAlign>Right</TextAlign><BackgroundColor>#ede7f6</BackgroundColor><PaddingRight>4pt</PaddingRight><Border><Style>Solid</Style><Color>#cac4d0</Color></Border></Style><Value>Share</Value></Textbox></CellContents></TablixCell>
              </TablixCells>
            </TablixRow>
            <TablixRow>
              <Height>0.32in</Height>
              <TablixCells>
                <TablixCell><CellContents><Textbox Name="CellRegion"><Left>0in</Left><Top>0in</Top><Width>3.25in</Width><Height>0.32in</Height><Style><PaddingLeft>4pt</PaddingLeft><Border><Style>Solid</Style><Color>#e0e0e0</Color></Border></Style><Value>=Fields!Region.Value</Value></Textbox></CellContents></TablixCell>
                <TablixCell><CellContents><Textbox Name="CellAmount"><Left>0in</Left><Top>0in</Top><Width>1.625in</Width><Height>0.32in</Height><Style><TextAlign>Right</TextAlign><Format>N0</Format><PaddingRight>4pt</PaddingRight><Border><Style>Solid</Style><Color>#e0e0e0</Color></Border></Style><Value>=Fields!Amount.Value</Value></Textbox></CellContents></TablixCell>
                <TablixCell><CellContents><Textbox Name="CellShare"><Left>0in</Left><Top>0in</Top><Width>1.625in</Width><Height>0.32in</Height><Style><TextAlign>Right</TextAlign><Format>P0</Format><PaddingRight>4pt</PaddingRight><Border><Style>Solid</Style><Color>#e0e0e0</Color></Border></Style><Value>=Fields!Amount.Value / Sum(Fields!Amount.Value)</Value></Textbox></CellContents></TablixCell>
              </TablixCells>
            </TablixRow>
            <TablixRow>
              <Height>0.35in</Height>
              <TablixCells>
                <TablixCell><CellContents><Textbox Name="TotalLabel"><Left>0in</Left><Top>0in</Top><Width>3.25in</Width><Height>0.35in</Height><Style><FontWeight>Bold</FontWeight><PaddingLeft>4pt</PaddingLeft><Border><Style>Solid</Style><Color>#cac4d0</Color></Border></Style><Value>Total</Value></Textbox></CellContents></TablixCell>
                <TablixCell><CellContents><Textbox Name="TotalAmount"><Left>0in</Left><Top>0in</Top><Width>1.625in</Width><Height>0.35in</Height><Style><FontWeight>Bold</FontWeight><TextAlign>Right</TextAlign><Format>N0</Format><PaddingRight>4pt</PaddingRight><Border><Style>Solid</Style><Color>#cac4d0</Color></Border></Style><Value>=Sum(Fields!Amount.Value)</Value></Textbox></CellContents></TablixCell>
                <TablixCell><CellContents><Textbox Name="TotalCount"><Left>0in</Left><Top>0in</Top><Width>1.625in</Width><Height>0.35in</Height><Style><FontWeight>Bold</FontWeight><TextAlign>Right</TextAlign><PaddingRight>4pt</PaddingRight><Border><Style>Solid</Style><Color>#cac4d0</Color></Border></Style><Value>=Count(Fields!Region.Value)</Value></Textbox></CellContents></TablixCell>
              </TablixCells>
            </TablixRow>
          </TablixRows>
        </TablixBody>
        <TablixColumnHierarchy><TablixMembers><TablixMember /><TablixMember /><TablixMember /></TablixMembers></TablixColumnHierarchy>
        <TablixRowHierarchy>
          <TablixMembers>
            <TablixMember><KeepWithGroup>After</KeepWithGroup><RepeatOnNewPage>true</RepeatOnNewPage></TablixMember>
            <TablixMember>
              <Group Name="Details" />
              <TablixMembers><TablixMember /></TablixMembers>
            </TablixMember>
            <TablixMember><KeepWithGroup>Before</KeepWithGroup></TablixMember>
          </TablixMembers>
        </TablixRowHierarchy>
        <Left>0in</Left><Top>0.65in</Top><Width>6.5in</Width><Height>1.02in</Height>
      </Tablix>
    </ReportItems>
    <Height>2in</Height>
  </Body>
  <Width>6.5in</Width>
  <Page><PageWidth>8.5in</PageWidth><PageHeight>11in</PageHeight><LeftMargin>1in</LeftMargin><RightMargin>1in</RightMargin><TopMargin>1in</TopMargin><BottomMargin>1in</BottomMargin></Page>
</Report>
""";

    private const string GroupedReport = """
<Report Name="Grouped">
  <DataSets>
    <DataSet Name="Sales">
      <Fields>
        <Field Name="Region"><DataField>Region</DataField></Field>
        <Field Name="Amount"><DataField>Amount</DataField></Field>
      </Fields>
    </DataSet>
  </DataSets>
  <Body>
    <ReportItems>
      <Tablix Name="GroupTable">
        <TablixBody>
          <TablixColumns>
            <TablixColumn><Width>3in</Width></TablixColumn>
            <TablixColumn><Width>2in</Width></TablixColumn>
          </TablixColumns>
          <TablixRows>
            <TablixRow><Height>0.3in</Height><TablixCells>
              <TablixCell><CellContents><Textbox Name="H1"><Left>0in</Left><Top>0in</Top><Width>3in</Width><Height>0.3in</Height><Value>Table header</Value></Textbox></CellContents></TablixCell>
              <TablixCell><CellContents><Textbox Name="H2"><Left>0in</Left><Top>0in</Top><Width>2in</Width><Height>0.3in</Height><Value>Amount</Value></Textbox></CellContents></TablixCell>
            </TablixCells></TablixRow>
            <TablixRow><Height>0.3in</Height><TablixCells>
              <TablixCell><CellContents><Textbox Name="G1"><Left>0in</Left><Top>0in</Top><Width>3in</Width><Height>0.3in</Height><Value>=Fields!Region.Value</Value></Textbox></CellContents></TablixCell>
              <TablixCell><CellContents><Textbox Name="G2"><Left>0in</Left><Top>0in</Top><Width>2in</Width><Height>0.3in</Height><Value>=Sum(Fields!Amount.Value)</Value></Textbox></CellContents></TablixCell>
            </TablixCells></TablixRow>
            <TablixRow><Height>0.3in</Height><TablixCells>
              <TablixCell><CellContents><Textbox Name="D1"><Left>0in</Left><Top>0in</Top><Width>3in</Width><Height>0.3in</Height><Value>=Fields!Region.Value</Value></Textbox></CellContents></TablixCell>
              <TablixCell><CellContents><Textbox Name="D2"><Left>0in</Left><Top>0in</Top><Width>2in</Width><Height>0.3in</Height><Value>=Fields!Amount.Value</Value></Textbox></CellContents></TablixCell>
            </TablixCells></TablixRow>
            <TablixRow><Height>0.3in</Height><TablixCells>
              <TablixCell><CellContents><Textbox Name="F1"><Left>0in</Left><Top>0in</Top><Width>3in</Width><Height>0.3in</Height><Value>Group footer</Value></Textbox></CellContents></TablixCell>
              <TablixCell><CellContents><Textbox Name="F2"><Left>0in</Left><Top>0in</Top><Width>2in</Width><Height>0.3in</Height><Value>=Count(Fields!Amount.Value)</Value></Textbox></CellContents></TablixCell>
            </TablixCells></TablixRow>
          </TablixRows>
        </TablixBody>
        <TablixColumnHierarchy><TablixMembers><TablixMember /><TablixMember /></TablixMembers></TablixColumnHierarchy>
        <TablixRowHierarchy>
          <TablixMembers>
            <TablixMember />
            <TablixMember>
              <Group Name="RegionGroup"><GroupExpressions><GroupExpression>=Fields!Region.Value</GroupExpression></GroupExpressions></Group>
              <SortExpressions><SortExpression><Value>=Fields!Region.Value</Value></SortExpression></SortExpressions>
              <TablixMembers>
                <TablixMember />
                <TablixMember><Group Name="Details" /><TablixMembers><TablixMember /></TablixMembers></TablixMember>
                <TablixMember />
              </TablixMembers>
            </TablixMember>
          </TablixMembers>
        </TablixRowHierarchy>
        <Left>0in</Left><Top>0in</Top><Width>5in</Width><Height>1.2in</Height>
      </Tablix>
    </ReportItems>
    <Height>1.2in</Height>
  </Body>
  <Page><PageWidth>8.5in</PageWidth><PageHeight>11in</PageHeight></Page>
</Report>
""";

    private const string LongReport = """
<Report Name="Long">
  <DataSets>
    <DataSet Name="T">
      <Fields><Field Name="Name"><DataField>Name</DataField></Field></Fields>
    </DataSet>
  </DataSets>
  <Body>
    <ReportItems>
      <Tablix Name="T1">
        <TablixBody>
          <TablixColumns><TablixColumn><Width>5in</Width></TablixColumn></TablixColumns>
          <TablixRows>
            <TablixRow><Height>0.5in</Height><TablixCells>
              <TablixCell><CellContents><Textbox Name="Head"><Left>0in</Left><Top>0in</Top><Width>5in</Width><Height>0.5in</Height><Value>="Name " &amp; Globals!PageNumber</Value></Textbox></CellContents></TablixCell>
            </TablixCells></TablixRow>
            <TablixRow><Height>0.5in</Height><TablixCells>
              <TablixCell><CellContents><Textbox Name="Detail"><Left>0in</Left><Top>0in</Top><Width>5in</Width><Height>0.5in</Height><Value>=Fields!Name.Value</Value></Textbox></CellContents></TablixCell>
            </TablixCells></TablixRow>
          </TablixRows>
        </TablixBody>
        <TablixColumnHierarchy><TablixMembers><TablixMember /></TablixMembers></TablixColumnHierarchy>
        <TablixRowHierarchy>
          <TablixMembers>
            <TablixMember><RepeatOnNewPage>true</RepeatOnNewPage></TablixMember>
            <TablixMember><Group Name="Details" /><TablixMembers><TablixMember /></TablixMembers></TablixMember>
          </TablixMembers>
        </TablixRowHierarchy>
        <Left>0in</Left><Top>0in</Top><Width>5in</Width><Height>1in</Height>
      </Tablix>
    </ReportItems>
    <Height>1in</Height>
  </Body>
  <Page><PageWidth>6in</PageWidth><PageHeight>2in</PageHeight><LeftMargin>0.25in</LeftMargin><RightMargin>0.25in</RightMargin><TopMargin>0.25in</TopMargin><BottomMargin>0.25in</BottomMargin></Page>
</Report>
""";

    private const string HeaderFooterReport = """
<Report xmlns="http://schemas.microsoft.com/sqlserver/reporting/2008/01/reportdefinition" Name="Paged">
  <DataSets>
    <DataSet Name="T">
      <Fields>
        <Field Name="Name"><DataField>Name</DataField></Field>
        <Field Name="Amount"><DataField>Amount</DataField></Field>
      </Fields>
    </DataSet>
  </DataSets>
  <Body>
    <ReportItems>
      <Tablix Name="T1">
        <TablixBody>
          <TablixColumns><TablixColumn><Width>5in</Width></TablixColumn></TablixColumns>
          <TablixRows>
            <TablixRow><Height>0.5in</Height><TablixCells>
              <TablixCell><CellContents><Textbox Name="RowHead"><Left>0in</Left><Top>0in</Top><Width>5in</Width><Height>0.5in</Height><Value>Row head</Value></Textbox></CellContents></TablixCell>
            </TablixCells></TablixRow>
            <TablixRow><Height>0.5in</Height><TablixCells>
              <TablixCell><CellContents><Textbox Name="Detail"><Left>0in</Left><Top>0in</Top><Width>5in</Width><Height>0.5in</Height><Value>=Fields!Name.Value</Value></Textbox></CellContents></TablixCell>
            </TablixCells></TablixRow>
          </TablixRows>
        </TablixBody>
        <TablixColumnHierarchy><TablixMembers><TablixMember /></TablixMembers></TablixColumnHierarchy>
        <TablixRowHierarchy>
          <TablixMembers>
            <TablixMember><RepeatOnNewPage>true</RepeatOnNewPage></TablixMember>
            <TablixMember><Group Name="Details" /><TablixMembers><TablixMember /></TablixMembers></TablixMember>
          </TablixMembers>
        </TablixRowHierarchy>
        <Left>0in</Left><Top>0in</Top><Width>5in</Width><Height>1in</Height>
      </Tablix>
    </ReportItems>
    <Height>1in</Height>
  </Body>
  <Page>
    <PageWidth>6in</PageWidth><PageHeight>2in</PageHeight>
    <LeftMargin>0.25in</LeftMargin><RightMargin>0.25in</RightMargin><TopMargin>0.25in</TopMargin><BottomMargin>0.25in</BottomMargin>
    <PageHeader>
      <Height>0.25in</Height>
      <PrintOnFirstPage>true</PrintOnFirstPage>
      <PrintOnLastPage>true</PrintOnLastPage>
      <ReportItems>
        <Textbox Name="HeadText"><Left>0in</Left><Top>0in</Top><Width>5.5in</Width><Height>0.25in</Height><Value>="Report page " &amp; Globals!PageNumber &amp; " of " &amp; Globals!TotalPages</Value></Textbox>
      </ReportItems>
    </PageHeader>
    <PageFooter>
      <Height>0.25in</Height>
      <PrintOnFirstPage>true</PrintOnFirstPage>
      <PrintOnLastPage>true</PrintOnLastPage>
      <ReportItems>
        <Textbox Name="FootText"><Left>0in</Left><Top>0in</Top><Width>5.5in</Width><Height>0.25in</Height><Value>="Sum " &amp; Count(Fields!Amount.Value) &amp; " rows, page " &amp; Globals!PageNumber</Value></Textbox>
      </ReportItems>
    </PageFooter>
  </Page>
</Report>
""";
}

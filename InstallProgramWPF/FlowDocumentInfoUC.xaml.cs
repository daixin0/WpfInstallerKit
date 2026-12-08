using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace InstallProgramWPF;

public partial class FlowDocumentInfoUC : UserControl
{
    public FlowDocumentInfoUC()
    {
        InitializeComponent();
        using var agreement = typeof(FlowDocumentInfoUC).Assembly.GetManifestResourceStream("InstallProgramWPF.LicenseAgreement")
            ?? throw new InvalidDataException("The embedded license agreement is missing.");
        using var reader = new StreamReader(agreement);
        AgreementViewer.Document = ReadMarkdown(reader);
    }

    private static FlowDocument ReadMarkdown(TextReader reader)
    {
        var document = new FlowDocument();
        Paragraph? body = null;
        while (reader.ReadLine() is { } line)
        {
            line = line.Trim();
            if (line.Length == 0)
            {
                body = null;
                continue;
            }
            var heading = Regex.Match(line, @"^(#{1,6})\s+(.+)$");
            var item = Regex.Match(line, @"^([-*+]|\d+[.)])\s+(.+)$");
            if (heading.Success || item.Success)
            {
                var paragraph = new Paragraph();
                if (heading.Success)
                {
                    paragraph.FontWeight = FontWeights.Bold;
                    paragraph.FontSize = heading.Groups[1].Length switch { 1 => 24, 2 => 19, _ => 16 };
                    AddInlines(paragraph, heading.Groups[2].Value);
                }
                else
                {
                    paragraph.Margin = new Thickness(18, 2, 0, 2);
                    var marker = item.Groups[1].Value;
                    paragraph.Inlines.Add(char.IsDigit(marker[0]) ? marker + " " : "• ");
                    AddInlines(paragraph, item.Groups[2].Value);
                }
                document.Blocks.Add(paragraph);
                body = null;
                continue;
            }
            if (body is null)
            {
                body = new Paragraph();
                document.Blocks.Add(body);
            }
            else body.Inlines.Add(" ");
            AddInlines(body, line);
        }
        return document;
    }

    private static void AddInlines(Paragraph paragraph, string text)
    {
        var offset = 0;
        foreach (Match match in Regex.Matches(text, @"\*\*(.+?)\*\*|\*([^*]+)\*|\[([^\]]+)\]\((https?://[^\s)]+)\)"))
        {
            paragraph.Inlines.Add(text[offset..match.Index]);
            if (match.Groups[1].Success) paragraph.Inlines.Add(new Bold(new Run(match.Groups[1].Value)));
            else if (match.Groups[2].Success) paragraph.Inlines.Add(new Italic(new Run(match.Groups[2].Value)));
            else if (Uri.TryCreate(match.Groups[4].Value, UriKind.Absolute, out var url))
            {
                var link = new Hyperlink(new Run(match.Groups[3].Value)) { NavigateUri = url };
                link.Click += (_, _) => Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true });
                paragraph.Inlines.Add(link);
            }
            else paragraph.Inlines.Add(match.Value);
            offset = match.Index + match.Length;
        }
        paragraph.Inlines.Add(text[offset..]);
    }
}
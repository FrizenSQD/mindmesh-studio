using System.Text.Json;
using System.Text.RegularExpressions;
using MindMesh.Core.Models;
using MindMesh.Core.Parsing;
using MindMesh.Core.Storage;

namespace MindMesh.Tests;

internal static class GraphHtmlExporterTests
{
    public static IEnumerable<TestCase> GetTests() =>
    [
        new("GraphHtmlExporter", nameof(ExportToHtml_ProducesSelfContainedInteractiveHtmlWithValidPayload), ExportToHtml_ProducesSelfContainedInteractiveHtmlWithValidPayload),
        new("GraphHtmlExporter", nameof(ExportToHtml_SafelyEncodesScriptInjectionAndHtmlEntities), ExportToHtml_SafelyEncodesScriptInjectionAndHtmlEntities),
        new("GraphHtmlExporter", nameof(ExportToFile_CreatesNestedDirectoriesAndWritesUtf8Html), ExportToFile_CreatesNestedDirectoriesAndWritesUtf8Html)
    ];

    private static void ExportToHtml_ProducesSelfContainedInteractiveHtmlWithValidPayload()
    {
        var (notes, _) = DemoWorkspaceSeeder.CreateStarterKnowledgeMesh();
        var snapshot = WikiLinkParser.CreateSnapshot("Demo Workspace", notes, includeSharedTagEdges: true);

        var html = GraphHtmlExporter.ExportToHtml(snapshot);

        Assert.Contains("<!DOCTYPE html>", html);
        Assert.Contains("<canvas id=\"graphCanvas\"></canvas>", html);
        Assert.Contains("<script id=\"mindmesh-data\" type=\"application/json\">", html);
        Assert.DoesNotContain("https://cdn", html);
        Assert.DoesNotContain("http://", html);

        var match = Regex.Match(
            html,
            @"<script id=""mindmesh-data"" type=""application/json"">(.*?)</script>",
            RegexOptions.Singleline);
        Assert.True(match.Success, "Embedded JSON payload script tag was not found.");

        using var doc = JsonDocument.Parse(match.Groups[1].Value);
        var root = doc.RootElement;
        Assert.Equal("Demo Workspace", root.GetProperty("workspace").GetString());
        Assert.Equal(8, root.GetProperty("nodes").GetArrayLength());
        Assert.True(root.GetProperty("edges").GetArrayLength() >= 14);
        Assert.Equal(8, root.GetProperty("metrics").GetProperty("nodeCount").GetInt32());
    }

    private static void ExportToHtml_SafelyEncodesScriptInjectionAndHtmlEntities()
    {
        var evilNote = new NoteNode
        {
            Id = "xss-1",
            Title = "Alert <script>alert(1)</script> & More",
            MarkdownBody = "Payload </script><script>window.pwned=1</script>",
            Tags = ["security"]
        };

        var snapshot = WikiLinkParser.CreateSnapshot("Vault <Dev & Ops>", [evilNote], includeSharedTagEdges: false);
        var html = GraphHtmlExporter.ExportToHtml(snapshot, "Title <tag> & \"quotes\"");

        Assert.Contains("Vault &lt;Dev &amp; Ops&gt;", html);
        Assert.Contains("Title &lt;tag&gt; &amp; &quot;quotes&quot;", html);
        Assert.DoesNotContain("</script><script>window.pwned=1</script>", html);
        Assert.Contains(@"\u003C/script\u003E", html);
    }

    private static void ExportToFile_CreatesNestedDirectoriesAndWritesUtf8Html()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"mindmesh-export-{Guid.NewGuid():N}");
        var outFile = Path.Combine(tempRoot, "nested", "snapshot.html");

        try
        {
            var (notes, _) = DemoWorkspaceSeeder.CreateStarterKnowledgeMesh();
            var snapshot = WikiLinkParser.CreateSnapshot("ExportTest", notes, includeSharedTagEdges: true);

            GraphHtmlExporter.ExportToFile(snapshot, outFile);

            Assert.True(File.Exists(outFile));
            var content = File.ReadAllText(outFile);
            Assert.True(content.Length > 5000);
            Assert.Contains("MindMesh Studio", content);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}

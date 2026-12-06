using System.Globalization;
using System.Runtime.InteropServices;
using MindMesh.Core.Focus;
using MindMesh.Core.Parsing;
using MindMesh.Core.Physics;
using MindMesh.Core.Storage;
using MindMesh.Desktop.Forms;

namespace MindMesh.Desktop;

internal static class Program
{
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            var cliExit = TryHandleCliArguments(args);
            if (cliExit.HasValue)
            {
                return cliExit.Value;
            }
        }

        string? workspaceDir = null;
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--workspace", StringComparison.OrdinalIgnoreCase))
            {
                workspaceDir = args[i + 1];
                break;
            }
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainStudioForm(workspaceDir));
        return 0;
    }

    private static int? TryHandleCliArguments(string[] args)
    {
        var command = args[0].Trim();

        if (command is "--help" or "-h")
        {
            EnsureConsoleAttached();
            PrintHelp();
            return 0;
        }

        if (command is "--version" or "-v")
        {
            EnsureConsoleAttached();
            Console.WriteLine("MindMesh Studio 1.0.0 (.NET 11 Windows Desktop)");
            return 0;
        }

        if (string.Equals(command, "--export-demo", StringComparison.OrdinalIgnoreCase))
        {
            EnsureConsoleAttached();
            if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
            {
                Console.Error.WriteLine("Error: --export-demo requires an output HTML file path.");
                return 2;
            }

            var outPath = Path.GetFullPath(args[1]);
            var (notes, _) = DemoWorkspaceSeeder.CreateStarterKnowledgeMesh();
            var snapshot = WikiLinkParser.CreateSnapshot("MindMesh Demo Mesh", notes, includeSharedTagEdges: true);
            GraphHtmlExporter.ExportToFile(snapshot, outPath, "MindMesh Studio — Interactive Demo Knowledge Graph");

            var info = new FileInfo(outPath);
            Console.WriteLine($"Exported demo graph ({snapshot.Metrics.NodeCount} nodes, {snapshot.Metrics.WikiEdgeCount} wiki-links) -> {outPath} ({info.Length} bytes)");
            return 0;
        }

        if (string.Equals(command, "--export-workspace", StringComparison.OrdinalIgnoreCase))
        {
            EnsureConsoleAttached();
            if (args.Length < 3 || string.IsNullOrWhiteSpace(args[1]) || string.IsNullOrWhiteSpace(args[2]))
            {
                Console.Error.WriteLine("Error: --export-workspace requires <workspaceDir> and <output.html>.");
                return 2;
            }

            var repo = new WorkspaceRepository(args[1]);
            var data = repo.LoadWorkspace();
            var snapshot = WikiLinkParser.CreateSnapshot(repo.WorkspaceName, data.Notes, includeSharedTagEdges: true);
            var outPath = Path.GetFullPath(args[2]);
            GraphHtmlExporter.ExportToFile(snapshot, outPath);

            var info = new FileInfo(outPath);
            Console.WriteLine($"Exported workspace '{repo.WorkspaceName}' ({snapshot.Metrics.NodeCount} nodes) -> {outPath} ({info.Length} bytes)");
            return 0;
        }

        if (string.Equals(command, "--headless-check", StringComparison.OrdinalIgnoreCase))
        {
            EnsureConsoleAttached();
            return RunHeadlessCheck();
        }

        return null;
    }

    private static int RunHeadlessCheck()
    {
        var (notes, sessions) = DemoWorkspaceSeeder.CreateStarterKnowledgeMesh();
        var edges = WikiLinkParser.BuildGraphEdges(notes, includeSharedTagEdges: true);
        var metrics = WikiLinkParser.ComputeMetrics(notes, edges);

        var engine = new ForceGraphEngine();
        var finalEnergy = engine.RunSteps(notes, edges, steps: 60, dt: 0.85);
        var allFinite = notes.All(n => double.IsFinite(n.X) && double.IsFinite(n.Y));

        var tracker = new FocusSprintTracker();
        tracker.LoadSessions(sessions);
        var streak = tracker.GetCurrentStreakDays();

        var path = WikiLinkParser.FindShortestPath("note-physics", "note-ritual", notes, edges);
        var snapshot = WikiLinkParser.CreateSnapshot("HeadlessCheck", notes, includeSharedTagEdges: true);
        var html = GraphHtmlExporter.ExportToHtml(snapshot);

        if (!allFinite || metrics.NodeCount != 8 || metrics.WikiEdgeCount < 10 || path.Count < 2 || html.Length < 2000)
        {
            Console.Error.WriteLine("Headless check failed invariant verification.");
            return 1;
        }

        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"MindMesh Studio Headless Check OK: {metrics.NodeCount} nodes, {metrics.WikiEdgeCount} wiki-links, " +
                $"{metrics.SharedTagEdgeCount} tag edges, BFS path={path.Count} nodes, energy={finalEnergy:F4}, " +
                $"streak={streak}d, html={html.Length} chars."));
        return 0;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("MindMesh Studio v1.0.0 - Local-First Knowledge Graph & Focus Studio");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  MindMesh.Desktop.exe                               Launch the desktop studio GUI");
        Console.WriteLine("  MindMesh.Desktop.exe --workspace <dir>             Open a specific Markdown workspace folder");
        Console.WriteLine("  MindMesh.Desktop.exe --export-demo <out.html>      Export the 8-note demo graph to standalone HTML");
        Console.WriteLine("  MindMesh.Desktop.exe --export-workspace <dir> <out.html>  Export a workspace to standalone HTML");
        Console.WriteLine("  MindMesh.Desktop.exe --headless-check              Run non-GUI self-verification check");
        Console.WriteLine("  MindMesh.Desktop.exe --version                     Print version information");
        Console.WriteLine("  MindMesh.Desktop.exe --help                        Show this help message");
    }

    private static void EnsureConsoleAttached()
    {
        if (!Console.IsOutputRedirected)
        {
            _ = AttachConsole(AttachParentProcess);
        }
    }
}

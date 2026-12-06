using MindMesh.Core.Models;
using MindMesh.Core.Parsing;
using MindMesh.Core.Physics;

namespace MindMesh.Core.Storage;

/// <summary>
/// Creates a rich, interconnected 8-note 2026 knowledge mesh and starter focus history
/// so a brand-new MindMesh Studio workspace feels alive immediately on first launch.
/// </summary>
public static class DemoWorkspaceSeeder
{
    public static (List<NoteNode> Notes, List<FocusSession> Sessions) CreateStarterKnowledgeMesh(
        DateTimeOffset? referenceTime = null)
    {
        var now = (referenceTime ?? DateTimeOffset.UtcNow).ToUniversalTime();

        var notes = new List<NoteNode>
        {
            new()
            {
                Id = "note-hub",
                Slug = "mindmesh-studio-hub",
                Title = "MindMesh Studio Hub",
                Tags = ["hub", "pkm", "workflow"],
                ColorHex = "#6EA8FE",
                Pinned = true,
                X = 0,
                Y = 0,
                HasExplicitPosition = true,
                CreatedAt = now.AddDays(-14),
                UpdatedAt = now.AddHours(-2),
                FocusMinutesLogged = 50,
                MarkdownBody = """
                    # MindMesh Studio Hub

                    Welcome to your local-first thinking studio. Every note here is a plain `.md` file stored on your own disk, connected through live `[[Wiki-Links]]` and simulated in a 2D physics graph.

                    ## Core Pillars
                    - Ownership first: [[Local-First Software]]
                    - Networked writing: [[Zettelkasten & Wiki-Links|Zettelkasten Method]]
                    - Spatial intuition: [[Force-Directed Graph Physics]]
                    - Protected attention: [[Deep Work & Focus Sprints]]
                    - Modern synthesis: [[AI-Era Personal Knowledge]]

                    ## Weekly Cadence
                    Run a [[Weekly Synthesis Ritual]] every Sunday to connect stray notes and review focus logs. #pkm #workflow
                    """
            },
            new()
            {
                Id = "note-local-first",
                Slug = "local-first-software",
                Title = "Local-First Software",
                Tags = ["architecture", "local-first", "pkm"],
                ColorHex = "#5AD8A6",
                CreatedAt = now.AddDays(-12),
                UpdatedAt = now.AddDays(-1),
                FocusMinutesLogged = 45,
                MarkdownBody = """
                    # Local-First Software

                    Software should respect the longevity of your thoughts. Storing notes as standard Markdown with YAML frontmatter guarantees your vault remains readable decades from now without vendor lock-in.

                    ## Non-Negotiables
                    1. Instant offline startup with zero cloud round-trips.
                    2. Human-readable files you can grep, diff, and back up with Git.
                    3. Portable snapshots via standalone HTML exports.

                    Connects directly to [[MindMesh Studio Hub]], [[Zettelkasten & Wiki-Links]], and [[AI-Era Personal Knowledge]].

                    ```markdown
                    Example ignored syntax: [[This-Is-Code-Not-A-Link]] #notatag
                    ```
                    """
            },
            new()
            {
                Id = "note-zettelkasten",
                Slug = "zettelkasten-wiki-links",
                Title = "Zettelkasten & Wiki-Links",
                Tags = ["pkm", "writing", "synthesis"],
                ColorHex = "#B388FF",
                CreatedAt = now.AddDays(-11),
                UpdatedAt = now.AddDays(-2),
                FocusMinutesLogged = 25,
                MarkdownBody = """
                    # Zettelkasten & Wiki-Links

                    Folders force a note into a single hierarchy. Bidirectional `[[Wiki-Links]]` let a single concept participate in multiple mental models simultaneously.

                    ## Writing Rules
                    - Keep each note atomic and self-explanatory.
                    - Link ideas with context rather than bare tag dumps.
                    - Inspect backlinks during [[Weekly Synthesis Ritual]] to uncover emerging clusters.

                    Related ideas: [[Systems Thinking & Feedback Loops]], [[Local-First Software]], and [[AI-Era Personal Knowledge]].
                    """
            },
            new()
            {
                Id = "note-physics",
                Slug = "force-directed-graph-physics",
                Title = "Force-Directed Graph Physics",
                Tags = ["architecture", "physics", "visualization"],
                ColorHex = "#56CCF2",
                CreatedAt = now.AddDays(-10),
                UpdatedAt = now.AddDays(-3),
                FocusMinutesLogged = 60,
                MarkdownBody = """
                    # Force-Directed Graph Physics

                    A spatial knowledge graph reveals structure that flat lists hide: dense hubs, bridge concepts, and neglected orphans immediately stand out.

                    ## Simulation Forces
                    - **Coulomb Repulsion**: every pair of nodes pushes apart with inverse-square force so labels stay legible.
                    - **Hooke Springs**: explicit `[[Wiki-Links]]` pull related notes toward an ideal equilibrium distance.
                    - **Center Gravity & Damping**: keeps disconnected clusters in view and lets motion settle gracefully.

                    Try right-clicking any node to pin it like [[MindMesh Studio Hub]], or explore how topology mirrors [[Systems Thinking & Feedback Loops]].
                    """
            },
            new()
            {
                Id = "note-focus",
                Slug = "deep-work-focus-sprints",
                Title = "Deep Work & Focus Sprints",
                Tags = ["focus", "workflow", "productivity"],
                ColorHex = "#F5B971",
                CreatedAt = now.AddDays(-9),
                UpdatedAt = now.AddHours(-5),
                FocusMinutesLogged = 75,
                MarkdownBody = """
                    # Deep Work & Focus Sprints

                    Collecting notes is easy; synthesizing original insight requires uninterrupted cognitive blocks. Attaching timed focus sprints directly to a note turns passive reading into measurable output.

                    ## Sprint Cadence
                    - **25 min**: quick capture, editing, and linking backlinks.
                    - **45 min**: deep technical design or essay drafting.
                    - **60 min**: architecture problem-solving without context switching.

                    Pair focus logs with [[Weekly Synthesis Ritual]] and guard your attention in [[AI-Era Personal Knowledge]].
                    """
            },
            new()
            {
                Id = "note-ai-era",
                Slug = "ai-era-personal-knowledge",
                Title = "AI-Era Personal Knowledge",
                Tags = ["ai", "pkm", "synthesis"],
                ColorHex = "#F27474",
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now.AddHours(-8),
                FocusMinutesLogged = 45,
                MarkdownBody = """
                    # AI-Era Personal Knowledge

                    In 2026, generated text is abundant while vetted, personally internalized judgment is scarce. A curated local graph acts as an externalized prefrontal cortex grounded in real experience.

                    ## Why Curate Manually?
                    - Writing in your own words exposes gaps in understanding.
                    - Explicit links between [[Local-First Software]] and [[Systems Thinking & Feedback Loops]] build durable taste.
                    - Focused sessions from [[Deep Work & Focus Sprints]] compound into a private research canon.

                    See also: [[Zettelkasten & Wiki-Links]] and [[MindMesh Studio Hub]].
                    """
            },
            new()
            {
                Id = "note-systems",
                Slug = "systems-thinking-feedback-loops",
                Title = "Systems Thinking & Feedback Loops",
                Tags = ["systems", "synthesis", "mental-models"],
                ColorHex = "#6EA8FE",
                CreatedAt = now.AddDays(-6),
                UpdatedAt = now.AddDays(-1),
                FocusMinutesLogged = 25,
                MarkdownBody = """
                    # Systems Thinking & Feedback Loops

                    Complex systems behave according to their feedback structures rather than isolated components. The same applies to a personal research graph.

                    ## Reinforcing Loops in Thinking
                    - More atomic notes -> richer [[Zettelkasten & Wiki-Links|backlinks]] -> unexpected cross-domain analogies.
                    - Better visual layout via [[Force-Directed Graph Physics]] -> faster discovery of missing bridges.
                    - Consistent [[Deep Work & Focus Sprints]] -> higher signal-to-noise ratio in [[AI-Era Personal Knowledge]].
                    """
            },
            new()
            {
                Id = "note-ritual",
                Slug = "weekly-synthesis-ritual",
                Title = "Weekly Synthesis Ritual",
                Tags = ["workflow", "focus", "synthesis"],
                ColorHex = "#F5B971",
                CreatedAt = now.AddDays(-4),
                UpdatedAt = now.AddHours(-1),
                FocusMinutesLogged = 25,
                MarkdownBody = """
                    # Weekly Synthesis Ritual

                    A 25-minute end-of-week checklist to keep the graph crisp and actionable:

                    1. Filter for **Orphans** and connect each standalone note to at least one cluster.
                    2. Run **Shortest Path** between two seemingly distant ideas to spark fresh hypotheses.
                    3. Review completed [[Deep Work & Focus Sprints]] and plan next week's priority topic in [[MindMesh Studio Hub]].
                    4. Export an interactive HTML snapshot for offline reading or sharing.
                    """
            }
        };

        var edges = WikiLinkParser.BuildGraphEdges(notes, includeSharedTagEdges: true);
        var physics = new ForceGraphEngine();
        physics.InitializeLayout(notes, seed: 2026, baseRadius: 230.0, forceReset: false);
        physics.RunSteps(notes, edges, steps: 200, dt: 0.9);

        var sessions = new List<FocusSession>
        {
            new()
            {
                Id = "sess-001",
                NoteId = "note-physics",
                NoteTitle = "Force-Directed Graph Physics",
                StartedAt = now.AddDays(-2).AddMinutes(-60),
                CompletedAt = now.AddDays(-2),
                PlannedMinutes = 60,
                CompletedMinutes = 60,
                WasCompletedFully = true,
                ReflectionNote = "Tuned Coulomb repulsion and Hooke spring equilibrium."
            },
            new()
            {
                Id = "sess-002",
                NoteId = "note-local-first",
                NoteTitle = "Local-First Software",
                StartedAt = now.AddDays(-1).AddMinutes(-45),
                CompletedAt = now.AddDays(-1),
                PlannedMinutes = 45,
                CompletedMinutes = 45,
                WasCompletedFully = true,
                ReflectionNote = "Finalized YAML frontmatter schema and plain Markdown layout."
            },
            new()
            {
                Id = "sess-003",
                NoteId = "note-focus",
                NoteTitle = "Deep Work & Focus Sprints",
                StartedAt = now.AddHours(-2).AddMinutes(-25),
                CompletedAt = now.AddHours(-2),
                PlannedMinutes = 25,
                CompletedMinutes = 25,
                WasCompletedFully = true,
                ReflectionNote = "Outlined 25/45/60 minute focus block guidelines."
            }
        };

        return (notes, sessions);
    }
}

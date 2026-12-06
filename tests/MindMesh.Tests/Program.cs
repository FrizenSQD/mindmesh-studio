using MindMesh.Tests;

var allTests = new List<TestCase>();
allTests.AddRange(WikiLinkParserTests.GetTests());
allTests.AddRange(ForceGraphEngineTests.GetTests());
allTests.AddRange(FocusSprintTrackerTests.GetTests());
allTests.AddRange(WorkspaceRepositoryTests.GetTests());
allTests.AddRange(GraphHtmlExporterTests.GetTests());

return TestRunner.RunAll(allTests);

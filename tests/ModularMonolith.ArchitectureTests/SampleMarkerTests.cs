namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// R6: no file under <c>src/</c> or <c>shared/</c> carries the generator's sample marker.
///
/// The marker is the generator's instruction to a module author — this file is an example, delete
/// it — so it is correct in <c>.template/module/content/</c> and wrong everywhere else. A module
/// that still carries it is one somebody added to rather than replaced, and the next author will
/// copy the sample's shape instead of the repository's own.
///
/// **A freshly generated module arrives with its markers and turns this suite red until its
/// author deletes the samples.** That is the rule working, not a false alarm: the generator's
/// README names deleting them as the first step. No automated job hits it — the generator's CI
/// jobs build and test the generated module alone, never the repository's architecture suite.
///
/// Like every rule here it is proven against a deliberately broken fixture, because the sweep over
/// the real tree passes vacuously once the tree is clean.
/// </summary>
public sealed class SampleMarkerTests
{
    [Test]
    public async Task The_rule_flags_a_file_that_still_carries_the_marker()
    {
        var scratch = Directory.CreateTempSubdirectory("sample-marker-fixture");
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(scratch.FullName, "Leftover.cs"),
                $"// {ModuleBoundaryRules.SampleMarker} when you build your own module.{Environment.NewLine}");

            var violations = ModuleBoundaryRules.CheckSampleMarkers(scratch.FullName);

            await Assert.That(violations).Count().IsEqualTo(1);
            await Assert.That(violations[0]).Contains("Leftover.cs");
            await Assert.That(violations[0]).Contains(ModuleBoundaryRules.SampleMarkerRule);
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }

    [Test]
    public async Task The_rule_accepts_a_file_that_does_not()
    {
        var scratch = Directory.CreateTempSubdirectory("sample-marker-fixture");
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(scratch.FullName, "Written.cs"),
                $"// A comment this file actually needs.{Environment.NewLine}");

            await Assert.That(ModuleBoundaryRules.CheckSampleMarkers(scratch.FullName)).IsEmpty();
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }

    [Test]
    public async Task No_marker_remains_under_src_or_shared()
    {
        var root = RepositoryRoot();

        var violations = ModuleBoundaryRules.CheckSampleMarkers(
            Path.Combine(root, "src"),
            Path.Combine(root, "shared"));

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    [Test]
    public async Task The_template_still_carries_its_markers()
    {
        var content = Path.Combine(RepositoryRoot(), ".template", "module", "content");

        // The same rule read the other way round: here the marker is the point, and a template
        // that lost it would emit a sample nobody is told to delete.
        await Assert.That(ModuleBoundaryRules.CheckSampleMarkers(content)).IsNotEmpty();
    }

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ModularMonolith.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}

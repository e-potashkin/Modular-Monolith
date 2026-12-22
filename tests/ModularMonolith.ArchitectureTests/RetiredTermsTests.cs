namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The follow-up report on a save, the caller reference and the concurrency token are gone, and
/// neither the code, the generator's sample nor the rule files mention them. Tests are not
/// searched: a test may name a retired term to prove its absence.
/// </summary>
public sealed class RetiredTermsTests
{
    [Test]
    [Arguments("IDomainEventDispatchResult dispatchResult")]
    [Arguments("await unitOfWork.SaveReportingFollowUpFailureAsync(result, ct);")]
    [Arguments("order.FollowUpOwed")]
    [Arguments("a follow-up mark")]
    [Arguments("order.ReraisePlaced();")]
    [Arguments("catch (DbUpdateConcurrencyException)")]
    [Arguments("builder.Property<uint>(\"xmin\")")]
    [Arguments("a concurrency token")]
    [Arguments("OrderErrors.OrderChangedConcurrently")]
    [Arguments("record OrderPlaced : IIntegrationEvent;")]
    [Arguments("Order.IsValidTransition(from, to)")]
    [Arguments("order.CallerReference")]
    [Arguments("the unique caller reference")]
    [Arguments("a retry-safe command")]
    [Arguments("a key, or check-before-execute")]
    [Arguments("DomainEventDispatchResult result")]
    [Arguments("take the dispatch result")]
    [Arguments("re-raise the event")]
    [Arguments("the handler re-raises it")]
    [Arguments("builder.Property(x => x.Version).IsConcurrencyToken();")]
    [Arguments("builder.Property(x => x.Version).IsRowVersion();")]
    [Arguments("[ConcurrencyCheck]")]
    [Arguments("a caller-reference column")]
    [Arguments("record PlaceOrderCommand(string Reference)")]
    [Arguments("a concurrency-token column")]
    [Arguments("var concurrencyToken = 1;")]
    [Arguments("builder.UseXminAsConcurrencyToken();")]
    [Arguments("[Timestamp]")]
    [Arguments("a follow up mark")]
    [Arguments("the dispatch-result type")]
    [Arguments("dispatchResult.Failed")]
    public async Task The_search_names_the_file_and_the_line_of_a_retired_term(string line)
    {
        using var scratch = new ScratchFolder();
        await scratch.WriteAsync("Leftover.cs", $"// first line\n{line}\n");

        var (_, violations) = RetiredTerms.Scan(scratch.Path);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains("Leftover.cs:2");
    }

    [Test]
    [Arguments("var taxmining = 1;")]
    [Arguments("a timestamp column")]
    [Arguments("Event handlers must be idempotent.")]
    [Arguments("An integration event carries primitives only.")]
    public async Task The_search_accepts_text_that_only_resembles_a_retired_term(string line)
    {
        using var scratch = new ScratchFolder();
        await scratch.WriteAsync("Written.md", line);

        await Assert.That(RetiredTerms.Scan(scratch.Path).Violations).IsEmpty();
    }

    [Test]
    [Arguments("tests")]
    [Arguments("bin")]
    [Arguments("obj")]
    public async Task The_search_skips_tests_and_build_output(string folder)
    {
        using var scratch = new ScratchFolder();
        await scratch.WriteAsync(Path.Combine(folder, "Skipped.cs"), "xmin");

        await Assert.That(RetiredTerms.Scan(scratch.Path).Files).IsEmpty();
    }

    [Test]
    [Arguments("src")]
    [Arguments("shared")]
    [Arguments(".template")]
    [Arguments(".claude/rules")]
    [Arguments("AGENTS.md")]
    public async Task No_retired_term_remains(string path)
    {
        var (files, violations) = RetiredTerms.Scan(Path.Combine(RepositoryRoot(), path));

        // A search that read nothing proves nothing.
        await Assert.That(files).IsNotEmpty();
        await Assert.That(violations).IsEmpty().Because(string.Join(Environment.NewLine, violations));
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

    private sealed class ScratchFolder : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("retired-terms-fixture");

        public string Path => _folder.FullName;

        public async Task WriteAsync(string name, string content)
        {
            var file = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, content);
        }

        public void Dispose() => _folder.Delete(recursive: true);
    }
}

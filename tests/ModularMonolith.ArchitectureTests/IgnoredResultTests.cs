namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// No module drops an <c>ErrorOr</c> in silence. The compiler says nothing about one, so a refused move
/// would look like a change that was made.
/// </summary>
public sealed class IgnoredResultTests
{
    [Test]
    [Arguments("public void Run() { Move(); }")]
    [Arguments("public void Run() => Move();")]
    [Arguments("public async Task Run() { await MoveAsync(); }")]
    [Arguments("public void Run() { new List<int>().ForEach(_ => Move()); }")]
    [Arguments("public void Run(Sample? other) { other?.Move(); }")]
    [Arguments("public void Run() { if (true) { Local(); } void Local() { Move(); } }")]
    [Arguments("private readonly Action _run = () => Other.Move();")]
    public async Task A_result_dropped_in_silence_is_flagged(string member)
    {
        var violations = IgnoredResultRules.Check([("Sample.cs", Source(member))], "Fixture");

        await Assert.That(violations.Single()).Contains("Sample.cs:");
        await Assert.That(violations.Single()).Contains("ignores the result of");
    }

    [Test]
    [Arguments("public void Run() { _ = Move(); }")]
    [Arguments("public bool Run() { var moved = Move(); return moved.IsError; }")]
    [Arguments("public ErrorOr<Success> Run() => Move();")]
    [Arguments("public void Run() { new List<int>().Add(1); }")]
    public async Task A_result_that_is_used_or_dropped_openly_is_accepted(string member) =>
        await Assert.That(IgnoredResultRules.Check([("Sample.cs", Source(member))], "Fixture")).IsEmpty();

    /// <summary>A call the compiler cannot resolve has no type, so the rule must not pass over it.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_source_that_does_not_compile_is_flagged() =>
        await Assert.That(IgnoredResultRules.Check([("Sample.cs", Source("public void Run() { Missing(); }"))], "Fixture").Single())
            .Contains("cannot be read");

    [Test]
    [MethodDataSource(typeof(ModuleOwnershipTests), nameof(ModuleOwnershipTests.ModulesOnDisk))]
    public async Task No_layer_of_a_module_drops_a_result_in_silence(string module)
    {
        string[] projects = [
            .. Directory.GetFiles(Path.Combine(RepositoryRoot(), "src", "Modules", module), "*.csproj", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}tests{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
        ];
        await Assert.That(projects).IsNotEmpty();

        string[] violations = [
            .. projects.SelectMany(project => IgnoredResultRules.Check(SourcesOf(project), Path.GetFileNameWithoutExtension(project)))
        ];

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    private static string Source(string member) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using ErrorOr;

        public sealed class Sample
        {
            private static readonly Sample Other = new();

            {{member}}

            private ErrorOr<Success> Move() => Result.Success;

            private Task<ErrorOr<Success>> MoveAsync() => Task.FromResult(Move());
        }
        """;

    /// <summary>A project's own files, and the global usings the build wrote for it.</summary>
    private static IEnumerable<(string Path, string Text)> SourcesOf(string project)
    {
        var folder = Path.GetDirectoryName(project)!;
        var output = new DirectoryInfo(AppContext.BaseDirectory);
        var usings = Path.Combine(
            folder, "obj", output.Parent!.Name, output.Name, $"{Path.GetFileNameWithoutExtension(project)}.GlobalUsings.g.cs");

        return Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(folder, path).StartsWith("obj", StringComparison.Ordinal)
                && !Path.GetRelativePath(folder, path).StartsWith("bin", StringComparison.Ordinal))
            .Append(usings)
            .Select(path => (path, File.ReadAllText(path)));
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

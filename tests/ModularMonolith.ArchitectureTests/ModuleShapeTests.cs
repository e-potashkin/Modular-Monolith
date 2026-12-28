using System.Reflection;
using ErrorOr;
using ModularMonolith.SharedKernel.Api.Modules;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The modules teach one simple shape, and <c>AGENTS.md</c> says where each part of it is shown.
/// Each check is also proven against a fixture that breaks it.
/// </summary>
public sealed class ModuleShapeTests
{
    [Test]
    public async Task A_command_handler_with_a_base_class_is_flagged()
    {
        var violations = ModuleShapeRules.CheckFlatHandlers([typeof(DerivedHandler), typeof(FlatHandler)]);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains(nameof(DerivedHandler));
    }

    [Test]
    public async Task No_command_handler_of_a_module_has_a_base_class()
    {
        var violations = ModuleShapeRules.CheckFlatHandlers(ModuleTypes());

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    [Test]
    public async Task An_aggregate_open_to_its_callers_is_flagged_for_each_opening()
    {
        var violations = ModuleShapeRules.CheckAggregates([typeof(OpenAggregate), typeof(ClosedAggregate)]);

        await Assert.That(violations).Count().IsEqualTo(3);
        await Assert.That(violations[0]).Contains("public constructor");
        await Assert.That(violations[1]).Contains(nameof(OpenAggregate.Name));
        await Assert.That(violations[2]).Contains("0 factories");
    }

    [Test]
    public async Task An_aggregate_whose_factory_cannot_refuse_is_flagged()
    {
        var violations = ModuleShapeRules.CheckAggregates([typeof(UncheckedAggregate), typeof(ClosedAggregate)]);

        await Assert.That(violations).Count().IsEqualTo(1);
        await Assert.That(violations[0]).Contains("ErrorOr<UncheckedAggregate>");
    }

    [Test]
    public async Task Every_aggregate_of_a_module_is_built_by_one_factory_and_changed_only_by_its_methods()
    {
        var violations = ModuleShapeRules.CheckAggregates(ModuleTypes());

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    [Test]
    public async Task A_value_object_open_to_its_callers_is_flagged_for_each_opening()
    {
        var violations = ModuleShapeRules.CheckValueObjects([typeof(OpenValue), typeof(ClosedValue)]);

        await Assert.That(violations).Count().IsEqualTo(4);
        await Assert.That(violations.All(message => message.Contains(nameof(OpenValue)))).IsTrue();
        await Assert.That(violations[0]).Contains("sealed");
        await Assert.That(violations[1]).Contains("public constructor");
        await Assert.That(violations[2]).Contains("'Number'");
        await Assert.That(violations[3]).Contains("ErrorOr");
    }

    /// <summary>A struct always has a default value, which no factory has checked.</summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task A_value_object_that_is_a_struct_is_flagged()
    {
        var violations = ModuleShapeRules.CheckValueObjects([typeof(StructValue)]);

        await Assert.That(violations).Contains(message => message.Contains("struct"));
    }

    [Test]
    public async Task Every_value_object_of_a_module_checks_itself_and_never_changes()
    {
        Type[] valueObjects = [.. ModuleTypes().Where(ModuleShapeRules.IsValueObject)];
        await Assert.That(valueObjects.Select(type => type.Name)).Contains("Quantity");

        var violations = ModuleShapeRules.CheckValueObjects(valueObjects);

        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    [Test]
    [Arguments("`MissingType`")]
    [Arguments("`ClosedAggregate.MissingMember`")]
    [Arguments("nothing in code")]
    public async Task A_conventions_row_that_names_nothing_real_is_flagged(string where)
    {
        var table = $"| Convention | Where |\n|---|---|\n| Good | `ClosedAggregate.Create` |\n| Bad | {where} |\n\nMore text.";

        var (rows, violations) = ModuleShapeRules.CheckConventionsTable(table, [typeof(ClosedAggregate)]);

        await Assert.That(rows).IsEqualTo(2);
        await Assert.That(violations).Count().IsEqualTo(1);
    }

    [Test]
    public async Task The_conventions_table_has_seven_rows_and_names_only_what_exists()
    {
        var document = await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), "AGENTS.md"));

        var (rows, violations) = ModuleShapeRules.CheckConventionsTable(document, ModuleTypes());

        await Assert.That(rows).IsEqualTo(7);
        await Assert.That(violations).IsEmpty().Because(string.Join("; ", violations));
    }

    private static Type[] ModuleTypes() =>
        [.. ModuleDiscovery.DiscoverAssemblies().SelectMany(assembly => assembly.GetTypes())];

    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ModularMonolith.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private sealed record FixtureCommand : ICommand;

    private abstract class HandlerBase;

    private sealed class DerivedHandler : HandlerBase, ICommandHandler<FixtureCommand>
    {
        public Task<ErrorOr<Success>> Handle(FixtureCommand request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class FlatHandler : ICommandHandler<FixtureCommand>
    {
        public Task<ErrorOr<Success>> Handle(FixtureCommand request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class OpenAggregate : AggregateRoot
    {
        public string Name { get; set; } = string.Empty;
    }

    private record OpenValue(int Number);

    private sealed record ClosedValue
    {
        private ClosedValue(int number) => Number = number;

        public int Number { get; }

        public static ErrorOr<ClosedValue> Create(int number) => new ClosedValue(number);
    }

    private readonly record struct StructValue
    {
        public static ErrorOr<StructValue> Create() => default(StructValue);
    }

    private sealed class ClosedAggregate : AggregateRoot
    {
        private ClosedAggregate()
        {
        }

        public string Name { get; private set; } = string.Empty;

        public static ErrorOr<ClosedAggregate> Create() => new ClosedAggregate();
    }

    private sealed class UncheckedAggregate : AggregateRoot
    {
        private UncheckedAggregate()
        {
        }

        public static UncheckedAggregate Create() => new();
    }
}

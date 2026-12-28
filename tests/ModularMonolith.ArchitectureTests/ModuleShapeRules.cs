using System.Reflection;
using System.Text.RegularExpressions;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The shape a module author copies: a command handler with no base class, an aggregate built by
/// one factory that can refuse, and a conventions table that names things that exist.
/// </summary>
public static partial class ModuleShapeRules
{
    private const BindingFlags DeclaredPublic = BindingFlags.Public | BindingFlags.DeclaredOnly;

    /// <summary>A command handler derives from no base class, so its use case reads in one place.</summary>
    /// <param name="types">The types to look through.</param>
    /// <returns>One message per command handler that has a base class.</returns>
    public static IReadOnlyList<string> CheckFlatHandlers(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);

        return [
            .. types
                .Where(type => type.IsClass && type.GetInterfaces().Any(IsCommandHandler))
                .Where(type => type.BaseType != typeof(object))
                .Select(type => $"Command handler '{type.Name}' derives from '{type.BaseType!.Name}'.")
        ];
    }

    /// <summary>An aggregate has one factory, which can refuse, no public constructor and no public setter.</summary>
    /// <param name="types">The types to look through.</param>
    /// <returns>One message per breach.</returns>
    public static IReadOnlyList<string> CheckAggregates(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);

        var violations = new List<string>();
        foreach (var type in types.Where(type => type.IsSubclassOf(typeof(AggregateRoot))))
        {
            if (type.GetConstructors().Length > 0)
            {
                violations.Add($"Aggregate '{type.Name}' has a public constructor.");
            }

            violations.AddRange(type.GetProperties(DeclaredPublic | BindingFlags.Instance)
                .Where(property => property.GetSetMethod() is not null)
                .Select(property => $"Aggregate '{type.Name}' has a public setter on '{property.Name}'."));

            MethodInfo[] factories = [
                .. type.GetMethods(DeclaredPublic | BindingFlags.Static)
                    .Where(method => method.ReturnType == type || IsCheckedFactoryOf(type, method))
            ];
            if (factories.Length != 1)
            {
                violations.Add($"Aggregate '{type.Name}' has {factories.Length} factories instead of one.");
            }

            violations.AddRange(factories
                .Where(factory => !IsCheckedFactoryOf(type, factory))
                .Select(factory => $"Factory '{type.Name}.{factory.Name}' does not return ErrorOr<{type.Name}>, so it cannot refuse."));
        }

        return violations;
    }

    /// <summary>A module's value objects are the types in its domain's <c>ValueObjects</c> folder.</summary>
    /// <param name="type">The type to look at.</param>
    /// <returns>Whether the type is a value object.</returns>
    public static bool IsValueObject(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        return !type.IsNested && type.Namespace?.EndsWith(".Domain.ValueObjects", StringComparison.Ordinal) == true;
    }

    /// <summary>A value object cannot exist with a value it refuses, and cannot change.</summary>
    /// <param name="types">The types to look through.</param>
    /// <returns>One message per breach.</returns>
    public static IReadOnlyList<string> CheckValueObjects(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);

        var violations = new List<string>();
        foreach (var type in types)
        {
            if (type.IsValueType)
            {
                violations.Add($"Value object '{type.Name}' is a struct, and its default value passes no check.");
            }

            if (!type.IsSealed)
            {
                violations.Add($"Value object '{type.Name}' is not sealed.");
            }

            if (type.GetConstructors().Length > 0)
            {
                violations.Add($"Value object '{type.Name}' has a public constructor.");
            }

            // An init accessor counts: a with expression would change the value past the factory.
            violations.AddRange(type.GetProperties(DeclaredPublic | BindingFlags.Instance)
                .Where(property => property.GetSetMethod() is not null)
                .Select(property => $"Value object '{type.Name}' has a public setter on '{property.Name}'."));

            if (type.GetMethods(DeclaredPublic | BindingFlags.Static).Count(method => IsCheckedFactoryOf(type, method)) != 1)
            {
                violations.Add($"Value object '{type.Name}' has no single factory that returns ErrorOr<{type.Name}>.");
            }
        }

        return violations;
    }

    /// <summary>Reads the rows of the conventions table and looks each named type or member up.</summary>
    /// <param name="document">The text that holds the table.</param>
    /// <param name="types">The types the table may name.</param>
    /// <returns>The number of rows, and one message per name that does not exist.</returns>
    public static (int Rows, IReadOnlyList<string> Violations) CheckConventionsTable(
        string document,
        IReadOnlyCollection<Type> types)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(types);

        string[] rows = [
            .. document
                .Split('\n')
                .SkipWhile(line => !line.StartsWith("| Convention | Where |", StringComparison.Ordinal))
                .Skip(2)
                .TakeWhile(line => line.StartsWith('|'))
        ];

        string[] violations = [.. rows.SelectMany(row => ViolationsOf(row, types))];
        return (rows.Length, violations);
    }

    /// <summary>Looks a type, or a member written as <c>Type.Member</c>, up.</summary>
    /// <param name="name">The name as a document writes it.</param>
    /// <param name="types">The types the document may name.</param>
    /// <returns>Whether it exists.</returns>
    internal static bool Exists(string name, IReadOnlyCollection<Type> types)
    {
        var parts = name.Split('.');
        return types.Any(type => type.Name == parts[0] && (parts.Length == 1 || type.GetMember(parts[1]).Length > 0));
    }

    private static IEnumerable<string> ViolationsOf(string row, IReadOnlyCollection<Type> types)
    {
        string[] names = [.. CodeSpan().Matches(row).Select(match => match.Groups[1].Value)];
        return names.Length == 0
            ? [$"The conventions row '{row.Trim()}' names nothing."]
            : names.Where(name => !Exists(name, types)).Select(name => $"The conventions table names '{name}', which does not exist.");
    }

    private static bool IsCheckedFactoryOf(Type type, MethodInfo method) =>
        method.ReturnType == typeof(ErrorOr.ErrorOr<>).MakeGenericType(type);

    private static bool IsCommandHandler(Type type) =>
        type.IsGenericType
        && (type.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
            || type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>));

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex CodeSpan();
}

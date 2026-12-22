using System.Reflection;
using System.Text.RegularExpressions;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Domain.Abstractions;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// The shape a module author copies: a command handler with no base class, an aggregate built by
/// one factory, and a conventions table that names things that exist.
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

    /// <summary>An aggregate has one factory, no public constructor and no public setter.</summary>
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

            var factories = type.GetMethods(DeclaredPublic | BindingFlags.Static).Count(method => method.ReturnType == type);
            if (factories != 1)
            {
                violations.Add($"Aggregate '{type.Name}' has {factories} factories instead of one.");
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

    private static IEnumerable<string> ViolationsOf(string row, IReadOnlyCollection<Type> types)
    {
        string[] names = [.. CodeSpan().Matches(row).Select(match => match.Groups[1].Value)];
        return names.Length == 0
            ? [$"The conventions row '{row.Trim()}' names nothing."]
            : names.Where(name => !Exists(name, types)).Select(name => $"The conventions table names '{name}', which does not exist.");
    }

    private static bool Exists(string name, IReadOnlyCollection<Type> types)
    {
        var parts = name.Split('.');
        return types.Any(type => type.Name == parts[0] && (parts.Length == 1 || type.GetMember(parts[1]).Length > 0));
    }

    private static bool IsCommandHandler(Type type) =>
        type.IsGenericType
        && (type.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
            || type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>));

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex CodeSpan();
}

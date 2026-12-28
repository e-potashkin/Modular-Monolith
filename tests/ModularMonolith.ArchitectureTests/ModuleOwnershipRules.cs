using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using NetArchTest.Rules;

namespace ModularMonolith.ArchitectureTests;

/// <summary>
/// What a module owns, as pure checkers: its domain model, its tables and its folder of the wire
/// contract. Each returns the violations, each message naming the module and the rule.
/// </summary>
public static partial class ModuleOwnershipRules
{
    public const string DataOwnershipRule = "R9 data ownership";
    public const string WireContractRule = "R10 wire contract";
    public const string ForeignSqlRule = "R11 no SQL over another module's schema";

    private const string WireContractNamespace = "ModularMonolith.Contracts";

    private static readonly string[] DomainMayReference = ["ErrorOr", "ModularMonolith.SharedKernel.Domain"];
    private static readonly string[] OutsideNamespaces = ["System.IO", "System.Net", "System.Data"];
    private static readonly string[] OutsideTypes = ["System.TimeProvider", "System.Console", "System.Random", "System.Environment"];
    private static readonly string[] ClockReads = ["get_Now", "get_UtcNow", "get_Today"];

    /// <summary>
    /// A module's domain references the runtime, the result type and the shared domain, and nothing
    /// else. Another module's contracts are open to its application layer, never to its domain: a
    /// model that speaks another module's language changes when that module does.
    /// </summary>
    public static IReadOnlyList<string> CheckDomainReferences(string moduleName, IEnumerable<string> referencedAssemblies) =>
    [
        .. referencedAssemblies
            .Where(name => !name.StartsWith("System.", StringComparison.Ordinal) && !DomainMayReference.Contains(name))
            .Select(name => $"{ModuleBoundaryRules.DomainPurityRule}: module '{moduleName}' domain references '{name}'.")
    ];

    /// <summary>
    /// A module's domain is given its values: it reads no clock, no file, no network, no console, no
    /// random number and no environment. The moment of a change is a parameter.
    /// </summary>
    public static IReadOnlyList<string> CheckDomainDeterminism(string moduleName, Assembly domainAssembly)
    {
        ArgumentNullException.ThrowIfNull(domainAssembly);

        return Read(domainAssembly, reader => reader.MemberReferences
            .Select(reader.GetMemberReference)
            .Where(member => member.Parent.Kind == HandleKind.TypeReference)
            .Select(member => (
                Type: reader.GetTypeReference((TypeReferenceHandle)member.Parent),
                Name: reader.GetString(member.Name)))
            .Select(member => (
                Namespace: reader.GetString(member.Type.Namespace),
                Type: $"{reader.GetString(member.Type.Namespace)}.{reader.GetString(member.Type.Name)}",
                member.Name))
            .Where(member => ReadsOutside(member.Namespace, member.Type, member.Name))
            .Select(member => $"{ModuleBoundaryRules.DomainPurityRule}: module '{moduleName}' domain uses '{member.Type}.{member.Name}'; pass the value in.")
            .Distinct(StringComparer.Ordinal)
            .ToArray());
    }

    /// <summary>
    /// A module maps its own schema. It maps no table or view of another module. A shared table that
    /// no module owns is excluded from its migrations. No foreign key leaves the schema.
    /// </summary>
    /// <param name="moduleName">The module.</param>
    /// <param name="schema">The schema the module owns.</param>
    /// <param name="otherSchemas">The schemas the other modules own.</param>
    /// <param name="model">The design-time model of one of the module's contexts.</param>
    /// <returns>One message per violation.</returns>
    public static IReadOnlyList<string> CheckDataModel(
        string moduleName,
        string schema,
        IReadOnlyCollection<string> otherSchemas,
        IModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        var violations = new List<string>();
        foreach (var entity in model.GetEntityTypes())
        {
            if (entity.GetViewName() is { } view && otherSchemas.Contains(entity.GetViewSchema()))
            {
                violations.Add($"{DataOwnershipRule}: module '{moduleName}' maps the view '{entity.GetViewSchema()}.{view}' of another module.");
            }

            if (entity.GetTableName() is null)
            {
                continue;
            }

            if (otherSchemas.Contains(SchemaOf(entity)))
            {
                violations.Add($"{DataOwnershipRule}: module '{moduleName}' maps the table '{TableOf(entity)}' of another module.");
            }
            else if (SchemaOf(entity) != schema && !entity.IsTableExcludedFromMigrations())
            {
                violations.Add($"{DataOwnershipRule}: module '{moduleName}' maps '{TableOf(entity)}' outside its schema '{schema}'. Exclude it with ExcludeFromMigrations.");
            }

            violations.AddRange(entity.GetForeignKeys()
                .Where(key => key.PrincipalEntityType.GetTableName() is not null
                    && SchemaOf(key.PrincipalEntityType) != SchemaOf(entity))
                .Select(key => $"{DataOwnershipRule}: module '{moduleName}' has a foreign key from '{TableOf(entity)}' to '{TableOf(key.PrincipalEntityType)}', in another schema."));
        }

        return violations;
    }

    /// <summary>
    /// A module's presentation layer uses its own folder of the public wire contract. No other layer
    /// uses the wire contract at all: a use case returns its own types.
    /// </summary>
    /// <param name="moduleName">The module, which is also the name of its folder.</param>
    /// <param name="layer">The layer the assembly holds.</param>
    /// <param name="contractFolders">Every folder of the wire contract.</param>
    /// <param name="assembly">The module assembly to look through.</param>
    /// <returns>One message per type that breaks the rule.</returns>
    public static IReadOnlyList<string> CheckWireContract(
        string moduleName,
        string layer,
        IReadOnlyCollection<string> contractFolders,
        Assembly assembly)
    {
        string[] closed = [
            .. contractFolders
                .Where(folder => layer != "Api" || folder != moduleName)
                .Select(folder => $"{WireContractNamespace}.{folder}")
        ];

        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(closed).GetResult();

        return [
            .. (result.FailingTypeNames ?? [])
                .Select(type => $"{WireContractRule}: '{type}' of module '{moduleName}' ({layer}) uses one of {string.Join(", ", closed)}.")
        ];
    }

    /// <summary>
    /// No SQL text of a module names another module's schema. The check reads string literals, so it
    /// does not see a schema name that the code puts into the text at run time.
    /// </summary>
    /// <param name="moduleName">The module.</param>
    /// <param name="otherSchemas">The schemas the other modules own.</param>
    /// <param name="literals">The string literals of the module.</param>
    /// <returns>One message per literal and schema.</returns>
    public static IReadOnlyList<string> CheckSql(
        string moduleName,
        IReadOnlyCollection<string> otherSchemas,
        IEnumerable<string> literals) =>
    [
        .. literals
            .Where(literal => SqlKeyword().IsMatch(literal))
            .SelectMany(literal => otherSchemas
                .Where(schema => NamesSchema(literal, schema))
                .Select(schema => $"{ForeignSqlRule}: module '{moduleName}' names the schema '{schema}' in \"{literal.Trim()}\"."))
    ];

    /// <summary>Every string literal the code of an assembly loads.</summary>
    /// <param name="assembly">The assembly to read.</param>
    /// <returns>The literals.</returns>
    public static IReadOnlyList<string> LiteralsOf(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        return Read(assembly, reader =>
        {
            var literals = new List<string>();

            // The heap starts with an empty string, which is not a literal of the code.
            var handle = reader.GetNextHandle(MetadataTokens.UserStringHandle(0));
            for (; !handle.IsNil; handle = reader.GetNextHandle(handle))
            {
                literals.Add(reader.GetUserString(handle));
            }

            return literals;
        });
    }

    private static T Read<T>(Assembly assembly, Func<MetadataReader, T> read)
    {
        using var file = new PEReader(File.OpenRead(assembly.Location));
        return read(file.GetMetadataReader());
    }

    // The compiler itself reads the current thread's identifier in an iterator.
    private static bool ReadsOutside(string typeNamespace, string type, string member) =>
        OutsideNamespaces.Any(root => typeNamespace == root || typeNamespace.StartsWith($"{root}.", StringComparison.Ordinal))
        || (OutsideTypes.Contains(type) && member != "get_CurrentManagedThreadId")
        || (type is "System.DateTime" or "System.DateTimeOffset" && ClockReads.Contains(member));

    private static bool NamesSchema(string sql, string schema) => Regex.IsMatch(
        sql,
        $"""(?<![\w."])"?{Regex.Escape(schema)}"?\s*\.\s*"?\w""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string? SchemaOf(IReadOnlyEntityType entity) => entity.GetSchema() ?? entity.Model.GetDefaultSchema();

    private static string TableOf(IReadOnlyEntityType entity) => $"{SchemaOf(entity)}.{entity.GetTableName()}";

    [GeneratedRegex(
        @"\b(select|insert|update|delete|from|join|into|table|index|references|truncate)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SqlKeyword();
}

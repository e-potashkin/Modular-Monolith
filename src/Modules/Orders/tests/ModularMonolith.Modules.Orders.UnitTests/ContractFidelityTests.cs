using System.Text.RegularExpressions;
using FluentValidation.Results;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>
/// The contract may only publish strings the service can actually send. Three review passes each
/// found an example that did not — a paraphrase of an error description, or a validation message
/// no rule produces — so these two tests exist to make that class of defect impossible rather
/// than to catch its current instances. A reviewer reading an example should be able to trust it.
/// </summary>
public sealed partial class ContractFidelityTests
{
    /// <summary>The one title that comes from the framework rather than the module's catalog.</summary>
    private const string ValidationProblemTitle = "One or more validation errors occurred.";

    [Test]
    public async Task Every_problem_title_the_contract_publishes_is_a_catalog_description()
    {
        var published = TitleLine().Matches(Contract())
            .Select(match => match.Groups["title"].Value)
            .Where(title => title != ValidationProblemTitle)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        await Assert.That(published).IsNotEmpty();

        // ApiController sets ProblemDetails.title from Error.Description, so anything else is a
        // string the service cannot send however the caller provokes it.
        var descriptions = CatalogDescriptions();
        var strangers = published.Where(title => !descriptions.Contains(title)).ToArray();

        await Assert.That(strangers).IsEmpty()
            .Because($"these titles are in no OrderErrors description: {string.Join(" | ", strangers)}");
    }

    [Test]
    public async Task Every_validation_message_the_contract_publishes_is_one_a_validator_produces()
    {
        var published = ValidationMessage().Matches(Contract())
            .Where(match => !match.Groups["key"].Value.StartsWith('$'))
            .Select(match => match.Groups["message"].Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        await Assert.That(published).IsNotEmpty();

        // An identifier the message names differs between the contract's example and this run,
        // so compare the sentences rather than the particular order or product.
        var producible = Producible().Select(Anonymise).ToHashSet(StringComparer.Ordinal);
        var strangers = published.Where(message => !producible.Contains(Anonymise(message))).ToArray();

        await Assert.That(strangers).IsEmpty()
            .Because($"no rule produces these: {string.Join(" | ", strangers)}");
    }

    /// <summary>
    /// Every message the placement validator can emit, gathered by running it over inputs that
    /// break each rule. A key beginning <c>$</c> is excluded by the caller: model binding answers
    /// those before the validator runs, so they are the framework's wording, not a rule's.
    /// </summary>
    private static HashSet<string> Producible()
    {
        var validator = new PlaceOrderCommandValidator();
        var product = Guid.CreateVersion7();
        var longReference = new string('r', Order.ReferenceMaxLength + 1);

        PlaceOrderCommand[] invalid =
        [
            new(string.Empty, []),
            new(longReference, [new OrderLine(product, 1)]),
            new("ref", [new OrderLine(product, 0)]),
            new("ref", [new OrderLine(product, 10_001)]),
            new("ref", [.. Enumerable.Range(0, 101).Select(_ => new OrderLine(Guid.CreateVersion7(), 1))]),
            new("ref", [new OrderLine(product, 1), new OrderLine(product, 2)]),
        ];

        return [.. invalid
            .SelectMany(command => validator.Validate(command).Errors)
            .Select((ValidationFailure failure) => failure.ErrorMessage)];
    }

    /// <summary>Every description the catalog's static entries carry.</summary>
    private static HashSet<string> CatalogDescriptions()
    {
        var catalog = typeof(OrderErrors);
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;

        return [.. catalog.GetProperties(flags)
            .Select(property => property.GetValue(null))
            .Concat(catalog.GetFields(flags).Select(field => field.GetValue(null)))
            .OfType<ErrorOr.Error>()
            .Select(error => error.Description)];
    }

    private static string Anonymise(string message) => Identifier().Replace(message, "{id}");

    private static string Contract()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ModularMonolith.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        return File.ReadAllText(Path.Combine(
            root, "docs", "features", "orders-write-side", "contracts", "openapi.yaml"));
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex Identifier();

    [GeneratedRegex("""^\s*title:\s*"(?<title>[^"]*)"\s*$""", RegexOptions.Multiline)]
    private static partial Regex TitleLine();

    [GeneratedRegex("""^\s*"?(?<key>[^":\n]+)"?:\s*\["(?<message>[^"]*)"\]\s*$""", RegexOptions.Multiline)]
    private static partial Regex ValidationMessage();
}

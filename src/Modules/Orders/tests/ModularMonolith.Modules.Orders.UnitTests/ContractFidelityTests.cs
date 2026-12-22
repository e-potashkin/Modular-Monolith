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
    /// <summary>The contract is ahead of the code by one error, until placement asks the Catalog.</summary>
    private const string NotBuiltYet = "Orders.ProductsCannotBeOrdered";

    [Test]
    public async Task Every_error_the_contract_publishes_for_orders_is_in_the_catalog_word_for_word()
    {
        // The contract covers both example modules, so the code says whose error an example is.
        var published = ProblemExample().Matches(Contract())
            .Select(match => (Code: match.Groups["code"].Value, Title: match.Groups["title"].Value))
            .Where(example => example.Code.StartsWith("Orders.", StringComparison.Ordinal)
                && example.Code != NotBuiltYet)
            .Distinct()
            .ToArray();

        await Assert.That(published).IsNotEmpty();

        // ApiController sets ProblemDetails.title from Error.Description, so anything else is a
        // string the service cannot send however the caller provokes it.
        var catalog = CatalogErrors();
        var strangers = published.Where(example => !catalog.Contains(example)).ToArray();

        await Assert.That(strangers).IsEmpty()
            .Because($"these are in no OrderErrors entry: {string.Join(" | ", strangers)}");
    }

    [Test]
    public async Task Every_validation_message_the_contract_publishes_is_one_a_validator_produces()
    {
        var published = ValidationMessage().Matches(OrdersPaths())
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

    /// <summary>The code and description of every static entry in the catalog.</summary>
    private static HashSet<(string Code, string Title)> CatalogErrors() =>
        [.. typeof(OrderErrors)
            .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Select(property => property.GetValue(null))
            .OfType<ErrorOr.Error>()
            .Select(error => (error.Code, error.Description))];

    /// <summary>The part of the contract that describes this module's operations.</summary>
    private static string OrdersPaths()
    {
        var contract = Contract();
        var start = contract.IndexOf("\n  /api/v1/orders:", StringComparison.Ordinal);
        return contract[start..contract.IndexOf("\ncomponents:", start, StringComparison.Ordinal)];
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
            root, "docs", "features", "example-modules-catalog-orders", "contracts", "openapi.yaml"));
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex Identifier();

    [GeneratedRegex("""title:\s*"(?<title>[^"]*)"\s*\n\s*status:\s*\d+\s*\n\s*code:\s*"(?<code>[^"]+)""")]
    private static partial Regex ProblemExample();

    [GeneratedRegex("""^\s*"?(?<key>[^":\n]+)"?:\s*\["(?<message>[^"]*)"\]\s*$""", RegexOptions.Multiline)]
    private static partial Regex ValidationMessage();
}

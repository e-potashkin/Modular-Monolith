using System.Text.RegularExpressions;
using ModularMonolith.Modules.Catalog.Application.Commands.AddProduct;
using ModularMonolith.Modules.Catalog.Application.Queries.ListProducts;
using ModularMonolith.Modules.Catalog.Domain.Errors;

namespace ModularMonolith.Modules.Catalog.UnitTests;

/// <summary>
/// The contract may only publish strings this module can actually send. The Orders suite checks its
/// own half of the same document; the two repeat each other because no module reads another's.
/// </summary>
public sealed partial class ContractFidelityTests
{
    [Test]
    public async Task Every_error_the_contract_publishes_for_products_is_in_the_catalog_word_for_word()
    {
        // The contract covers both example modules, so the code says whose error an example is.
        var published = ProblemExample().Matches(Contract())
            .Select(match => (Code: match.Groups["code"].Value, Title: match.Groups["title"].Value))
            .Where(example => example.Code.StartsWith("Catalog.", StringComparison.Ordinal))
            .Distinct()
            .ToArray();

        await Assert.That(published).IsNotEmpty();

        // ApiController sets ProblemDetails.title from Error.Description, so anything else is a
        // string the service cannot send however the caller provokes it.
        var catalog = CatalogErrors();
        var strangers = published.Where(example => !catalog.Contains(example)).ToArray();

        await Assert.That(strangers).IsEmpty()
            .Because($"these are in no ProductErrors entry: {string.Join(" | ", strangers)}");
    }

    [Test]
    public async Task Every_validation_message_the_contract_publishes_is_one_a_validator_produces()
    {
        // Model binding answers under '$' and 'request' before a validator runs, in the framework's wording.
        var published = ValidationMessage().Matches(ProductsPaths())
            .Where(match => match.Groups["key"].Value is not "request" and not ['$', ..])
            .Select(match => match.Groups["message"].Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        await Assert.That(published).IsNotEmpty();

        var producible = Producible();
        var strangers = published.Where(message => !producible.Contains(message)).ToArray();

        await Assert.That(strangers).IsEmpty()
            .Because($"no rule produces these: {string.Join(" | ", strangers)}");
    }

    /// <summary>Every message the module's two validators can emit, gathered by breaking each rule.</summary>
    private static HashSet<string> Producible()
    {
        AddProductCommand[] products = [new(string.Empty, -1m), new("a\0b", 0m)];
        ListProductsQuery[] pages = [new(0, 0)];

        return
        [
            .. products.SelectMany(command => new AddProductCommandValidator().Validate(command).Errors).Select(failure => failure.ErrorMessage),
            .. pages.SelectMany(query => new ListProductsQueryValidator().Validate(query).Errors).Select(failure => failure.ErrorMessage),
        ];
    }

    /// <summary>The code and description of every static entry in the catalog.</summary>
    private static HashSet<(string Code, string Title)> CatalogErrors() =>
        [
            .. typeof(ProductErrors)
                .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Select(property => property.GetValue(null))
                .OfType<ErrorOr.Error>()
                .Select(error => (error.Code, error.Description))
        ];

    /// <summary>The part of the contract that describes this module's operations.</summary>
    private static string ProductsPaths()
    {
        var contract = Contract();
        var start = contract.IndexOf("\n  /api/v1/products:", StringComparison.Ordinal);
        return contract[start..contract.IndexOf("\n  /api/v1/orders:", start, StringComparison.Ordinal)];
    }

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

    [GeneratedRegex("""title:\s*"(?<title>[^"]*)"\s*\n\s*status:\s*\d+\s*\n\s*code:\s*"(?<code>[^"]+)""")]
    private static partial Regex ProblemExample();

    [GeneratedRegex("""^\s*"?(?<key>[^":\n]+)"?:\s*\["(?<message>[^"]*)"\]\s*$""", RegexOptions.Multiline)]
    private static partial Regex ValidationMessage();
}

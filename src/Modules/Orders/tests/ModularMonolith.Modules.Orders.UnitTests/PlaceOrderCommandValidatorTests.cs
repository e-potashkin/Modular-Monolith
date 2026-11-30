using FluentValidation.Results;
using ModularMonolith.Modules.Orders.Application.Commands.PlaceOrder;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Domain.Errors;

namespace ModularMonolith.Modules.Orders.UnitTests;

public sealed class PlaceOrderCommandValidatorTests
{
    private const string ValidReference = "REF-000123";

    private static ValidationResult Validate(string reference, params OrderLine[] lines) =>
        new PlaceOrderCommandValidator().Validate(new PlaceOrderCommand(reference, lines));

    private static OrderLine Line(int quantity = 1) => new(Guid.CreateVersion7(), quantity);

    private static OrderLine[] Lines(int count) =>
        [.. Enumerable.Range(0, count).Select(_ => Line())];

    [Test]
    public async Task Accepts_a_well_formed_command()
    {
        var result = Validate(ValidReference, Line());

        await Assert.That(result.IsValid).IsTrue();
    }

    /// <summary>
    /// AC-03 names the message the caller receives, and `openapi.yaml` publishes it as the worked
    /// example for this case. FluentValidation's default — "'Lines' must not be empty." — is not
    /// that message, so without this the contract documents a string the service never sends.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Rejects_an_order_with_no_lines_in_the_words_the_contract_publishes()
    {
        var result = Validate(ValidReference);

        await Assert.That(result.IsValid).IsFalse();
        var failure = result.Errors.Single(error => error.PropertyName == "Lines");
        await Assert.That(failure.ErrorMessage).IsEqualTo("An order needs at least one order line.");
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Rejects_a_blank_reference(string reference)
    {
        var result = Validate(reference, Line());

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Errors.Select(error => error.PropertyName)).Contains("Reference");
    }

    [Test]
    [Arguments(0, false)]
    [Arguments(1, true)]
    [Arguments(64, true)]
    [Arguments(65, false)]
    public async Task Bounds_the_reference_length(int length, bool accepted)
    {
        var result = Validate(new string('x', length), Line());

        await Assert.That(result.IsValid).IsEqualTo(accepted);
    }

    [Test]
    [Arguments(0, false)]
    [Arguments(1, true)]
    [Arguments(10000, true)]
    [Arguments(10001, false)]
    public async Task Bounds_the_quantity_of_a_line(int quantity, bool accepted)
    {
        var result = Validate(ValidReference, Line(quantity));

        await Assert.That(result.IsValid).IsEqualTo(accepted);
        if (!accepted)
        {
            await Assert.That(result.Errors.Select(error => error.PropertyName)).Contains("Lines[0].Quantity");
        }
    }

    [Test]
    public async Task Rejects_a_negative_quantity()
    {
        var result = Validate(ValidReference, Line(-1));

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    [Arguments(0, false)]
    [Arguments(1, true)]
    [Arguments(100, true)]
    [Arguments(101, false)]
    public async Task Bounds_the_number_of_lines(int count, bool accepted)
    {
        var result = Validate(ValidReference, Lines(count));

        await Assert.That(result.IsValid).IsEqualTo(accepted);
        if (!accepted)
        {
            await Assert.That(result.Errors.Select(error => error.PropertyName)).Contains("Lines");
        }
    }

    /// <summary>
    /// AC-02b names the product, and `openapi.yaml` publishes the sentence that does it. The
    /// validator answers before the handler, so its message is the only one a caller ever reads —
    /// a wording of its own means the contract documents a string the service never sends. This is
    /// the AC-03 case over again, on its twin.
    /// </summary>
    /// <returns>The running test.</returns>
    [Test]
    public async Task Rejects_the_same_product_on_two_lines_in_the_words_the_contract_publishes()
    {
        var repeated = Guid.CreateVersion7();

        var result = Validate(ValidReference, new OrderLine(repeated, 1), new OrderLine(repeated, 2));

        await Assert.That(result.IsValid).IsFalse();
        var failure = result.Errors.Single(error => error.PropertyName == "Lines");

        // The literal the contract publishes, not the expression the validator calls — asserting
        // the latter is true by construction and would stay green while openapi.yaml drifted.
        await Assert.That(failure.ErrorMessage)
            .IsEqualTo($"The product {repeated} is named on more than one line.");
    }

    [Test]
    public async Task Names_a_product_repeated_on_three_lines()
    {
        var repeated = Guid.CreateVersion7();

        var result = Validate(
            ValidReference,
            new OrderLine(repeated, 1),
            Line(),
            new OrderLine(repeated, 2),
            new OrderLine(repeated, 3));

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Errors.Any(error => error.ErrorMessage.Contains(repeated.ToString()))).IsTrue();
    }

    [Test]
    public async Task Names_every_repeated_product()
    {
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();

        var result = Validate(
            ValidReference,
            new OrderLine(first, 1),
            new OrderLine(first, 1),
            new OrderLine(second, 1),
            new OrderLine(second, 1));

        var messages = string.Join(' ', result.Errors.Select(error => error.ErrorMessage));
        await Assert.That(messages).Contains(first.ToString());
        await Assert.That(messages).Contains(second.ToString());
    }

    [Test]
    public async Task Accepts_distinct_products_with_equal_quantities()
    {
        var result = Validate(ValidReference, Line(5), Line(5));

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Reports_every_failure_in_one_pass()
    {
        var repeated = Guid.CreateVersion7();

        var result = Validate(
            string.Empty,
            new OrderLine(repeated, 0),
            new OrderLine(repeated, 10001));

        var properties = result.Errors.Select(error => error.PropertyName).ToArray();
        await Assert.That(properties).Contains("Reference");
        await Assert.That(properties).Contains("Lines[0].Quantity");
        await Assert.That(properties).Contains("Lines[1].Quantity");
        await Assert.That(result.Errors.Any(error => error.ErrorMessage.Contains(repeated.ToString()))).IsTrue();
    }

    [Test]
    public async Task Reports_a_wrong_reference_and_a_missing_line_together()
    {
        var result = Validate(new string('x', 65));

        var properties = result.Errors.Select(error => error.PropertyName).ToArray();
        await Assert.That(properties).Contains("Reference");
        await Assert.That(properties).Contains("Lines");
    }
}

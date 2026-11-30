using System.Reflection;
using ErrorOr;
using ModularMonolith.Modules.Orders.Domain.Entities;

namespace ModularMonolith.Modules.Orders.UnitTests;

/// <summary>
/// The module's one error catalog. It is read by reflection so that a catalog that does not exist
/// yet fails these tests by assertion rather than by compilation.
/// </summary>
public sealed class OrderErrorsTests
{
    private static readonly Type? Catalog =
        typeof(Order).Assembly.GetType("ModularMonolith.Modules.Orders.Domain.Errors.OrderErrors");

    [Test]
    public async Task The_catalog_is_a_public_static_class_of_the_domain_layer()
    {
        await Assert.That(Catalog).IsNotNull();
        await Assert.That(Catalog!.IsPublic).IsTrue();
        await Assert.That(Catalog.IsAbstract && Catalog.IsSealed).IsTrue();
    }

    [Test]
    [Arguments("OrderNotFound", ErrorType.NotFound)]
    [Arguments("StateTransitionNotAllowed", ErrorType.Conflict)]
    [Arguments("ReferenceAlreadyUsed", ErrorType.Conflict)]
    [Arguments("OrderChangedConcurrently", ErrorType.Conflict)]
    [Arguments("DuplicateProduct", ErrorType.Validation)]
    [Arguments("NoLines", ErrorType.Validation)]
    [Arguments("QuantityNotPositive", ErrorType.Validation)]
    [Arguments("ReferenceRequired", ErrorType.Validation)]
    [Arguments("ReferenceTooLong", ErrorType.Validation)]
    [Arguments("FollowUpIncomplete", ErrorType.Failure)]
    [Arguments("TransitionFollowUpIncomplete", ErrorType.Failure)]
    public async Task Each_entry_is_coded_Orders_dot_its_name_and_typed_for_the_status_the_controller_maps(
        string name,
        ErrorType type)
    {
        await Assert.That(Catalog).IsNotNull();

        var error = Read(name);

        await Assert.That(error).IsNotNull();
        await Assert.That(error!.Value.Code).IsEqualTo($"Orders.{name}");
        await Assert.That(error.Value.Type).IsEqualTo(type);
        await Assert.That(string.IsNullOrWhiteSpace(error.Value.Description)).IsFalse();
    }

    [Test]
    public async Task The_catalog_holds_exactly_the_eleven_entries()
    {
        await Assert.That(Catalog).IsNotNull();

        var errors = Catalog!.GetMembers(BindingFlags.Public | BindingFlags.Static)
            .Where(member => member is PropertyInfo or FieldInfo)
            .Select(member => member.Name)
            .Order()
            .ToArray();

        await Assert.That(errors).IsEquivalentTo(
        [
            "DuplicateProduct",
            "FollowUpIncomplete",
            "NoLines",
            "OrderChangedConcurrently",
            "OrderNotFound",
            "QuantityNotPositive",
            "ReferenceAlreadyUsed",
            "ReferenceRequired",
            "ReferenceTooLong",
            "StateTransitionNotAllowed",
            "TransitionFollowUpIncomplete",
        ]);
    }

    private static Error? Read(string name)
    {
        var flags = BindingFlags.Public | BindingFlags.Static;
        var value = Catalog?.GetProperty(name, flags)?.GetValue(null) ?? Catalog?.GetField(name, flags)?.GetValue(null);
        return value is Error error ? error : null;
    }
}

using ErrorOr;
using MediatR;
using ModularMonolith.SharedKernel.Application.Behaviors;
using ModularMonolith.SharedKernel.Application.Configuration;
using ModularMonolith.SharedKernel.Application.Messaging;
using ModularMonolith.SharedKernel.Tests.Behaviors;
using NSubstitute;

namespace ModularMonolith.SharedKernel.Tests.Behaviors;

/// <summary>
/// The gate runs before validation, so a request for a feature that is off does not report the
/// shape of its input, and its handler never runs.
/// </summary>
public sealed class FeatureFlagBehaviorTests
{
    private static readonly Error Off = Error.Forbidden("Orders.Place.Disabled", "Placing is switched off.");

    [Test]
    public async Task A_request_whose_feature_is_off_returns_the_declared_error_and_never_reaches_the_handler()
    {
        var flags = Substitute.For<IFeatureFlags>();
        flags.IsEnabledAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(false));
        var behaviour = NewBehaviour(flags);
        var handlerRan = false;

        var response = await behaviour.Handle(
            new GatedRequest(),
            _ =>
            {
                handlerRan = true;
                return Task.FromResult<ErrorOr<Guid>>(Guid.CreateVersion7());
            },
            CancellationToken.None);

        await Assert.That(handlerRan).IsFalse();
        await Assert.That(response.IsError).IsTrue();
        await Assert.That(response.FirstError.Code).IsEqualTo(Off.Code);
    }

    [Test]
    public async Task A_request_whose_feature_is_on_reaches_the_handler()
    {
        var flags = Substitute.For<IFeatureFlags>();
        flags.IsEnabledAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        var behaviour = NewBehaviour(flags);
        var expected = Guid.CreateVersion7();

        var response = await behaviour.Handle(
            new GatedRequest(),
            _ => Task.FromResult<ErrorOr<Guid>>(expected),
            CancellationToken.None);

        await Assert.That(response.IsError).IsFalse();
        await Assert.That(response.Value).IsEqualTo(expected);
    }

    private static FeatureFlagBehavior<GatedRequest, ErrorOr<Guid>> NewBehaviour(IFeatureFlags flags) =>
        new(new RecordingLogger<FeatureFlagBehavior<GatedRequest, ErrorOr<Guid>>>(), flags);

    /// <summary>A request that runs only while its feature is on.</summary>
    public sealed record GatedRequest : IRequest<ErrorOr<Guid>>, IFeatureGatedRequest
    {
        /// <inheritdoc />
        public static Func<IFeatureFlags, CancellationToken, Task<Error?>> CheckFeatureEnabled { get; } =
            async (flags, token) =>
                await flags.IsEnabledAsync("Orders.Place", token).ConfigureAwait(false) ? null : Off;
    }
}

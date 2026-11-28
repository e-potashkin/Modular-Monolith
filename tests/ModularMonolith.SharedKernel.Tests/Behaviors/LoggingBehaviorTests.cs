using ErrorOr;
using MediatR;
using Microsoft.Extensions.Logging;
using ModularMonolith.SharedKernel.Application.Behaviors;

namespace ModularMonolith.SharedKernel.Tests.Behaviors;

/// <summary>
/// The behaviour logs error types and codes, never a description. A description can carry caller
/// input, and it would reach the logs and the problem response alike (security.md).
/// </summary>
public sealed class LoggingBehaviorTests
{
    private const string SensitiveDescription = "reference 4111-1111-1111-1111 belongs to ada@example.com";

    [Test]
    public async Task A_failure_is_logged_as_types_and_codes_and_carries_no_description()
    {
        var logger = new RecordingLogger<LoggingBehavior<TestRequest, ErrorOr<Guid>>>();
        var behaviour = new LoggingBehavior<TestRequest, ErrorOr<Guid>>(logger);
        var errors = new List<Error>
        {
            Error.Validation("Order.Reference", SensitiveDescription),
            Error.Conflict("Order.Duplicate", SensitiveDescription),
        };

        await behaviour.Handle(new TestRequest(), _ => Task.FromResult<ErrorOr<Guid>>(errors), CancellationToken.None);

        var failure = logger.Entries.Single(entry => entry.Level == LogLevel.Error);
        var summary = (string)failure.State["ErrorSummary"]!;

        await Assert.That(summary).IsEqualTo("Validation:Order.Reference, Conflict:Order.Duplicate");
        await Assert.That(summary).DoesNotContain(SensitiveDescription);
    }

    [Test]
    public async Task A_success_logs_no_failure()
    {
        var logger = new RecordingLogger<LoggingBehavior<TestRequest, ErrorOr<Guid>>>();
        var behaviour = new LoggingBehavior<TestRequest, ErrorOr<Guid>>(logger);

        await behaviour.Handle(
            new TestRequest(),
            _ => Task.FromResult<ErrorOr<Guid>>(Guid.CreateVersion7()),
            CancellationToken.None);

        await Assert.That(logger.Entries.Any(entry => entry.Level == LogLevel.Error)).IsFalse();
    }

    [Test]
    public async Task The_handlers_response_is_returned_unchanged()
    {
        var logger = new RecordingLogger<LoggingBehavior<TestRequest, ErrorOr<Guid>>>();
        var behaviour = new LoggingBehavior<TestRequest, ErrorOr<Guid>>(logger);
        var expected = Guid.CreateVersion7();

        var response = await behaviour.Handle(
            new TestRequest(),
            _ => Task.FromResult<ErrorOr<Guid>>(expected),
            CancellationToken.None);

        await Assert.That(response.Value).IsEqualTo(expected);
    }

    /// <summary>A request shape for the behaviour under test.</summary>
    public sealed record TestRequest : IRequest<ErrorOr<Guid>>;
}

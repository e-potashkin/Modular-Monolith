using System.Data.Common;
using ModularMonolith.SharedKernel.Application.Persistence;

namespace ModularMonolith.SharedKernel.Tests.Persistence;

/// <summary>Which refusals of the database count as a unique violation.</summary>
public sealed class DatabaseErrorsTests
{
    [Test]
    [Arguments("23505", true)]
    [Arguments("23503", false)]
    [Arguments(null, false)]
    public async Task Only_the_standard_code_for_a_taken_unique_value_is_a_unique_violation(string? sqlState, bool expected) =>
        await Assert.That(new RefusedByDatabaseException(sqlState).IsUniqueViolation).IsEqualTo(expected);

    private sealed class RefusedByDatabaseException(string? sqlState) : DbException("The database refused the change.")
    {
        public override string? SqlState => sqlState;
    }
}

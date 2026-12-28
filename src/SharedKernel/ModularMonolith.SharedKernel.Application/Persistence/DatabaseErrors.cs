using System.Data.Common;

namespace ModularMonolith.SharedKernel.Application.Persistence;

/// <summary>Says what a database refused, so a handler does not name a code of the database.</summary>
public static class DatabaseErrors
{
    // The SQL standard's code for a unique violation.
    private const string UniqueViolation = "23505";

    extension(DbException exception)
    {
        /// <summary>Whether a unique index or key refused the change.</summary>
        public bool IsUniqueViolation => exception.SqlState == UniqueViolation;
    }
}

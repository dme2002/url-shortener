using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace UrlShortener.Infrastructure.Persistence;

internal static class SqlErrors
{
    private const int UniqueConstraintViolation = 2627;
    private const int UniqueIndexViolation = 2601;

    public static bool IsUniqueViolation(this DbUpdateException ex) => ex.InnerException is SqlException
    {
        Number: UniqueConstraintViolation or UniqueIndexViolation
    };
}

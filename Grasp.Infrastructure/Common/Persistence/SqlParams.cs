using System.Data;
using Dapper;

namespace Grasp.Infrastructure.Common.Persistence;

internal static class SqlParams
{
    public static DynamicParameters WithText(this DynamicParameters parameters, string name, string? value)
    {
        parameters.Add(name, value, DbType.String);
        return parameters;
    }

    public static DynamicParameters WithGuid(this DynamicParameters parameters, string name, Guid? value)
    {
        parameters.Add(name, value, DbType.Guid);
        return parameters;
    }

    public static DynamicParameters WithDateTimeOffset(this DynamicParameters parameters, string name, DateTimeOffset? value)
    {
        parameters.Add(name, value, DbType.DateTimeOffset);
        return parameters;
    }

    public static DynamicParameters WithInt(this DynamicParameters parameters, string name, int? value)
    {
        parameters.Add(name, value, DbType.Int32);
        return parameters;
    }

    /// <summary>inet/jsonb в Npgsql требуют явного типа, поэтому пишем через text + ::inet / ::jsonb.</summary>
    public static DynamicParameters WithInet(this DynamicParameters parameters, string name, string? value)
        => parameters.WithText(name, value);

    public static string? Truncate(this string? value, int maxLength)
        => value is null || value.Length <= maxLength ? value : value[..maxLength];
}

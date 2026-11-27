using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.Domain.Modules.Auth.Users;

namespace Grasp.Infrastructure.Common.Persistence;

/// <summary>
/// PostgreSQL хранит enum-значения как text в snake_case. Один generic-хэндлер
/// убирает ручные преобразования при чтении, а запись идёт через EnumText.ToDbValue.
/// </summary>
internal sealed partial class EnumTextHandler<TEnum> : SqlMapper.TypeHandler<TEnum>
    where TEnum : struct, Enum
{
    public override TEnum Parse(object value)
    {
        var raw = value as string
            ?? throw new DataException($"Ожидалась строка для {typeof(TEnum).Name}, получено {value.GetType().Name}.");

        return EnumText.ToDbValue<TEnum>(raw);
    }

    public override void SetValue(IDbDataParameter parameter, TEnum value)
    {
        parameter.DbType = DbType.String;
        parameter.Value = EnumText.ToDbValue(value);
    }
}

internal static partial class EnumText
{
    public static string ToDbValue<TEnum>(this TEnum value) where TEnum : struct, Enum
        => ToDbValue(value.ToString());

    public static string ToDbValue(string enumName)
        => SnakeCaseRegex().Replace(enumName, "_$1").ToLowerInvariant();

    public static TEnum ToDbValue<TEnum>(string dbValue) where TEnum : struct, Enum
        => Enum.Parse<TEnum>(dbValue.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true);

    [GeneratedRegex("(?<!^)([A-Z])", RegexOptions.CultureInvariant)]
    private static partial Regex SnakeCaseRegex();
}

internal static class DapperTypeHandlers
{
    private static readonly object SyncRoot = new();
    private static bool _registered;

    public static void Register()
    {
        if (_registered)
        {
            return;
        }

        lock (SyncRoot)
        {
            if (_registered)
            {
                return;
            }

            SqlMapper.AddTypeHandler(new EnumTextHandler<UserStatus>());
            SqlMapper.AddTypeHandler(new EnumTextHandler<UserTokenPurpose>());
            SqlMapper.AddTypeHandler(new EnumTextHandler<AuditEventType>());
            _registered = true;
        }
    }
}

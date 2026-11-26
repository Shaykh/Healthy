using Healthy.Staff.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Staff.Api.Json;

/// <summary>Configuration JSON de l'API Staff.</summary>
public static class StaffJsonExtensions
{
    /// <summary>
    /// Accepte <c>staffType</c> en chaîne ou en entier en entrée (AN-07) ; la sérialisation en sortie reste un entier.
    /// </summary>
    public static IServiceCollection AddStaffJsonOptions(this IServiceCollection services) =>
        services.Configure<JsonOptions>(options =>
            options.JsonSerializerOptions.Converters.Add(new NumberOrStringEnumConverter<StaffType>()));
}

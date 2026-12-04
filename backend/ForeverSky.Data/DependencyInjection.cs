using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ForeverSky.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddData(this IServiceCollection services, string connectionString)
    {
        var normalized = ConnectionStrings.Normalize(connectionString);
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(normalized, npgsql => npgsql.EnableRetryOnFailure(3)));
        return services;
    }
}

using Housing.Data.Queries;
using Housing.Data.Repositories;
using Housing.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Housing.Data;

/// <summary>Registration for the SQL Server adapters and read models.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds all housing SQL Server ports with a scoped context.</summary>
    public static IServiceCollection AddHousingData(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<HousingContext>(options => options.UseSqlServer(connectionString));
        services.TryAddScoped<ApplicationsRepository>();
        services.TryAddScoped<AllocationRepository>();
        services.TryAddScoped<IApplicationsRepository>(provider => provider.GetRequiredService<ApplicationsRepository>());
        services.TryAddScoped<IAllocationRepository>(provider => provider.GetRequiredService<AllocationRepository>());
        services.TryAddScoped<IPaymentConfirmations>(provider => provider.GetRequiredService<AllocationRepository>());
        services.TryAddScoped<IStaysRepository, StaysRepository>();
        services.TryAddScoped<IHousingImports, HousingImports>();
        services.TryAddScoped<IHousingQueries, HousingQueries>();
        return services;
    }
}

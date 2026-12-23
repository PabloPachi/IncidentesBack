using EvidenceService.Application.Commands;
using EvidenceService.Application.Common.Interfaces;
using EvidenceService.Application.Queries;
using EvidenceService.Domain.Repositories;
using EvidenceService.Infrastructure.Persistence;
using EvidenceService.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using MongoDB.Driver.GridFS;
using Persistence;
namespace EvidenceService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration["MongoDb:ConnectionString"] ?? throw new InvalidOperationException("Falta MongoDb:ConnectionString.");
        var database = configuration["MongoDb:DatabaseName"] ?? throw new InvalidOperationException("Falta MongoDb:DatabaseName.");
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<IEvidenceRepository, EvidenceRepository>();
        services.AddScoped<IEvidenceCommand,EvidenceCommands>();
        services.AddScoped<IEvidenceQueries,EvidenceQueries>();
        services.AddScoped<EvidenceService.Application.Queries.IEvidenceReadStore, EvidenceReadStore>();
        services.AddSingleton<IMongoClient>(_ => new MongoClient(connection));
        services.AddSingleton<IGridFSBucket>(sp => new GridFSBucket(sp.GetRequiredService<IMongoClient>().GetDatabase(database),
            new GridFSBucketOptions { BucketName = "evidenceImages" }));
        services.AddSingleton<IImageStorage, MongoImageStorage>();
        services.AddScoped<SharedKernel.ITicketAccess, SqlTicketAccess>();
        return services;
    }
}

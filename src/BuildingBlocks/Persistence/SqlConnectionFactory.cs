using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
namespace Persistence;

public interface ISqlConnectionFactory
{
    IDbConnection CreateConnection();
}

// Singleton factory; each operation owns and disposes its own connection.
public sealed class SqlConnectionFactory(IConfiguration configuration) : ISqlConnectionFactory
{
    private readonly string connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:DefaultConnection.");
    public IDbConnection CreateConnection() => new SqlConnection(connectionString);
}

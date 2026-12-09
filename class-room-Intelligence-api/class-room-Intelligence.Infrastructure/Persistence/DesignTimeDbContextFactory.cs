#region REFERENCES
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Persistence
{
    /// <summary>
    /// Fabricar o contexto para o `dotnet ef` (migrations) SEM subir a API.
    ///
    /// Sem isto o `dotnet ef` tentaria executar o Program.cs inteiro (abrir
    /// conexao, bootstrap do admin...) so para obter o DbContext. A connection
    /// string aqui e so a de DESIGN TIME: usada para ler o modelo, nunca para
    /// criar tabelas. Em runtime a API usa a config real (Environment).
    /// </summary>
    public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ClassRoomDbContext>
    {
        public ClassRoomDbContext CreateDbContext(string[] args)
        {
            var config = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: true)
                .AddEnvironmentVariables()
                .Build();

            var connectionString = config.GetConnectionString("DefaultConnection")
                ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                // Placeholder apenas para o design time (o provider exige uma string).
                ?? "Server=(localdb)\\mssqllocaldb;Database=ClassRoomIntelligence_Design;Trusted_Connection=True;";

            var options = new DbContextOptionsBuilder<ClassRoomDbContext>()
                .UseSqlServer(connectionString)
                .Options;

            return new ClassRoomDbContext(options);
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CampusJob.Infrastructure.Persistence;

public class CampusJobDbContextFactory : IDesignTimeDbContextFactory<CampusJobDbContext>
{
    public CampusJobDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MyCnn")
            ?? "Server=localhost;Port=3306;Database=campusjob;Uid=root;Pwd=sa123;Charset=utf8mb4;";

        var optionsBuilder = new DbContextOptionsBuilder<CampusJobDbContext>();
        optionsBuilder.UseMySql(
            connectionString,
            new MySqlServerVersion(new Version(8, 0, 21)),
            mysqlOptions => mysqlOptions.UseNetTopologySuite()
        );

        return new CampusJobDbContext(optionsBuilder.Options);
    }
}

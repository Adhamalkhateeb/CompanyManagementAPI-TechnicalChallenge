using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CompanyManagementAPI.Data;

public class CompanyContextFactory : IDesignTimeDbContextFactory<CompanyContext>
{
    public CompanyContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var connection = builder.Configuration.GetConnectionString("CompanyDB");
        return new CompanyContext(
            new DbContextOptionsBuilder<CompanyContext>().UseSqlServer(connection).Options
        );
    }
}

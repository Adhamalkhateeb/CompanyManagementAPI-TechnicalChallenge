using CompanyManagementAPI.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddDbContext<CompanyContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("CompanyDB")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:CompanyDB.")
    )
);
var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();
app.Run();

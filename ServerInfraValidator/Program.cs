using Microsoft.EntityFrameworkCore;
using ServerInfraValidator.Data;
using System.Text.Json.Serialization;
using ServerInfraValidator.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});

// Rejestracja klasycznego Swaggera
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<SpofAnalysisService>();
builder.Services.AddScoped<RackValidationService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Włączenie interfejsu graficznego
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthorization();
app.MapControllers();

app.Run();
using FastEndpoints;
using FluentValidation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ATM.Api.Features.Accounts;
using ATM.Api.Infrastructure.Idempotency;
using ATM.Api.Infrastructure.ExceptionHandlers;
using ATM.Api.Infrastructure.Logging;
using ATM.Contracts.Dtos;

var builder = WebApplication.CreateBuilder(args);

// Create singleton SQLite connection (opened at startup, held for app lifetime)
var connectionString = "DataSource=:memory:";
var sqliteConnection = new SqliteConnection(connectionString);
sqliteConnection.Open();

// Add services
builder.Services
    .AddSingleton(sqliteConnection)
    .AddDbContext<AppDbContext>(options =>
        options.UseSqlite(sqliteConnection))
    .AddSingleton<IIdempotencyCache, InMemoryIdempotencyCache>()
    .AddCors(options => options.AddPolicy("AllowBlazor", policy =>
        policy.WithOrigins("http://localhost:5107", "https://localhost:5107", "https://localhost:5001", "https://localhost:5002")
            .AllowAnyMethod()
            .AllowAnyHeader()))
    .AddFastEndpoints(config =>
    {
        config.Assemblies = new[] { typeof(Program).Assembly };
    });

var app = builder.Build();

// Configure HTTP request pipeline
app.Use(async (context, next) =>
{
    Console.WriteLine($"[REQUEST] {context.Request.Method} {context.Request.Path}");
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

app.UseCors("AllowBlazor");

// Register middleware (order matters!)
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<IdempotencyResponseMiddleware>();

// Map FastEndpoints
app.MapFastEndpoints();

// Seed database on startup
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.EnsureCreated();
    await dbContext.SeedInitialDataAsync();
}

app.Run();


using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using StockSimulator.Data;
using StockSimulator.Domain;
using StockSimulator.Web.Services;
using StockSimulator.Web.Controllers;
using StockSimulator.Database;
using StockSimulator.Database.Repositories;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Debug configuration sources
Console.WriteLine("Configuration sources:");
foreach (var source in ((IConfigurationRoot)builder.Configuration).Providers)
{
    Console.WriteLine($"  - {source.GetType().Name}");
}

Console.WriteLine("Alpaca Key loaded? {0} (prefix: {1})",
    !string.IsNullOrWhiteSpace(builder.Configuration["Alpaca:KeyId"]),
    builder.Configuration["Alpaca:KeyId"] is { Length: > 4 } s ? s[..4] : "<none>");

// MVC + Swagger
builder.Services.AddControllers()
        .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter())); ;
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS for UI
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:5030", "https://localhost:7065")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// HttpClient factory (for Alpaca REST calls)
builder.Services.AddHttpClient();

// Database configuration
builder.Services.AddDbContext<TradingDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") 
                      ?? "Data Source=trading.db"));
builder.Services.AddScoped<ITradingRepository, TradingRepository>();

// Add a singleton factory for the PaperBroker to use
builder.Services.AddSingleton<Func<ITradingRepository>>(sp => 
    () => sp.CreateScope().ServiceProvider.GetRequiredService<ITradingRepository>());

// Broker settings: instant market fills via latest trade; DAY cancels ~20:00 UTC (~16:00 ET)
builder.Services.AddSingleton(new BrokerSettings
{
    MarketFillMode = MarketFillMode.LastQuote,
    RegularCloseUtc = new TimeSpan(20, 0, 0)
});

// Alpaca providers (read keys from user secrets or env vars)
builder.Services.AddSingleton<IPriceProvider>(sp =>
{
    var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient();
    var cfg = sp.GetRequiredService<IConfiguration>();
    var key = cfg["Alpaca:KeyId"] ?? throw new InvalidOperationException("Missing Alpaca:KeyId");
    var sec = cfg["Alpaca:SecretKey"] ?? throw new InvalidOperationException("Missing Alpaca:SecretKey");
    return new AlpacaBarProvider(http, key, sec);
});

builder.Services.AddSingleton<IQuoteProvider>(sp =>
{
    var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient();
    var cfg = sp.GetRequiredService<IConfiguration>();
    var key = cfg["Alpaca:KeyId"] ?? throw new InvalidOperationException("Missing Alpaca:KeyId");
    var sec = cfg["Alpaca:SecretKey"] ?? throw new InvalidOperationException("Missing Alpaca:SecretKey");
    return new AlpacaQuoteProvider(http, key, sec);
});

// Core services
builder.Services.AddSingleton<PaperBroker>();
builder.Services.AddHostedService<MarketDataPoller>(); // drives fills from 1-min bars

var app = builder.Build();

// Ensure database is created and migrated
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
    context.Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors();
app.MapControllers();

app.Run();


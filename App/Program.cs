using StockSimulator.Domain;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using StockSimulator.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add HttpClient for Alpaca API calls
builder.Services.AddHttpClient();

// Add configuration-based services
builder.Services.AddSingleton<BrokerSettings>();

// Add Alpaca providers with factory methods to inject dependencies
builder.Services.AddSingleton<IPriceProvider>(provider =>
{
    var httpClient = provider.GetRequiredService<HttpClient>();
    var config = builder.Configuration;
    return new AlpacaBarProvider(httpClient, 
        config["Alpaca:KeyId"] ?? "demo_key", 
        config["Alpaca:SecretKey"] ?? "demo_secret");
});

builder.Services.AddSingleton<IQuoteProvider>(provider =>
{
    var httpClient = provider.GetRequiredService<HttpClient>();
    var config = builder.Configuration;
    return new AlpacaQuoteProvider(httpClient, 
        config["Alpaca:KeyId"] ?? "demo_key", 
        config["Alpaca:SecretKey"] ?? "demo_secret");
});

builder.Services.AddSingleton<PaperBroker>();


var app = builder.Build();

// Warm up the data provider by making a request.
_ = app.Services.GetRequiredService<IPriceProvider>().GetIntradayAsync("SPY", "1Min");


// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();





app.Run();


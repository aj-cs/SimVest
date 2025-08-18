using StockSimulator.Domain;
using StockSimulator.Core;
using StockSimulator.Core.Interfaces;
using StockSimulator.Data;
using Microsoft.Extensions.DependencyInjection;
using Swashbuckle.AspNetCore.SwaggerGen;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IPriceProvider, AlpacaBarProvider>();
builder.Services.AddSingleton<IQuoteProvider, AlpacaQuoteProvider>();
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


using OrderWorker;
using OrderWorker.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<OrderStore>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
using Application;
using Application.Abstractions.Security;
using DotNetEnv;
using Infrastructure;
using Worker;
using Worker.Configuration;
using Worker.HostedServices;

// Loads the nearest .env (searching up from the working directory) into environment variables.
Env.TraversePath().Load();

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<ICurrentUser, SystemCurrentUser>();

builder.Services.Configure<WorkerOptions>(builder.Configuration.GetSection(WorkerOptions.SectionName));
builder.Services.AddHostedService<HeartbeatService>();

builder.Build().Run();

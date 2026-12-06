using API.Extensions;
using API.Middleware;
using Application;
using Application.Features.Identity;
using DotNetEnv;
using Infrastructure;

// Loads the nearest .env (searching up from the working directory) into environment variables.
Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// --- Layers ---
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.Configure<IdentityOptions>(builder.Configuration.GetSection(IdentityOptions.SectionName));

// --- Security ---
builder.Services.AddApiAuthentication();
builder.Services.AddApiAuthorization();
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddApiCors(builder.Configuration);

// --- Web ---
builder.Services.AddControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddApiHealthChecks();
builder.Services.AddApiSwagger();

var app = builder.Build();

app.UseApiPipeline();
app.MapApiHealthChecks();
app.MapControllers();

app.Run();

// Lets the API test project host the app in-memory (WebApplicationFactory<Program>).
public partial class Program;

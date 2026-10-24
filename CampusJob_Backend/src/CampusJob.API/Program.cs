using CampusJob.API.Configuration;
using CampusJob.API.Extensions;
using CampusJob.API.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SchemaFilter<JobSeekerCommandSchemaFilter>());

// Add Clean Architecture services (Application, Infrastructure, Auth, SignalR, CORS)
builder.Services.AddCampusJobServices(builder.Configuration);

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

app.UseHttpsRedirection();

app.UseCors(CorsConfiguration.PolicyName);

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapCustomSignalRHubs();

app.Run();

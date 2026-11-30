using C7N.Api.Repositories;
using C7N.Engine.Registry;
using C7N.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.AllowOutOfOrderMetadataProperties = true;
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader();
    });
});
builder.Services.AddSingleton<IWorkflowRepository, InMemoryWorkflowRepository>();
builder.Services.AddSingleton<IWorkflowExecutionSnapshotRepository, InMemoryWorkflowExecutionSnapshotRepository>();
builder.Services.AddSingleton<InMemoryWorkflowExecutionRepository>();
builder.Services.AddSingleton<NodeRegistry, NodeRegistry>();

var app = builder.Build();
app.UseCors();
if (app.Environment.IsDevelopment())
    app.MapOpenApi();
else
    app.UseHttpsRedirection();

app.MapWorkflowEndpoints();
app.MapNodeEndpoints();
app.MapExecutionsEndpoints();

app.Run();
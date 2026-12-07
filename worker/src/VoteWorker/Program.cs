using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using StackExchange.Redis;
using VoteWorker;

WorkerOptions options;
try
{
    options = WorkerOptions.FromEnvironment();
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine($"{{\"level\":\"Critical\",\"service\":\"worker\",\"message\":\"Invalid configuration: {ex.Message}\"}}");
    return 1;
}

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o =>
{
    o.IncludeScopes = false;
    o.UseUtcTimestamp = true;
    o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
});
builder.Logging.SetMinimumLevel(options.LogLevel);

// `docker stop` must finish in under 3 s. This is safe: a message is only removed from Redis after
// it is stored, so a vote cut off mid-way stays in the processing list and is recovered on restart.
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(2));

builder.Services.AddSingleton(options);

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var redis = new ConfigurationOptions
    {
        EndPoints = { { options.RedisHost, options.RedisPort } },
        Password = options.RedisPassword,
        DefaultDatabase = options.RedisDb,
        AbortOnConnectFail = false, // start even if Redis is down; operations are retried
        ConnectRetry = 5,
        ConnectTimeout = 5000,
        SyncTimeout = 5000,
        AsyncTimeout = 5000,
    };
    return ConnectionMultiplexer.Connect(redis);
});

builder.Services.AddSingleton(_ => PostgresVoteStore.CreateDataSource(options)); // pooled
builder.Services.AddSingleton<IVoteQueue, RedisVoteQueue>();
builder.Services.AddSingleton<IVoteStore>(sp => new PostgresVoteStore(sp.GetRequiredService<NpgsqlDataSource>()));
builder.Services.AddSingleton(sp => new HeartbeatFile(
    sp.GetRequiredService<WorkerOptions>().HealthFile,
    sp.GetRequiredService<ILogger<HeartbeatFile>>()));
builder.Services.AddSingleton(sp => new VoteProcessor(
    sp.GetRequiredService<IVoteQueue>(),
    sp.GetRequiredService<IVoteStore>(),
    sp.GetRequiredService<WorkerOptions>(),
    sp.GetRequiredService<ILogger<VoteProcessor>>(),
    onHeartbeat: sp.GetRequiredService<HeartbeatFile>().Beat));
builder.Services.AddHostedService<VoteWorkerService>();

await builder.Build().RunAsync();
return 0;

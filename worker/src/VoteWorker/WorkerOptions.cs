using Microsoft.Extensions.Logging;

namespace VoteWorker;

/// <summary>All settings come from environment variables. See docs/configuration.md.</summary>
public sealed class WorkerOptions
{
    public string RedisHost { get; init; } = "localhost";
    public int RedisPort { get; init; } = 6379;
    public string? RedisPassword { get; init; }
    public int RedisDb { get; init; }
    public string QueueName { get; init; } = "votes";
    public string ProcessingQueueName => $"{QueueName}:processing";
    public string DeadLetterQueueName => $"{QueueName}:dead";

    public string PostgresHost { get; init; } = "localhost";
    public int PostgresPort { get; init; } = 5432;
    public string PostgresDb { get; init; } = "votes";
    public string PostgresUser { get; init; } = "postgres";
    public string PostgresPassword { get; init; } = "";
    public int PostgresPoolMax { get; init; } = 5;
    public bool PostgresSsl { get; init; }

    /// <summary>How long to sleep when the queue is empty.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(250);
    public TimeSpan RetryInitialDelay { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan RetryMaxDelay { get; init; } = TimeSpan.FromSeconds(30);

    public LogLevel LogLevel { get; init; } = LogLevel.Information;

    /// <summary>File touched on every successful loop; the container HEALTHCHECK reads its age.</summary>
    public string HealthFile { get; init; } = Path.Combine(Path.GetTempPath(), "worker-healthy");

    public static WorkerOptions FromEnvironment() =>
        FromEnvironment(name => Environment.GetEnvironmentVariable(name));

    public static WorkerOptions FromEnvironment(Func<string, string?> get)
    {
        string Str(string name, string fallback) =>
            string.IsNullOrWhiteSpace(get(name)) ? fallback : get(name)!;

        int Int(string name, int fallback)
        {
            var raw = get(name);
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            if (!int.TryParse(raw, out var value))
                throw new InvalidOperationException($"Environment variable {name} must be an integer, got '{raw}'");
            return value;
        }

        // Secrets: read from the file named by <NAME>_FILE (Docker secrets), else from <NAME>.
        string? Secret(string name)
        {
            var path = get(name + "_FILE");
            if (string.IsNullOrWhiteSpace(path)) return get(name);
            try { return File.ReadAllText(path).Trim(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException($"Cannot read {name}_FILE '{path}': {ex.Message}");
            }
        }

        var password = Secret("POSTGRES_PASSWORD");
        var redisPassword = Secret("REDIS_PASSWORD");
        if (string.IsNullOrEmpty(password))
            throw new InvalidOperationException("POSTGRES_PASSWORD is required");

        return new WorkerOptions
        {
            RedisHost = Str("REDIS_HOST", "localhost"),
            RedisPort = Int("REDIS_PORT", 6379),
            RedisPassword = string.IsNullOrEmpty(redisPassword) ? null : redisPassword,
            RedisDb = Int("REDIS_DB", 0),
            QueueName = Str("REDIS_QUEUE_NAME", "votes"),
            PostgresHost = Str("POSTGRES_HOST", "localhost"),
            PostgresPort = Int("POSTGRES_PORT", 5432),
            PostgresDb = Str("POSTGRES_DB", "votes"),
            PostgresUser = Str("POSTGRES_USER", "postgres"),
            PostgresPassword = password,
            PostgresPoolMax = Int("POSTGRES_POOL_MAX", 5),
            PostgresSsl = string.Equals(get("POSTGRES_SSL"), "true", StringComparison.OrdinalIgnoreCase),
            PollInterval = TimeSpan.FromMilliseconds(Int("WORKER_POLL_INTERVAL_MS", 250)),
            RetryInitialDelay = TimeSpan.FromMilliseconds(Int("WORKER_RETRY_INITIAL_DELAY_MS", 1000)),
            RetryMaxDelay = TimeSpan.FromMilliseconds(Int("WORKER_RETRY_MAX_DELAY_MS", 30000)),
            LogLevel = ParseLogLevel(get("LOG_LEVEL")),
            HealthFile = Str("WORKER_HEALTH_FILE", Path.Combine(Path.GetTempPath(), "worker-healthy")),
        };
    }

    public static LogLevel ParseLogLevel(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "trace" => LogLevel.Trace,
        "debug" => LogLevel.Debug,
        "warn" or "warning" => LogLevel.Warning,
        "error" => LogLevel.Error,
        "critical" => LogLevel.Critical,
        _ => LogLevel.Information,
    };
}

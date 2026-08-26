namespace Common.Caching.Redis;

public sealed class RedisOptions
{
    public TimeSpan DefaultExpiration { get; set; } = TimeSpan.FromMinutes(5);

    public string Password { get; set; } = string.Empty;

    public bool AllowAdmin { get; set; } = true;

    public bool Ssl { get; set; }

    public int KeepAlive { get; set; } = 180;

    public bool AbortOnConnectFail { get; set; }

    public int ConnectTimeout { get; set; } = 5000;

    public int ConnectRetry { get; set; } = 60;

    public int PoolSize { get; set; } = 5;

    public int SyncTimeout { get; set; } = 5000;

    public int AsyncTimeout { get; set; } = 5000;

    public int Database { get; set; }

    public string? InstanceName { get; set; }

    public IList<RedisHost> Hosts { get; set; } = new List<RedisHost>();
}

public sealed class RedisHost
{
    public string Host { get; set; } = "localhost";

    public string Port { get; set; } = "6379";
}

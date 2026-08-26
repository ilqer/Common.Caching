using Common.Caching.Redis;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Common.Caching.UnitTests;

public class RedisOptionsTests
{
    private static Dictionary<string, string?> CompanySettings() => new()
    {
        ["RedisOptions:Password"] = "",
        ["RedisOptions:AllowAdmin"] = "true",
        ["RedisOptions:Ssl"] = "false",
        ["RedisOptions:KeepAlive"] = "180",
        ["RedisOptions:AbortOnConnectFail"] = "false",
        ["RedisOptions:ConnectTimeout"] = "5000",
        ["RedisOptions:ConnectRetry"] = "60",
        ["RedisOptions:PoolSize"] = "5",
        ["RedisOptions:SyncTimeout"] = "5000",
        ["RedisOptions:AsyncTimeout"] = "5000",
        ["RedisOptions:Database"] = "0",
        ["RedisOptions:Hosts:0:Host"] = "10.34.1.131",
        ["RedisOptions:Hosts:0:Port"] = "6379"
    };

    private static ConfigurationOptions Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();

        services.AddCommonRedisCaching(configuration.GetSection("RedisOptions"));

        return services.BuildServiceProvider()
            .GetRequiredService<IOptions<RedisCacheOptions>>()
            .Value
            .ConfigurationOptions!;
    }

    [Fact]
    public void AddCommonRedisCaching_WhenBoundFromCompanyConfiguration_MapsEveryValue()
    {
        var configuration = Build(CompanySettings());

        Assert.True(configuration.AllowAdmin);
        Assert.False(configuration.Ssl);
        Assert.Equal(180, configuration.KeepAlive);
        Assert.False(configuration.AbortOnConnectFail);
        Assert.Equal(5000, configuration.ConnectTimeout);
        Assert.Equal(60, configuration.ConnectRetry);
        Assert.Equal(5000, configuration.SyncTimeout);
        Assert.Equal(5000, configuration.AsyncTimeout);
        Assert.Equal(0, configuration.DefaultDatabase);
        Assert.Equal("10.34.1.131:6379", configuration.EndPoints.Single().ToString());
    }

    [Fact]
    public void AddCommonRedisCaching_WhenPasswordIsBlank_LeavesPasswordUnset()
    {
        var configuration = Build(CompanySettings());

        Assert.Null(configuration.Password);
    }

    [Fact]
    public void AddCommonRedisCaching_WhenPasswordIsProvided_SetsPassword()
    {
        var settings = CompanySettings();
        settings["RedisOptions:Password"] = "s3cret";

        Assert.Equal("s3cret", Build(settings).Password);
    }

    [Fact]
    public void AddCommonRedisCaching_WhenSectionIsMissing_DefaultsToLocalhost()
    {
        var configuration = Build(new Dictionary<string, string?>());

        Assert.Equal("Unspecified/localhost:6379", configuration.EndPoints.Single().ToString());
    }

    [Fact]
    public void AddCommonRedisCaching_WhenHostsAreConfigured_ReplacesLocalhostDefault()
    {
        var configuration = Build(CompanySettings());

        Assert.Single(configuration.EndPoints);
        Assert.DoesNotContain(configuration.EndPoints, endpoint => endpoint.ToString()!.Contains("localhost"));
    }

    [Fact]
    public void AddCommonRedisCaching_WhenMultipleHostsConfigured_RegistersEveryEndpoint()
    {
        var settings = CompanySettings();
        settings["RedisOptions:Hosts:1:Host"] = "10.34.1.132";
        settings["RedisOptions:Hosts:1:Port"] = "6380";

        var configuration = Build(settings);

        Assert.Equal(2, configuration.EndPoints.Count);
        Assert.Equal("10.34.1.132:6380", configuration.EndPoints[1].ToString());
    }

    [Fact]
    public void AddCommonRedisCaching_WhenNoConfigurationProvided_DefaultsToLocalhost()
    {
        var services = new ServiceCollection();

        services.AddCommonRedisCaching();

        var configuration = services.BuildServiceProvider()
            .GetRequiredService<IOptions<RedisCacheOptions>>()
            .Value
            .ConfigurationOptions!;

        Assert.Equal("Unspecified/localhost:6379", configuration.EndPoints.Single().ToString());
        Assert.Null(configuration.Password);
    }

    [Theory]
    [InlineData("not-a-number")]
    [InlineData("0")]
    [InlineData("70000")]
    public void AddCommonRedisCaching_WhenPortIsInvalid_ThrowsArgumentOutOfRangeException(string port)
    {
        var settings = CompanySettings();
        settings["RedisOptions:Hosts:0:Port"] = port;

        Assert.Throws<ArgumentOutOfRangeException>(() => Build(settings));
    }

    [Fact]
    public void AddCommonRedisCaching_WhenHostIsBlank_ThrowsArgumentException()
    {
        var settings = CompanySettings();
        settings["RedisOptions:Hosts:0:Host"] = " ";

        Assert.Throws<ArgumentException>(() => Build(settings));
    }

    [Fact]
    public void AddCommonRedisCaching_WhenDefaultExpirationIsNotPositive_ThrowsArgumentOutOfRangeException()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => services.AddCommonRedisCaching(options => options.DefaultExpiration = TimeSpan.Zero));
    }

    [Fact]
    public void AddCommonRedisCaching_WhenConfigureOverridesConfiguration_ConfigureWins()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(CompanySettings()).Build();
        var services = new ServiceCollection();

        services.AddCommonRedisCaching(
            configuration.GetSection("RedisOptions"),
            options => options.InstanceName = "sampleapi:");

        var redisOptions = services.BuildServiceProvider().GetRequiredService<IOptions<RedisCacheOptions>>().Value;

        Assert.Equal("sampleapi:", redisOptions.InstanceName);
    }
}

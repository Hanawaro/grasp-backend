namespace Grasp.Api.Options;

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public bool Enabled { get; set; } = true;

    public int AuthPermitLimit { get; set; } = 20;

    public TimeSpan AuthWindow { get; set; } = TimeSpan.FromMinutes(1);

    public int ApiPermitLimit { get; set; } = 300;

    public TimeSpan ApiWindow { get; set; } = TimeSpan.FromMinutes(1);
}

public sealed class HttpOptions
{
    public const string SectionName = "Http";

    public bool UseHttpsRedirection { get; set; }

    public bool UseHsts { get; set; } = true;

    public bool TrustForwardedHeaders { get; set; }

    public string[] AllowedOrigins { get; set; } = [];
}

public sealed class SwaggerOptions
{
    public const string SectionName = "Swagger";

    public bool Enabled { get; set; } = true;
}

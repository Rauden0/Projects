using System.Text;

namespace BookHub;

public static class RequiredSettings
{
    private const int MinJwtKeyBytes = 32;

    /// <summary>Stops the startup with a readable message when a secret is not configured.</summary>
    public static void EnsureRequiredSettings(this IConfiguration configuration, IHostEnvironment env)
    {
        var problems = new List<string>();

        if (string.IsNullOrWhiteSpace(configuration["Auth:Token"]))
            problems.Add("Auth:Token is not set");

        if (Encoding.UTF8.GetByteCount(configuration["Jwt:Key"] ?? "") < MinJwtKeyBytes)
            problems.Add($"Jwt:Key is not set or is shorter than {MinJwtKeyBytes} bytes");

        // Development uses a local SQLite file, see DatabaseConfigExtensions.
        if (!env.IsDevelopment() && string.IsNullOrWhiteSpace(configuration.GetConnectionString("BookHubConnection")))
            problems.Add("ConnectionStrings:BookHubConnection is not set");

        if (problems.Count > 0)
            throw new InvalidOperationException(
                $"Missing configuration: {string.Join("; ", problems)}. " +
                "Set it with 'dotnet user-secrets' in Development or with environment variables " +
                "such as BOOKHUB_Auth__Token. See BookHub/README.md.");
    }
}

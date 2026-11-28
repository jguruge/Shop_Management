namespace ShopManagement.Api.Migrations;

// SQL scripts shipped in Data/Seed and run by data migrations
internal static class SeedSql
{
    public static string Read(string fileName)
    {
        using var stream = typeof(SeedSql).Assembly.GetManifestResourceStream($"Seed.{fileName}")
                           ?? throw new InvalidOperationException($"Seed script {fileName} is missing from the build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

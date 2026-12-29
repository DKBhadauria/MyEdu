using Microsoft.Data.Sqlite;

namespace MedicalAI.MCP.Services;

public class AnalyticsService
{
    private readonly string _connectionString =
        "Data Source=../MedicalAI.Backend/MedicalAI.SqLiteDB.db";

    public async Task<List<int>> GetScoresAsync()
    {
        var scores = new List<int>();

        using var connection = new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        var command = connection.CreateCommand();

        command.CommandText =
            """
            SELECT Score
            FROM TrainingAnalytics
            ORDER BY CreatedAt
            """;

        using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            scores.Add(reader.GetInt32(0));
        }

        return scores;
    }

    public async Task<List<string>> GetWeaknessesAsync()
    {
        var weaknesses = new List<string>();

        using var connection = new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        var command = connection.CreateCommand();

        command.CommandText =
            """
            SELECT Weakness
            FROM TrainingAnalytics
            """;

        using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            weaknesses.Add(reader.GetString(0));
        }

        return weaknesses;
    }

    public async Task<Dictionary<string, double>>
    GetSpecialtyPerformanceAsync()
    {
        var result = new Dictionary<string, double>();

        using var connection = new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        var command = connection.CreateCommand();

        command.CommandText =
            """
            SELECT Specialty, AVG(Score)
            FROM TrainingAnalytics
            GROUP BY Specialty
            """;

        using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            result.Add(
                reader.GetString(0),
                reader.GetDouble(1));
        }

        return result;
    }

    public async Task<List<string>>
    SearchSimilarWeaknessesAsync(string specialty)
    {
        var results = new List<string>();

        using var connection = new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        var command = connection.CreateCommand();

        command.CommandText =
            """
            SELECT Weakness
            FROM TrainingAnalytics
            WHERE Specialty LIKE $specialty
            ORDER BY CreatedAt DESC
            LIMIT 5
            """;

        command.Parameters.AddWithValue(
            "$specialty",
            $"%{specialty}%");

        using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            results.Add(reader.GetString(0));
        }

        return results;
    }
}
using System.Text.Json;
using Housing.Data.Entities;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Functional;

namespace Housing.Data.Repositories;

internal static class Storage
{
    internal static string Write<T>(T value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    internal static T Read<T>(string json) where T : class =>
        JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web) ?? throw Invalid(typeof(T).Name);

    internal static T Value<T, TError>(Result<T, TError> parsed) =>
        parsed.GetValueOrThrow(_ => Invalid(typeof(T).Name));

    internal static InvalidDataException Invalid(string field) => new($"Invalid persisted housing field: {field}.");

    internal static QualifiedCandidate ReadCandidate(QualifiedCandidateEntity row) => new(
        row.ApplicationId, row.RoundId, Value(StudentId.Create(row.StudentId)), Value(HousingScore.Create(row.Score)),
        row.SubmittedAt, Value(DormitoryPreferences.Create(Read<IReadOnlyList<string>>(row.PreferencesJson))));

    internal static HousingRight ReadRight(HousingRightEntity row) => new(row.Id, row.RoundId,
        Value(StudentId.Create(row.StudentId)), Value(DormitoryPoolId.Parse(row.PoolCode)),
        Value(HousingPeriod.Create(row.StartsOn, row.EndsBefore)));
}

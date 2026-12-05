using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using Housing.Domain.States;
using Housing.Domain.ValueObjects;
using Housing.Functional;

namespace Housing.Api.Configuration;

internal sealed class HousingOptions
{
    public const string SectionName = "Housing";

    public DateTimeOffset AdmissionsOpenAt { get; set; }
    public DateTimeOffset AdmissionsCloseAt { get; set; }

    [Required]
    public ScoringOptions Scoring { get; set; } = new();

    [MinLength(1)]
    public List<BedOptions> Beds { get; set; } = [];

    public bool IsValid() =>
        AdmissionsCloseAt > AdmissionsOpenAt && !string.IsNullOrWhiteSpace(Scoring.Version)
        && Scoring.DistanceCapKm > 0 && Scoring.IncomeCap > 0
        && new[] { Scoring.DistancePoints, Scoring.GradePoints, Scoring.IncomePoints, Scoring.SpecialPoints }
            .All(points => points is >= 0 and <= HousingScore.Maximum)
        && Scoring.DistancePoints + Scoring.GradePoints + Scoring.IncomePoints + Scoring.SpecialPoints <= HousingScore.Maximum
        && Beds.All(bed => BedId.Parse(bed.Code) is Result<BedId, BedIdError>.Ok
                && DormitoryPoolId.Parse(bed.Pool) is Result<DormitoryPoolId, DormitoryPoolIdError>.Ok
                && bed.Room.Trim() is { Length: > 0 and <= 32 }
                && bed.Room.Trim().All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
        && Beds.Select(bed => bed.Code.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == Beds.Count;

    public HousingInventory Inventory() => new(Beds.Select(bed => new DormitoryBed(
        BedId.Parse(bed.Code).GetValueOrThrow(_ => new InvalidOperationException("Invalid configured bed code.")),
        bed.Room.Trim().ToUpperInvariant(),
        DormitoryPoolId.Parse(bed.Pool).GetValueOrThrow(_ => new InvalidOperationException("Invalid configured pool."))))
        .ToImmutableArray());

    public AdmissionRules Rules(HousingInventory inventory) => new(AdmissionsOpenAt, AdmissionsCloseAt,
        inventory.Beds.Select(bed => bed.Pool).ToImmutableHashSet(),
        new(Scoring.Version, Scoring.DistanceCapKm, Scoring.IncomeCap, Scoring.DistancePoints,
            Scoring.GradePoints, Scoring.IncomePoints, Scoring.SpecialPoints));
}

internal sealed class ScoringOptions
{
    public string Version { get; set; } = "";
    public decimal DistanceCapKm { get; set; }
    public decimal IncomeCap { get; set; }
    public decimal DistancePoints { get; set; }
    public decimal GradePoints { get; set; }
    public decimal IncomePoints { get; set; }
    public decimal SpecialPoints { get; set; }
}

internal sealed class BedOptions
{
    public string Code { get; set; } = "";
    public string Room { get; set; } = "";
    public string Pool { get; set; } = "";
}

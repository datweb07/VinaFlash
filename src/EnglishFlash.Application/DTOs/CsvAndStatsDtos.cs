namespace EnglishFlash.Application.DTOs;

public record CsvImportResultDto(
    int ImportedCount,
    int SkippedCount,
    IReadOnlyList<string> Errors);

public record StatsOverviewDto(
    StudyStatsDto Summary,
    IReadOnlyList<DailyActivityDto> DailyActivity);

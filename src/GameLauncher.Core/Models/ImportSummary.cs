namespace GameLauncher.Core.Models;

public sealed record ImportSummary
{
    public string SourcePath { get; init; } = string.Empty;

    public int TotalCount { get; set; }

    public int CreatedCount { get; set; }

    public int UpdatedCount { get; set; }

    public int SkippedCount { get; set; }

    public int ErrorCount { get; set; }

    public int SteamMatchedCount { get; set; }

    public int ExeCandidateCount { get; set; }

    public int AutoSelectedExeCount { get; set; }

    public string Status => ErrorCount == 0 ? "success" : "partial";

    public string ToLogMessage()
    {
        return
            $"Import summary: source='{SourcePath}', total={TotalCount}, created={CreatedCount}, updated={UpdatedCount}, " +
            $"skipped={SkippedCount}, errors={ErrorCount}, steamMatched={SteamMatchedCount}, " +
            $"exeCandidates={ExeCandidateCount}, autoSelectedExe={AutoSelectedExeCount}.";
    }
}


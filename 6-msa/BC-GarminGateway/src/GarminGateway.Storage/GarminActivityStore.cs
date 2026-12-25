namespace GarminGateway.Storage;

using GarminGateway.Application.Garmin;
using Microsoft.EntityFrameworkCore;

/// <summary>BE-178: INSERT reference data с идемпотентностью по владельцу и activityId.</summary>
public sealed class GarminActivityStore(ReadDbContext db) : IGarminActivityStore
{
    public async Task<int> AppendAsync(Guid jobId, Guid clientId, IReadOnlyCollection<GarminActivityDto> activities, CancellationToken ct = default)
    {
        var inserted = 0;
        foreach (var activity in activities)
        {
            inserted += await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO garmin_activity
                    ("Id", "JobId", "ClientId", "ActivityId", "Name", "Type", "StartTimeLocal", "DurationSeconds", "IsFavorite")
                VALUES
                    ({Guid.NewGuid()}, {jobId}, {clientId}, {activity.ActivityId}, {activity.Name}, {activity.Type},
                     {activity.StartTimeLocal}, {activity.DurationSeconds}, {activity.IsFavorite})
                ON CONFLICT ("ClientId", "ActivityId") DO NOTHING
                """, ct);
        }
        return inserted;
    }
}

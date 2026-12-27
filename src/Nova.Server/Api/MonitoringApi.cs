using Nova.Server.Services;

namespace Nova.Server.Api;

public sealed record MonitoringItemsRequest(IReadOnlyList<MonitoringItem>? Items);

/// <summary>The Monitoring tab: what's been added to it, and how things went since NOVA started.</summary>
public static class MonitoringApi
{
    public static void MapMonitoring(this RouteGroupBuilder api)
    {
        // "after" is the cursor of the page's last answer: only what's new since then comes back.
        api.MapGet("/monitoring/history", (string? after, MonitoringHistory history) => history.Get(after));
        // The items themselves, and the driver values among them, come with the status every second.
        api.MapPost("/monitoring/items", (MonitoringItemsRequest request, MonitoringItems items) =>
        {
            try
            {
                items.Set(request.Items ?? []);
                return Results.NoContent();
            }
            catch (ArgumentException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
            }
        });
    }
}

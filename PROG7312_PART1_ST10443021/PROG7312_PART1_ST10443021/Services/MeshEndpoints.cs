namespace PROG7312_PART1_ST10443021.Services;

/// <summary>Part 3 API: validation is kept at the HTTP boundary; algorithms remain testable.</summary>
public static class MeshEndpoints
{
    public static void MapMeshEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/mesh").WithTags("Network topology and mesh routing");
        group.MapGet("/", (MeshService mesh, string? source, string? gateway) =>
        {
            try { return Results.Ok(mesh.Snapshot(source, gateway)); }
            catch (KeyNotFoundException e) { return Results.NotFound(e.Message); }
        });
        group.MapPost("/seed", (MeshSeedRequest req, MeshService mesh) =>
        {
            try { return Results.Ok(mesh.Seed(req)); }
            catch (ArgumentException e) { return Results.BadRequest(e.Message); }
        });
        group.MapPost("/nodes/{id}/status", (string id, MeshStatusRequest req, MeshService mesh) =>
        {
            try { mesh.SetOnline(id, req.Online); return Results.Ok(new { id, req.Online }); }
            catch (KeyNotFoundException e) { return Results.NotFound(e.Message); }
        });
        group.MapPut("/links", (MeshLinkRequest req, MeshService mesh) =>
        {
            try { mesh.SetLink(req); return Results.Ok(req); }
            catch (KeyNotFoundException e) { return Results.NotFound(e.Message); }
            catch (ArgumentException e) { return Results.BadRequest(e.Message); }
        });
        group.MapDelete("/links", (string from, string to, MeshService mesh) =>
            mesh.RemoveLink(from,to) ? Results.Ok(new { Removed=true }) : Results.NotFound("Link not found."));
        group.MapGet("/history", (string mac, DateTimeOffset from, DateTimeOffset to,
            TelemetryHistoryService history, int take = 100, string? metric = null,
            long? afterTicks = null, long? afterSequence = null) =>
        {
            if (string.IsNullOrWhiteSpace(mac) || from > to || take < 1 || take > 1000 || afterTicks.HasValue != afterSequence.HasValue)
                return Results.BadRequest("Supply a MAC, from <= to, take in 1-1000, and both cursor fields or neither.");
            return Results.Ok(history.Query(mac,from,to,take,metric,afterTicks,afterSequence));
        });
    }
}

// Example: check the client against a live API. It lists the team's devices, creates a scope that a
// retry can't duplicate, and pages through a list, then deletes the scopes it created.

using Qualithm.Platform;
using Qualithm.Platform.Api;
using Qualithm.Platform.Model;

try
{
    using var platform = new PlatformClient();
    await SmokeAsync(platform);
    Console.WriteLine("ok");
}
catch (PlatformException e)
{
    Console.WriteLine($"error: {e.Message} ({e.Code})");
    return 1;
}
catch (InvalidOperationException e)
{
    Console.WriteLine($"error: {e.Message}");
    return 1;
}

return 0;

static async Task SmokeAsync(PlatformClient platform)
{
    var scopes = platform.Api<ScopesApi>();

    // An API token belongs to one team, so its team list has exactly that team.
    var teams = await platform.Api<TeamsApi>().ListTeamsAsync();
    Expect(teams.Data.Items.Count > 0, "the token has no team");
    var teamId = teams.Data.Items[0].Id;

    var devices = await platform.Api<DevicesApi>().ListDevicesAsync(teamId, limit: 20);
    Console.WriteLine($"listed {devices.Data.Items.Count} devices");

    var created = new List<string>();
    async Task<string> CreateAsync(CreateScopeRequest request, string key)
    {
        var scope = await scopes.CreateScopeAsync(teamId, request, idempotencyKey: key);
        if (!created.Contains(scope.Data.Id))
        {
            created.Add(scope.Data.Id);
        }

        return scope.Data.Id;
    }

    try
    {
        // The same key and body return the first response, so a retry never creates a second scope.
        var request = new CreateScopeRequest($"Smoke {NewKey()[..8]}", ZoneId.SgSinA);
        var key = NewKey();
        var parentId = await CreateAsync(request, key);
        var retried = await CreateAsync(request, key);
        Expect(retried == parentId, "a retry with the same key created a second scope");
        Console.WriteLine("created one scope from two requests with the same key");

        var children = new[]
        {
            await CreateAsync(new CreateScopeRequest("First", parentId: parentId), NewKey()),
            await CreateAsync(new CreateScopeRequest("Second", parentId: parentId), NewKey()),
        };
        var listed = new List<string>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var page = await scopes.ListScopesAsync(
                teamId, parentId: parentId, limit: 1, cursor: cursor);
            listed.AddRange(page.Data.Items.Select(scope => scope.Id));
            cursor = page.Data.NextCursor;
            pages++;
        }
        while (cursor is not null && pages < 5);
        Expect(
            pages == 2 && listed.Order().SequenceEqual(children.Order()),
            $"expected 2 pages with 2 scopes, got {pages} with {listed.Count}");
        Console.WriteLine("listed 2 scopes over 2 pages");
    }
    finally
    {
        // Newest first: a scope with scopes under it can't be deleted.
        foreach (var scopeId in Enumerable.Reverse(created))
        {
            await scopes.DeleteScopeAsync(teamId, scopeId);
        }
    }
}

static string NewKey() => Guid.NewGuid().ToString("N");

static void Expect(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

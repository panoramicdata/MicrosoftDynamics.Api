namespace MicrosoftDynamics.Api.Test;

/// <summary>
/// Credential-free tests that FindEntriesAsync reads every page of a result, against a local stub server.
/// </summary>
public class FindEntriesPagingTests
{
	// Dataverse's next link is absolute and carries a $skiptoken paging cookie, as in its Web API paging documentation.
	private const string Page2SkipToken = "%3Ccookie%20pagenumber=%222%22%20pagingcookie=%22%253ccookie%2520page%253d%25221%2522%253e%22%20istracking=%22False%22%20/%3E";
	private const string Page3SkipToken = "%3Ccookie%20pagenumber=%223%22%20istracking=%22False%22%20/%3E";

	private static MicrosoftDynamicsClient CreateClient(StubODataServer server)
		=> new(new MicrosoftDynamicsClientOptions
		{
			Uri = server.BaseUri,
			AccessToken = "not-a-real-token",
		});

	private static string Link(Uri baseUri, string skipToken)
		=> $"{baseUri.AbsoluteUri}api/data/v9.1/incidents?$select=title&$skiptoken={skipToken}";

	private static string Page(string titles, string? nextLink)
		=> nextLink is null
			? $$"""{"@odata.context":"x","value":[{{titles}}]}"""
			: $$"""{"@odata.context":"x","value":[{{titles}}],"@odata.nextLink":"{{nextLink}}"}""";

	private static string? ThreePages(Uri baseUri, string rawUrl)
		=> rawUrl.Contains("pagenumber=%223%22", StringComparison.Ordinal) ? Page("""{"title":"E"}""", null)
			: rawUrl.Contains("pagenumber=%222%22", StringComparison.Ordinal) ? Page("""{"title":"C"},{"title":"D"}""", Link(baseUri, Page3SkipToken))
			: Page("""{"title":"A"},{"title":"B"}""", Link(baseUri, Page2SkipToken));

	[Fact]
	public async Task FindEntriesAsync_FollowsEachNextLink_AndReturnsEveryPageInOrder()
	{
		using var server = new StubODataServer(ThreePages);
		using var client = CreateClient(server);

		var entries = (await client.FindEntriesAsync("incidents?$select=title", TestContext.Current.CancellationToken)).ToList();

		entries.Select(e => e["title"]).Should().Equal("A", "B", "C", "D", "E");
		server.Requests.Should().HaveCount(3);
		server.Requests[1].RawUrl.Should().Contain("$skiptoken=").And.Contain("pagenumber=%222%22");
		server.Requests.Should().OnlyContain(r => r.Authorization == "Bearer not-a-real-token");
	}

	[Fact]
	public async Task FindEntriesAsync_WithoutANextLink_SendsOneRequest()
	{
		using var server = new StubODataServer((_, _) => Page("""{"title":"A"}""", null));
		using var client = CreateClient(server);

		var entries = (await client.FindEntriesAsync("incidents?$top=1", TestContext.Current.CancellationToken)).ToList();

		entries.Should().ContainSingle();
		server.Requests.Should().ContainSingle();
	}

	[Fact]
	public async Task FindEntriesAsync_ANextLinkToAnotherHost_IsNotFollowed()
	{
		using var server = new StubODataServer((_, _) => Page("""{"title":"A"}""", $"https://elsewhere.invalid/api/data/v9.1/incidents?$skiptoken={Page2SkipToken}"));
		using var client = CreateClient(server);

		var act = () => client.FindEntriesAsync("incidents", TestContext.Current.CancellationToken);

		(await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*elsewhere.invalid*not followed*");
		server.Requests.Should().ContainSingle();
	}

	[Fact]
	public async Task FindEntriesAsync_ANextLinkThatRepeatsAPage_StopsWithAnError()
	{
		using var server = new StubODataServer((baseUri, _) => Page("""{"title":"A"}""", Link(baseUri, Page2SkipToken)));
		using var client = CreateClient(server);

		var act = () => client.FindEntriesAsync("incidents", TestContext.Current.CancellationToken);

		(await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*repeats a page already read*");
		server.Requests.Should().HaveCount(2);
	}
}

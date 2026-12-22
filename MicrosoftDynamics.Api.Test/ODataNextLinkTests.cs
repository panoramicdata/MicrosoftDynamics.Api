using MicrosoftDynamics.Api.Internal;
using System.Text.Json;

namespace MicrosoftDynamics.Api.Test;

/// <summary>
/// Pure unit tests for reading an OData next page link; no credentials or network needed.
/// </summary>
public class ODataNextLinkTests
{
	private static readonly Uri BaseAddress = new("https://contoso.crm11.dynamics.com/api/data/v9.1/");

	private static string? Read(string json)
	{
		using var document = JsonDocument.Parse(json);
		return ODataNextLink.Read(document, BaseAddress);
	}

	[Theory]
	[InlineData("""{"value":[]}""")]
	[InlineData("""{"value":[],"@odata.nextLink":""}""")]
	[InlineData("""{"value":[],"@odata.nextLink":null}""")]
	[InlineData("""[]""")]
	public void Read_OnTheLastPage_IsNull(string json)
		=> Read(json).Should().BeNull();

	[Fact]
	public void Read_AnAbsoluteLinkOnTheSameHost_IsReturned()
		=> Read("""{"@odata.nextLink":"https://contoso.crm11.dynamics.com/api/data/v9.1/accounts?$skiptoken=x"}""")
			.Should().Be("https://contoso.crm11.dynamics.com/api/data/v9.1/accounts?$skiptoken=x");

	[Fact]
	public void Read_ARelativeLink_IsResolvedAgainstTheBaseAddress()
		=> Read("""{"@odata.nextLink":"accounts?$skiptoken=x"}""")
			.Should().Be("https://contoso.crm11.dynamics.com/api/data/v9.1/accounts?$skiptoken=x");

	[Fact]
	public void Read_TheOData40AnnotationName_IsRead()
		=> Read("""{"odata.nextLink":"https://contoso.crm11.dynamics.com/api/data/v9.1/accounts?$skiptoken=y"}""")
			.Should().EndWith("$skiptoken=y");

	[Theory]
	[InlineData("https://elsewhere.example.com/api/data/v9.1/accounts")]
	[InlineData("https://contoso.crm11.dynamics.com:8443/api/data/v9.1/accounts")]
	public void Read_ALinkToAnotherHostOrPort_Throws(string link)
	{
		var act = () => Read($$"""{"@odata.nextLink":"{{link}}"}""");

		act.Should().Throw<InvalidOperationException>().WithMessage("*not followed*");
	}

	[Fact]
	public void Read_ALinkToAnotherScheme_Throws()
	{
		var link = new UriBuilder(BaseAddress) { Scheme = Uri.UriSchemeHttp, Port = -1 }.Uri.AbsoluteUri + "accounts";

		var act = () => Read($$"""{"@odata.nextLink":"{{link}}"}""");

		act.Should().Throw<InvalidOperationException>().WithMessage("*not followed*");
	}
}

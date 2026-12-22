namespace MicrosoftDynamics.Api.Internal;

/// <summary>
/// Reads the link to the next page of an OData collection response.
/// </summary>
internal static class ODataNextLink
{
	private static readonly string[] AnnotationNames = ["@odata.nextLink", "odata.nextLink"];

	/// <summary>
	/// The absolute URL of the next page, or null on the last page.
	/// </summary>
	/// <exception cref="InvalidOperationException">The link is not on the client's own host, so following it would send the access token elsewhere.</exception>
	internal static string? Read(JsonDocument document, Uri baseAddress)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(baseAddress);

		var link = FindAnnotation(document.RootElement);
		if (string.IsNullOrWhiteSpace(link))
		{
			return null;
		}

		if (!Uri.TryCreate(baseAddress, link, out var next)
			|| Uri.Compare(next, baseAddress, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) != 0)
		{
			throw new InvalidOperationException(
				$"The next page link '{link}' is not on '{baseAddress.GetLeftPart(UriPartial.Authority)}', so it was not followed.");
		}

		return next.AbsoluteUri;
	}

	private static string? FindAnnotation(JsonElement root)
	{
		if (root.ValueKind != JsonValueKind.Object)
		{
			return null;
		}

		foreach (var name in AnnotationNames)
		{
			if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
			{
				return value.GetString();
			}
		}

		return null;
	}
}

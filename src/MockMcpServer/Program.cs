using System.ComponentModel;
using System.Net.Http;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

var backendBaseUrl = Environment.GetEnvironmentVariable("BACKEND_API_BASE_URL") ?? "http://localhost:5010/";
var backendApiKey = Environment.GetEnvironmentVariable("BACKEND_API_KEY");

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton(new BackendApiOptions(backendBaseUrl, backendApiKey));
builder.Services.AddHttpClient("mock-backend", client =>
{
	client.BaseAddress = new Uri(backendBaseUrl);
	client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
});

builder.Services
	.AddMcpServer()
	.WithStdioServerTransport()
	.WithTools<MockBackendTools>();

builder.Logging.AddConsole(options =>
{
	options.LogToStandardErrorThreshold = LogLevel.Information;
});

await builder.Build().RunAsync();

internal sealed record BackendApiOptions(string BaseUrl, string? ApiKey);

[McpServerToolType]
internal sealed class MockBackendTools
{
	private readonly IHttpClientFactory _httpClientFactory;
	private readonly BackendApiOptions _options;

	public MockBackendTools(IHttpClientFactory httpClientFactory, BackendApiOptions options)
	{
		_httpClientFactory = httpClientFactory;
		_options = options;
	}

	[McpServerTool(Name = "get_order_status"), Description("Get order status from the backend API by order ID.")]
	public async Task<string> GetOrderStatus(
		[Description("Order ID, for example ORD-1001.")] string orderId,
		CancellationToken cancellationToken)
	{
		HttpClient httpClient = _httpClientFactory.CreateClient("mock-backend");
		using HttpRequestMessage request = new(HttpMethod.Get, $"orders/{Uri.EscapeDataString(orderId)}");

		if (!string.IsNullOrWhiteSpace(_options.ApiKey))
		{
			request.Headers.Add("x-api-key", _options.ApiKey);
		}

		using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
		string content = await response.Content.ReadAsStringAsync(cancellationToken);

		return response.IsSuccessStatusCode
			? content
			: $"Backend call failed ({(int)response.StatusCode}): {content}";
	}
}

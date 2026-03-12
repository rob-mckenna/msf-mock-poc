using System.ClientModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using OpenAI;

string foundryLocalEndpoint = ResolveFoundryLocalEndpoint();
string foundryLocalApiKey = Environment.GetEnvironmentVariable("FOUNDRY_LOCAL_API_KEY") ?? "local-dev-key";
string foundryLocalModel = ResolveFoundryLocalModel(foundryLocalEndpoint);

string mcpServerCommand = Environment.GetEnvironmentVariable("MCP_SERVER_COMMAND") ?? "dotnet";
string mcpServerArgs = Environment.GetEnvironmentVariable("MCP_SERVER_ARGS")
	?? "run --project ../MockMcpServer/MockMcpServer.csproj";

IList<string> parsedArgs = ParseArguments(mcpServerArgs);

await using McpClient mcpClient = await McpClient.CreateAsync(new StdioClientTransport(new()
{
	Name = "MockBackendMcpServer",
	Command = mcpServerCommand,
	Arguments = parsedArgs
}));

IList<McpClientTool> mcpTools = await mcpClient.ListToolsAsync();
Console.WriteLine($"Connected to MCP server. Tools: {string.Join(", ", mcpTools.Select(t => t.Name))}");

OpenAIClient client = new(
	new ApiKeyCredential(foundryLocalApiKey),
	new OpenAIClientOptions { Endpoint = new Uri(foundryLocalEndpoint) });

AIAgent agent = client
	.GetChatClient(foundryLocalModel)
	.AsIChatClient()
	.AsAIAgent(
		name: "LocalMcpAgent",
		instructions: "You are a concise assistant. If the user asks for order status, call the MCP tool and summarize the result.",
		tools: [.. mcpTools.Cast<AITool>()]);

string prompt = "Please check order ORD-1001 status and give me a one-sentence summary.";
Console.WriteLine($"Prompt: {prompt}");
Console.WriteLine();

try
{
	Console.WriteLine(await agent.RunAsync(prompt));
}
catch (Exception ex)
{
	Console.Error.WriteLine($"Agent run failed: {ex.Message}");
	Console.Error.WriteLine($"Model in use: {foundryLocalModel}");
	Console.Error.WriteLine("If using Foundry Local, ensure the model is downloaded and loaded:");
	Console.Error.WriteLine($"  foundry model download {foundryLocalModel} --device Auto");
	Console.Error.WriteLine($"  foundry model load {foundryLocalModel} --device Auto");
	Environment.ExitCode = 1;
}

static List<string> ParseArguments(string commandLine)
{
	List<string> args = [];
	bool inQuotes = false;
	char quoteChar = '\0';
	var current = new System.Text.StringBuilder();

	foreach (char ch in commandLine)
	{
		if ((ch == '"' || ch == '\'') && (!inQuotes || ch == quoteChar))
		{
			if (inQuotes && ch == quoteChar)
			{
				inQuotes = false;
				quoteChar = '\0';
			}
			else if (!inQuotes)
			{
				inQuotes = true;
				quoteChar = ch;
			}

			continue;
		}

		if (!inQuotes && char.IsWhiteSpace(ch))
		{
			if (current.Length > 0)
			{
				args.Add(current.ToString());
				current.Clear();
			}

			continue;
		}

		current.Append(ch);
	}

	if (current.Length > 0)
	{
		args.Add(current.ToString());
	}

	return args;
}

static string ResolveFoundryLocalEndpoint()
{
	string? configuredEndpoint = Environment.GetEnvironmentVariable("FOUNDRY_LOCAL_ENDPOINT");
	if (!string.IsNullOrWhiteSpace(configuredEndpoint))
	{
		return configuredEndpoint;
	}

	try
	{
		ProcessStartInfo psi = new()
		{
			FileName = "foundry",
			Arguments = "service status",
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			CreateNoWindow = true
		};

		using Process process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start foundry CLI process.");
		string output = process.StandardOutput.ReadToEnd();
		process.WaitForExit(5000);

		Match match = Regex.Match(output, @"(http://[^\s]+?)/openai/status", RegexOptions.IgnoreCase);
		if (match.Success)
		{
			return $"{match.Groups[1].Value}/v1";
		}
	}
	catch
	{
		// Fall through to the default endpoint.
	}

	return "http://127.0.0.1:5272/v1";
}

static string ResolveFoundryLocalModel(string foundryLocalEndpoint)
{
	string? configuredModel = Environment.GetEnvironmentVariable("FOUNDRY_LOCAL_MODEL_ID");
	if (!string.IsNullOrWhiteSpace(configuredModel))
	{
		return configuredModel;
	}

	try
	{
		using HttpClient httpClient = new();
		string modelsResponse = httpClient.GetStringAsync($"{foundryLocalEndpoint.TrimEnd('/')}/models").GetAwaiter().GetResult();
		using JsonDocument doc = JsonDocument.Parse(modelsResponse);

		if (doc.RootElement.TryGetProperty("data", out JsonElement models) && models.ValueKind == JsonValueKind.Array)
		{
			string? preferredPhi4Mini = null;
			string? firstToolCallingModel = null;

			foreach (JsonElement model in models.EnumerateArray())
			{
				if (!model.TryGetProperty("id", out JsonElement idElement))
				{
					continue;
				}

				string modelId = idElement.GetString() ?? string.Empty;
				bool toolCalling = model.TryGetProperty("toolCalling", out JsonElement toolCallingElement)
					&& toolCallingElement.ValueKind == JsonValueKind.True;

				if (toolCalling && firstToolCallingModel is null)
				{
					firstToolCallingModel = modelId;
				}

				if (toolCalling && modelId.Contains("phi-4-mini-instruct", StringComparison.OrdinalIgnoreCase))
				{
					preferredPhi4Mini = modelId;
					break;
				}
			}

			if (!string.IsNullOrWhiteSpace(preferredPhi4Mini))
			{
				return preferredPhi4Mini;
			}

			if (!string.IsNullOrWhiteSpace(firstToolCallingModel))
			{
				return firstToolCallingModel;
			}
		}
	}
	catch
	{
		// Fall through to alias fallback.
	}

	return "phi-4-mini";
}

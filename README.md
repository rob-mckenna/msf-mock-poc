# MS Agent Framework + MCP Mock POC (.NET 8)

This repo contains a minimal local setup with three components:

- `src/MockBackendApi`: mock backend API (local replacement for your future APIM backend).
- `src/MockMcpServer`: MCP server that exposes a `get_order_status` tool and calls the backend API.
- `src/SimpleAgent`: Microsoft Agent Framework agent using Foundry Local model + MCP tools.

## Why this design is APIM-ready

The MCP server does not hardcode backend internals. It uses environment variables:

- `BACKEND_API_BASE_URL` (default `http://localhost:5010/`)
- `BACKEND_API_KEY` (optional)

To swap to Azure API Management later, keep the same MCP server and set:

- `BACKEND_API_BASE_URL=https://<your-apim-name>.azure-api.net/<your-api-path>/`
- `BACKEND_API_KEY=<subscription-or-app-key-if-needed>`

No changes are needed in the Agent Framework app.

## Foundry Local model recommendation

Recommended model for this use case: `phi-4-mini`

Reason:
- Strong local quality for simple orchestration and tool-use prompts.
- Good latency/cost profile for local development loops.
- Commonly used in Agent Framework/Foundry examples for tool-capable scenarios.

The agent is configured to use this by default via `FOUNDRY_LOCAL_MODEL_ID`.

Enable it in Foundry Local:

```bash
foundry model download phi-4-mini --device Auto
foundry model load phi-4-mini --device Auto
```

## Prerequisites

- .NET SDK 8+
- Foundry Local running locally with a loaded model.

## Environment variables

Agent app (`src/SimpleAgent`):

- `FOUNDRY_LOCAL_ENDPOINT` optional. If omitted, the app auto-detects it from `foundry service status`.
- `FOUNDRY_LOCAL_API_KEY` default: `local-dev-key`
- `FOUNDRY_LOCAL_MODEL_ID` default: `phi-4-mini`
- `MCP_SERVER_COMMAND` default: `dotnet`
- `MCP_SERVER_ARGS` default: `run --project ../MockMcpServer/MockMcpServer.csproj`

MCP server (`src/MockMcpServer`):

- `BACKEND_API_BASE_URL` default: `http://localhost:5010/`
- `BACKEND_API_KEY` optional

## Run locally

1. Start the mock backend API:

```bash
cd src/MockBackendApi
dotnet run --urls http://localhost:5010
```

2. In a second terminal, run the agent app (it will spawn the MCP server over stdio):

```bash
cd src/SimpleAgent
dotnet run
```

You should see the agent ask the MCP tool for `ORD-1001` and return a summary.

## Build all projects

```bash
dotnet build MsfMockPoc.slnx
```

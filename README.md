# MCPServer - Model Context Protocol Server & Client (.NET)

A .NET 8.0 MCP server and client that demonstrate end-to-end communication over the **stdio** transport using the official C# MCP SDK. The server exposes model management tools, and the client connects, discovers, and calls them.

## Project Structure

```
MCPServer/
├── MCPServer/          # MCP Server (stdio transport)
│   ├── Program.cs      # Server startup + ModelService + ModelTools
│   └── MCPServer.csproj
├── MCPClient/          # MCP Client (test harness)
│   ├── Program.cs      # Connects to server, calls all tools
│   └── MCPClient.csproj
└── README.md
```

## Architecture

```
┌─────────────────────┐       stdio (JSON-RPC)       ┌─────────────────────┐
│                     │                               │                     │
│     MCPClient       │    stdin  ──► requests        │     MCPServer       │
│                     │    stdout ◄── responses       │                     │
│  StdioClient        │                               │  ┌───────────────┐  │
│  Transport          │◄─────────────────────────────►│  │  ModelTools    │  │
│     │               │   spawns server process        │  │  (MCP layer)  │  │
│     ▼               │   as child of client           │  └───────┬───────┘  │
│  McpClient          │                               │          │          │
│  .CreateAsync()     │                               │  ┌───────▼───────┐  │
│  .ListToolsAsync()  │                               │  │ ModelService   │  │
│  .CallToolAsync()   │                               │  │ (business      │  │
│                     │                               │  │  logic)        │  │
└─────────────────────┘                               │  └───────────────┘  │
                                                      └─────────────────────┘
```

## How It Works

### 1. Server Startup (`MCPServer/Program.cs`)

```
Host.CreateApplicationBuilder
        │
        ├── Logging  ──► Console logger redirected to stderr
        │                (keeps stdout clean for JSON-RPC)
        │
        ├── Services ──► ModelService registered as singleton
        │
        └── MCP Server
              ├── WithStdioServerTransport()  ──► reads stdin, writes stdout
              └── WithToolsFromAssembly()     ──► auto-discovers [McpServerTool] methods
```

The server starts, listens on **stdin** for JSON-RPC messages, and writes responses to **stdout**. Logging goes to **stderr** so it never interferes with the MCP protocol.

### 2. Client Connection (`MCPClient/Program.cs`)

```
StdioClientTransport
        │
        ├── Command: "dotnet"
        ├── Arguments: ["path/to/MCPServer.dll"]
        │
        └── Spawns server as child process
              │
              ▼
        McpClient.CreateAsync(transport)
              │
              ├── Sends initialize request
              ├── Receives server capabilities
              ├── Sends initialized notification
              └── Connection ready for tool calls
```

The client uses `StdioClientTransport` which **spawns the server as a child process** and communicates via stdin/stdout pipes. `McpClient.CreateAsync()` handles the full MCP handshake automatically.

### 3. End-to-End Flow

```
MCPClient                                MCPServer
    │                                        │
    │── StdioClientTransport ────────────►   │  Client spawns server process
    │                                        │
    │── initialize ──────────────────────►   │  Automatic handshake
    │   ◄──────────── server capabilities ───│  (handled by McpClient.CreateAsync)
    │── notifications/initialized ───────►   │
    │                                        │
    │── ListToolsAsync() ───────────────►    │  Discover 4 tools
    │   ◄──────────── tool definitions ──────│
    │                                        │
    │── CallToolAsync("register_model",      │
    │     {modelName, modelPath}) ──────►    │  ModelTools.RegisterModel()
    │                                        │    └── ModelService.RegisterModel()
    │   ◄──────────── text result ───────────│         └── stores in Dictionary
    │                                        │
    │── CallToolAsync("execute_model",       │
    │     {modelName, inputData}) ──────►    │  ModelTools.ExecuteModel()
    │                                        │    └── ModelService.ExecuteModel()
    │   ◄──────────── text result ───────────│         └── looks up model, returns output
    │                                        │
    │── DisposeAsync() ──────────────────►   │  Client disposes, server shuts down
    │                                        │
```

### 4. Available Tools

| Tool | Description | Parameters |
|------|-------------|------------|
| `register_model` | Register a new model with a name and file path | `modelName`, `modelPath` |
| `execute_model` | Execute a registered model with input data | `modelName`, `inputData` |
| `get_model_status` | Check if a model is registered and active | `modelName` |
| `list_models` | List all registered models | *(none)* |

### 5. Server Code Structure

```
MCPServer/Program.cs
│
├── Startup (lines 1-20)
│     Host builder, logging, DI, MCP server config
│
├── ModelService (lines 23-56)
│     Business logic layer - in-memory model registry
│     using Dictionary<string, string>
│
└── ModelTools (lines 59-93)
      MCP tool definitions decorated with:
      - [McpServerToolType]  ── marks the class for auto-discovery
      - [McpServerTool]      ── marks each method as an MCP tool
      - [Description]        ── provides tool/param descriptions to clients

      ModelService is injected automatically via DI.
```

### 6. Client Code Structure

```
MCPClient/Program.cs
│
├── Transport Setup (lines 6-18)
│     StdioClientTransport configured to spawn the server
│     Command: "dotnet", Arguments: ["MCPServer.dll"]
│
├── Connection (lines 21-25)
│     McpClient.CreateAsync(transport) handles full handshake
│     Returns connected client with server info + capabilities
│
├── Tool Discovery (lines 28-34)
│     client.ListToolsAsync() returns all tool definitions
│
├── Tool Calls (lines 37-96)
│     client.CallToolAsync(name, arguments) for each tool
│     Arguments passed as Dictionary<string, object?>
│
└── Result Handling (lines 100-110)
      CallToolResult.Content contains ContentBlock items
      Cast to TextContentBlock to read .Text responses
```

## Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

## Build & Run

```bash
# Build both projects
dotnet build MCPServer/MCPServer.csproj
dotnet build MCPClient/MCPClient.csproj

# Run the client (it spawns the server automatically)
dotnet run --project MCPClient/MCPClient.csproj
```

### Expected Output

```
=== MCP Client - End-to-End Test ===

Server DLL: /path/to/MCPServer/bin/Debug/net8.0/MCPServer.dll
Connecting to MCP server...

Connected to: MCPServer v1.0.0.0

--- Discovering Tools ---
  [get_model_status] Get the status of a registered model
  [list_models] List all registered models
  [execute_model] Execute a registered model with the given input data
  [register_model] Register a new model with a name and file path

--- Test 1: list_models (empty) ---
  -> No models registered.

--- Test 2: register_model ---
  -> Model 'gpt-test' registered successfully with path '/models/gpt-test.bin'.

--- Test 3: register_model (second) ---
  -> Model 'llama-7b' registered successfully with path '/models/llama-7b.bin'.

--- Test 4: get_model_status (exists) ---
  -> Model 'gpt-test' is Active (path: /models/gpt-test.bin).

--- Test 5: get_model_status (missing) ---
  -> Model 'doesnt-exist' not found.

--- Test 6: execute_model ---
  -> Executed model 'gpt-test' (path: /models/gpt-test.bin) with input: Hello from MCP Client!

--- Test 7: execute_model (missing) ---
  -> Error: Model 'doesnt-exist' not found. Register it first.

--- Test 8: list_models (after registration) ---
  -> Registered models:
- gpt-test: /models/gpt-test.bin
- llama-7b: /models/llama-7b.bin

=== All tests complete ===
```

## Connect to Claude Desktop

Add to your `claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "model-server": {
      "command": "dotnet",
      "args": ["run", "--project", "/absolute/path/to/MCPServer/MCPServer.csproj"]
    }
  }
}
```

## Connect to Claude Code

Add to `.claude/settings.json`:

```json
{
  "mcpServers": {
    "model-server": {
      "command": "dotnet",
      "args": ["/absolute/path/to/MCPServer/MCPServer/bin/Debug/net8.0/MCPServer.dll"]
    }
  }
}
```

## Key MCP SDK Types Used

### Server Side
| Type | Purpose |
|------|---------|
| `Host.CreateApplicationBuilder` | .NET Generic Host for app lifecycle |
| `.AddMcpServer()` | Registers MCP server services |
| `.WithStdioServerTransport()` | Uses stdin/stdout for communication |
| `.WithToolsFromAssembly()` | Auto-discovers `[McpServerToolType]` classes |
| `[McpServerToolType]` | Marks a class containing MCP tools |
| `[McpServerTool]` | Marks a method as an invokable MCP tool |

### Client Side
| Type | Purpose |
|------|---------|
| `StdioClientTransport` | Spawns server process and connects via stdio |
| `StdioClientTransportOptions` | Configures command, args, working directory |
| `McpClient.CreateAsync()` | Connects to server and performs MCP handshake |
| `client.ListToolsAsync()` | Discovers all available tools on the server |
| `client.CallToolAsync()` | Calls a tool by name with arguments |
| `CallToolResult` | Response containing `Content` (list of `ContentBlock`) |
| `TextContentBlock` | A text content item with `.Text` property |

## NuGet Packages

| Package | Version | Used By | Purpose |
|---------|---------|---------|---------|
| `ModelContextProtocol` | 0.9.0-preview.2 | Server + Client | Official C# MCP SDK |
| `Microsoft.Extensions.Hosting` | 10.0.3 | Server | Generic host for console app lifecycle |

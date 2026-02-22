using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using static ModelContextProtocol.Protocol.ContentBlock;

// Path to the MCP server DLL
var serverDllPath = Path.GetFullPath(
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "MCPServer", "bin", "Debug", "net8.0", "MCPServer.dll"));

Console.WriteLine("=== MCP Client - End-to-End Test ===\n");
Console.WriteLine($"Server DLL: {serverDllPath}");

// 1. Create stdio transport that launches the server process
var transport = new StdioClientTransport(new StdioClientTransportOptions
{
    Command = "dotnet",
    Arguments = [serverDllPath],
    Name = "MCPServer"
});

// 2. Connect to the server (performs MCP handshake automatically)
Console.WriteLine("Connecting to MCP server...\n");
await using var client = await McpClient.CreateAsync(transport);

Console.WriteLine($"Connected to: {client.ServerInfo?.Name} v{client.ServerInfo?.Version}");
Console.WriteLine($"Protocol:     {client.ServerCapabilities}\n");

// 3. List available tools
Console.WriteLine("--- Discovering Tools ---");
var tools = await client.ListToolsAsync();
foreach (var tool in tools)
{
    Console.WriteLine($"  [{tool.Name}] {tool.Description}");
}
Console.WriteLine();

// 4. Test: list_models (should be empty)
Console.WriteLine("--- Test 1: list_models (empty) ---");
var result = await client.CallToolAsync("list_models");
PrintResult(result);

// 5. Test: register_model
Console.WriteLine("--- Test 2: register_model ---");
result = await client.CallToolAsync("register_model", new Dictionary<string, object?>
{
    ["modelName"] = "gpt-test",
    ["modelPath"] = "/models/gpt-test.bin"
});
PrintResult(result);

// 6. Test: register another model
Console.WriteLine("--- Test 3: register_model (second) ---");
result = await client.CallToolAsync("register_model", new Dictionary<string, object?>
{
    ["modelName"] = "llama-7b",
    ["modelPath"] = "/models/llama-7b.bin"
});
PrintResult(result);

// 7. Test: get_model_status (existing)
Console.WriteLine("--- Test 4: get_model_status (exists) ---");
result = await client.CallToolAsync("get_model_status", new Dictionary<string, object?>
{
    ["modelName"] = "gpt-test"
});
PrintResult(result);

// 8. Test: get_model_status (missing)
Console.WriteLine("--- Test 5: get_model_status (missing) ---");
result = await client.CallToolAsync("get_model_status", new Dictionary<string, object?>
{
    ["modelName"] = "doesnt-exist"
});
PrintResult(result);

// 9. Test: execute_model
Console.WriteLine("--- Test 6: execute_model ---");
result = await client.CallToolAsync("execute_model", new Dictionary<string, object?>
{
    ["modelName"] = "gpt-test",
    ["inputData"] = "Hello from MCP Client!"
});
PrintResult(result);

// 10. Test: execute_model (missing model)
Console.WriteLine("--- Test 7: execute_model (missing) ---");
result = await client.CallToolAsync("execute_model", new Dictionary<string, object?>
{
    ["modelName"] = "doesnt-exist",
    ["inputData"] = "test"
});
PrintResult(result);

// 11. Test: list_models (should show both models)
Console.WriteLine("--- Test 8: list_models (after registration) ---");
result = await client.CallToolAsync("list_models");
PrintResult(result);

Console.WriteLine("=== All tests complete ===");

static void PrintResult(CallToolResult response)
{
    foreach (var content in response.Content)
    {
        if (content is TextContentBlock textBlock)
            Console.WriteLine($"  -> {textBlock.Text}");
        else
            Console.WriteLine($"  -> [{content.Type}]");
    }
    Console.WriteLine();
}

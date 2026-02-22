using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using System.ComponentModel;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddSingleton<ModelService>();

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();

// In-memory model registry service
public class ModelService
{
    private readonly Dictionary<string, string> _models = new();

    public string RegisterModel(string modelName, string modelPath)
    {
        _models[modelName] = modelPath;
        return $"Model '{modelName}' registered successfully with path '{modelPath}'.";
    }

    public string ExecuteModel(string modelName, string inputData)
    {
        if (!_models.ContainsKey(modelName))
            return $"Error: Model '{modelName}' not found. Register it first.";

        return $"Executed model '{modelName}' (path: {_models[modelName]}) with input: {inputData}";
    }

    public string GetModelStatus(string modelName)
    {
        if (_models.ContainsKey(modelName))
            return $"Model '{modelName}' is Active (path: {_models[modelName]}).";
        return $"Model '{modelName}' not found.";
    }

    public string ListModels()
    {
        if (_models.Count == 0)
            return "No models registered.";

        var lines = _models.Select(kv => $"- {kv.Key}: {kv.Value}");
        return $"Registered models:\n{string.Join("\n", lines)}";
    }
}

// MCP Tools exposed to clients (Claude Desktop, Claude Code, etc.)
[McpServerToolType]
public static class ModelTools
{
    [McpServerTool, Description("Register a new model with a name and file path")]
    public static string RegisterModel(
        ModelService modelService,
        [Description("The unique name for the model")] string modelName,
        [Description("The file path where the model is located")] string modelPath)
    {
        return modelService.RegisterModel(modelName, modelPath);
    }

    [McpServerTool, Description("Execute a registered model with the given input data")]
    public static string ExecuteModel(
        ModelService modelService,
        [Description("The name of the model to execute")] string modelName,
        [Description("The input data to pass to the model")] string inputData)
    {
        return modelService.ExecuteModel(modelName, inputData);
    }

    [McpServerTool, Description("Get the status of a registered model")]
    public static string GetModelStatus(
        ModelService modelService,
        [Description("The name of the model to check")] string modelName)
    {
        return modelService.GetModelStatus(modelName);
    }

    [McpServerTool, Description("List all registered models")]
    public static string ListModels(ModelService modelService)
    {
        return modelService.ListModels();
    }
}

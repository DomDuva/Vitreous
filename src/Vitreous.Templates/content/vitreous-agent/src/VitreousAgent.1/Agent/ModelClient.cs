using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;

namespace VitreousAgent._1.Agent;

/// <summary>The chat client for the model configured under "Model" in appsettings.json.</summary>
public static class ModelClient
{
    public static IChatClient Create(IConfiguration configuration)
    {
        var model = configuration.GetSection("Model");
        var apiKey = model["ApiKey"] ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrEmpty(apiKey))
        {
            throw new InvalidOperationException(
                "No API key: run 'dotnet user-secrets set Model:ApiKey <key>' in the project folder, or set " +
                "the Model__ApiKey environment variable. For Ollama, any value works.");
        }

        var client = new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions
        {
            Endpoint = new Uri(model["Endpoint"] ?? "https://api.openai.com/v1"),
        });

        return client.GetChatClient(model["Name"] ?? "gpt-4.1-mini").AsIChatClient();
    }
}

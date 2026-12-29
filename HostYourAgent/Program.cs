
using Google.Protobuf.WellKnownTypes;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Agents.AI.Workflows;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;

namespace HostYourAgent;

public class Program
{
    //https://learn.microsoft.com/en-us/agent-framework/get-started/hosting?pivots=programming-language-csharp
    //dotnet add package Microsoft.Agents.AI.OpenAI --prerelease
    //dotnet add package Microsoft.Agents.AI.Hosting --prerelease
    //dotnet add package Microsoft.Agents.AI.Workflows --prerelease
    //dotnet add package Microsoft.Agents.AI.Workflows --prerelease
    //dotnet add package Microsoft.Agents.AI.Hosting.A2A.AspNetCore --prerelease
    //dotnet add package Microsoft.Agents.AI.Harness --prerelease

    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        string workspaceDir = Path.Combine(AppContext.BaseDirectory, "api_workspace");

        // Add services to the container.
        builder.Services.AddAuthorization();

        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();

        // 1. Register your FreeLLMAPI OpenAI-compatible IChatClient
        
        IChatClient llmClient = new OpenAIClient(
            new ApiKeyCredential(builder.Configuration["OpenAI:ApiKey"]!), 
            new OpenAIClientOptions { Endpoint = new Uri(builder.Configuration["OpenAI:Endpoint"]!) })
        .GetChatClient("claude-haiku-5.5").AsIChatClient();
        builder.Services.AddSingleton(llmClient);

        // 2. Register the agent in DI
        builder.AddChatClientAgent("quick-bot", instructions: "Keep replies concise.");
        builder.AddChatClientAgent( name: "basicBot", instructions: "You are a helpful assistant. Keep your answers clear and concise.");
        
        // 2.1 Register an AIAgent equipped with custom C# tools via AddAIAgent
        builder.AddAIAgent("toolBot", (sp, name) => new ChatClientAgent(
            sp.GetRequiredService<IChatClient>(),
            instructions: "You are a helpful support assistant. Use the provided tools whenever the user asks about order status or weather.",
            name: name,
            description: "An assistant that can check order statuses and current weather.",
            tools:
            [
                AIFunctionFactory.Create(AITools.LookupOrderStatus),
                AIFunctionFactory.Create(AITools.GetWeather)
            ]));

        

        // 2.2 Register the agent with the built-in in-memory AgentSessionStore
#pragma warning disable MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        builder.AddChatClientAgent(
                name: "memoryBot",
                instructions: "You are a helpful assistant with memory. Keep your answers brief.")
            .WithInMemorySessionStore(options =>
            {
                // Allow using custom session IDs directly in local dev without strict caller isolation
                options.AllowMissingIsolationKey = true;
            });
#pragma warning restore MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

        // 2.3 Register an AIAgent wired to your custom FileChatHistoryProvider
        builder.AddAIAgent("fileMemoryBot", (sp, name) => new ChatClientAgent(
            sp.GetRequiredService<IChatClient>(),
            options: new ChatClientAgentOptions
            {
                Name = name,
                ChatOptions = new() { Instructions = "You are a helpful assistant with persistent disk memory. Keep your answers brief." },
                ChatHistoryProvider = new FileChatHistoryProvider("./chat_history")
            }));


        // 2. Register individual agents in DI
        builder.AddChatClientAgent(
            name: "draft-agent",
            instructions: "You are a creative writer. Write a short 3-sentence story draft based on the user's topic.");

        builder.AddChatClientAgent(
            name: "polish-agent",
            instructions: "You are a pirate editor. Rewrite the incoming story in lively pirate slang with 2 emojis, keeping it concise.");

        // 3. Chain the agents into a sequential workflow and expose the workflow as an AIAgent
#pragma warning disable MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        builder.AddWorkflow("story-workflow", (sp, key) =>
        {
            var draftAgent = sp.GetRequiredKeyedService<AIAgent>("draft-agent");
            var polishAgent = sp.GetRequiredKeyedService<AIAgent>("polish-agent");

            return AgentWorkflowBuilder.BuildSequential(key, [draftAgent, polishAgent]);
        })
            .AddAsAIAgent();
#pragma warning restore MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.


        {
            // For example 4: Multi-Model Keyed Routing, we can register multiple IChatClient instances with different models and associate them with specific agents.
            // 1. Shared OpenAI-compatible client pointed at your local FreeLLMAPI proxy
            var openAiClient = new OpenAIClient(
                new ApiKeyCredential(builder.Configuration["OpenAI:ApiKey"]!),
                new OpenAIClientOptions { Endpoint = new Uri(builder.Configuration["OpenAI:Endpoint"]!) });

            // 2. Register multiple models as Keyed IChatClient Singletons
            IChatClient fastClient = openAiClient.GetChatClient("claude-haiku-5.5").AsIChatClient();
            IChatClient smartClient = openAiClient.GetChatClient("Qwen3.5-397B-A17B").AsIChatClient();

            builder.Services.AddKeyedSingleton("fast-model", fastClient);
            builder.Services.AddKeyedSingleton("smart-model", smartClient);

            // 3. Bind each registered agent to its specific keyed IChatClient
            builder.AddChatClientAgent(
                name: "agent-fast",
                instructions: "You are a fast, concise assistant. Give direct answers in 1-2 sentences.",
                chatClientServiceKey: "fast-model");

            builder.AddChatClientAgent(
                name: "agent-smart",
                instructions: "You are an analytical assistant. Provide thorough, structured reasoning.",
                chatClientServiceKey: "smart-model");
        }


        var corsair = builder.AddChatClientAgent("pirate", instructions: "Answer like a sea captain.");
#pragma warning disable MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        corsair.AddA2AServer();
#pragma warning restore MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.


        // Register the Harness coding agent with sandboxed workspace access + session store
        //dotnet add package Microsoft.Agents.AI.Harness --prerelease
#pragma warning disable MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        builder.AddAIAgent("coderHarness", (sp, key) =>
            sp.GetRequiredService<IChatClient>().AsHarnessAgent(new HarnessAgentOptions
            {
                Name = key,
                DisableWebSearch = true,
                //DisableFileMemory = true, // Prevents creating the separate agent-file-memory folder
                FileAccessStore = new FileSystemAgentFileStore(workspaceDir),
                ToolApprovalAgentOptions = new ToolApprovalAgentOptions
                {
                    // Auto-approve workspace file tools inside the sandboxed folder for non-interactive HTTP calls
                    //AutoApprovalRules = [FileAccessProvider.ReadOnlyToolsAutoApprovalRule]
                    AutoApprovalRules = [FileAccessProvider.AllToolsAutoApprovalRule]
                },
                ChatOptions = new ChatOptions
                {
                    Instructions = """
                You are an autonomous workspace agent.
                Start in 'plan' mode to inspect files and build a todo list.
                When instructed to proceed, switch to 'execute' mode and write the requested files into the workspace.
                """
                }
            }))
            .WithInMemorySessionStore(o => o.AllowMissingIsolationKey = true);
#pragma warning restore MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.


        // 1. Create a sample local knowledge base folder with .md / .txt docs
        string kbFolder = Path.Combine(AppContext.BaseDirectory, "knowledge_base");
        Directory.CreateDirectory(kbFolder);
         File.WriteAllTextAsync(Path.Combine(kbFolder, "refund-policy.md"),
            "# Refund Policy\nCustomers can request a full refund within 30 days of purchase if usage is under 10 hours.");
         File.WriteAllTextAsync(Path.Combine(kbFolder, "shipping-faq.txt"),
            "Shipping SLA: Standard delivery takes 3-5 business days. Express delivery takes 24 hours.");

        builder.AddAIAgent("SupportRagBot", (sp, name) => new ChatClientAgent(
        sp.GetRequiredService<IChatClient>(),
        options: new ChatClientAgentOptions
        {
            Name = name,
            ChatOptions = new()
            {
                Instructions = "Answer user questions using only the provided knowledge base context when available."
            },
            AIContextProviders = [new LocalFileRagContextProvider(kbFolder)]
        }));
       

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "HostYourAgent API v1");
            });
        }

        app.UseHttpsRedirection();

        app.UseAuthorization();

        var summaries = new[]
        {
            "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
        };

        //app.MapGet("/weatherforecast", (HttpContext httpContext) =>
        //{
        //    var forecast = Enumerable.Range(1, 5).Select(index =>
        //        new WeatherForecast
        //        {
        //            Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
        //            TemperatureC = Random.Shared.Next(-20, 55),
        //            Summary = summaries[Random.Shared.Next(summaries.Length)]
        //        })
        //        .ToArray();
        //    return forecast;
        //})
        //.WithName("GetWeatherForecast");

        //1. Single-Turn Chat (POST /api/chat)
        // curl - N "https://localhost:7219/api/stream?chat=Hello"
        app.MapPost("/api/chat", async (ChatRequest req, [FromKeyedServices("quick-bot")] AIAgent bot) => Results.Ok(new { reply = (await bot.RunAsync(req.Prompt)).ToString() }));


        // 2. Server-Sent Events (SSE) Streaming Endpoint: GET /api/stream?prompt=...
        //curl -N "https://localhost:7219/api/stream?prompt=Tell%20me%20a%20short%20story"
        app.MapGet("/api/stream", async (
            [FromQuery] string prompt,
            [FromKeyedServices("basicBot")] AIAgent agent,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(prompt))
            {
                httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                await httpContext.Response.WriteAsync("Query parameter 'prompt' is required.", cancellationToken);
                return;
            }

            // Configure standard SSE headers so clients/browsers stream chunks immediately
            httpContext.Response.Headers.ContentType = "text/event-stream";
            httpContext.Response.Headers.CacheControl = "no-cache";
            httpContext.Response.Headers.Connection = "keep-alive";

            // Stream tokens from the agent as they arrive from FreeLLMAPI
            await foreach (var update in agent.RunStreamingAsync(prompt, cancellationToken: cancellationToken))
            {
                string textChunk = update.ToString();
                if (!string.IsNullOrEmpty(textChunk))
                {
                    // Escape newlines to keep valid single-line SSE 'data:' frames
                    string escaped = textChunk.Replace("\r", "").Replace("\n", "\\n");
                    await httpContext.Response.WriteAsync($"data: {escaped}\n\n", cancellationToken);
                    await httpContext.Response.Body.FlushAsync(cancellationToken);
                }
            }

            // Signal end of stream to the client
            await httpContext.Response.WriteAsync("data: [DONE]\n\n", cancellationToken);
            await httpContext.Response.Body.FlushAsync(cancellationToken);
        });

        //give me an implementation of "Agent with C# Tools (POST /api/tools)"
        //3. Agent with C# Tools (POST /api/tools)
        //curl -X POST "https://localhost:7219/api/tools" -H "Content-Type: application/json" -d "{\"prompt\": \"Check the order status for order #12345\"}"
        //{ "prompt": "Where is my order ORD-1042, and what's the weather like in Dhaka?" }
        app.MapPost("/api/tools", async (
                    ChatRequest request,
                    [FromKeyedServices("toolBot")] AIAgent agent,
                    CancellationToken cancellationToken) =>
            {
                if (string.IsNullOrWhiteSpace(request.Prompt))
                {
                    return Results.BadRequest(new { error = "Prompt is required." });
                }

                var response = await agent.RunAsync(request.Prompt, cancellationToken: cancellationToken);
                return Results.Ok(new { reply = response.ToString() });
            });

        //4. Multi-Model Keyed Routing (POST /api/models/{tier})
        //curl -X POST "https://localhost:7219/api/models/fast" -H "Content-Type: application/json" -d "{\"prompt\": \"Explain the theory of relativity in simple terms.\"}"
        app.MapPost("/api/models/{tier}", async (
            [FromRoute] string tier,
            ChatRequest request,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Prompt))
            {
                return Results.BadRequest(new { error = "Prompt is required." });
            }

            // Map the incoming route tier to the registered keyed agent name
            string? agentKey = tier.ToLowerInvariant() switch
            {
                "fast" => "agent-fast",
                "smart" => "agent-smart",
                _ => null
            };

            if (agentKey is null)
            {
                return Results.NotFound(new { error = $"Unknown tier '{tier}'. Use 'fast' or 'smart'." });
            }

            // Resolve the keyed AIAgent dynamically at runtime via IServiceProvider
            AIAgent agent = serviceProvider.GetRequiredKeyedService<AIAgent>(agentKey);

            var response = await agent.RunAsync(request.Prompt, cancellationToken: cancellationToken);
            return Results.Ok(new
            {
                tier = tier.ToLowerInvariant(),
                agent = agentKey,
                reply = response.ToString()
            });
        });

        //5. Built-In Server Session Memory (POST /api/session/{sessionId})
#pragma warning disable MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        app.MapPost("/api/session/{sessionId}", async (
            [FromRoute] string sessionId,
            ChatRequest request,
            [FromKeyedServices("memoryBot")] AIAgent agent,
            [FromKeyedServices("memoryBot")] AgentSessionStore sessionStore,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Prompt))
            {
                return Results.BadRequest(new { error = "Prompt is required." });
            }

            var sessionKey = new AgentSessionStoreKey(sessionId: sessionId);

            // Retrieve existing session for this sessionId, or automatically create a new one
            AgentSession session = await sessionStore.GetOrCreateSessionAsync(
                agent,
                sessionKey,
                cancellationToken);

            // Run the agent with the resolved session so history is loaded and updated
            var response = await agent.RunAsync(
                request.Prompt,
                session,
                cancellationToken: cancellationToken);

            // Persist the updated session state back into the AgentSessionStore
            await sessionStore.SaveSessionAsync(
                agent,
                sessionKey,
                session,
                cancellationToken);

            return Results.Ok(new
            {
                sessionId,
                reply = response.ToString()
            });
        });
#pragma warning restore MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

        //6. Custom Disk History Persistence (POST /api/file-memory/{conversationId})
        //curl -X POST "https://localhost:7219/api/file-memory/conversation123" -H "Content-Type: application/json" -d "{\"prompt\": \"Hello, how are you?\"}"
        app.MapPost("/api/file-memory/{conversationId}", async (
            [FromRoute] string conversationId,
            ChatRequest request,
            [FromKeyedServices("fileMemoryBot")] AIAgent agent,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Prompt))
            {
                return Results.BadRequest(new { error = "Prompt is required." });
            }

            // Sanitize conversationId to prevent path traversal characters
            string safeId = string.Concat(conversationId.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrWhiteSpace(safeId))
            {
                return Results.BadRequest(new { error = "Invalid conversationId." });
            }

            // Create a session and bind its FileChatHistoryProvider state directly to safeId
            AgentSession session = await agent.CreateSessionAsync(cancellationToken);
            var historyProvider = agent.GetService<FileChatHistoryProvider>()!;
            historyProvider.BindConversationId(session, safeId);

            // RunAsync automatically triggers ProvideChatHistoryAsync (loads ./chat_history/{safeId}.json)
            // and StoreChatHistoryAsync (appends the new turn to ./chat_history/{safeId}.json)
            var response = await agent.RunAsync(request.Prompt, session, cancellationToken: cancellationToken);

            return Results.Ok(new
            {
                conversationId = safeId,
                historyFile = Path.GetFullPath(Path.Combine("./chat_history", $"{safeId}.json")),
                reply = response.ToString()
            });
        });

        //give me an implementation of "Hosted Multi - Agent Workflow(POST / api / workflow)"
        //dotnet add package Microsoft.Agents.AI.Workflows --prerelease
        //7. Hosted Multi - Agent Workflow(POST / api / workflow)
        //curl -X POST "https://localhost:7219/api/workflow" -H "Content-Type: application/json" -d "{\"prompt\": \"Write a short story about a brave knight.\"}"
        app.MapPost("/api/workflow", async (
            ChatRequest request,
            [FromKeyedServices("story-workflow")] AIAgent workflowAgent,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Prompt))
            {
                return Results.BadRequest(new { error = "Prompt is required." });
            }

            // Invoke the entire multi-agent workflow just like a single AIAgent
            var response = await workflowAgent.RunAsync(request.Prompt, cancellationToken: cancellationToken);

            return Results.Ok(new
            {
                workflow = "story-workflow",
                reply = response.ToString()
            });
        });

        //#8 (POST /a2a/pirate) exposing your agent via the A2A protocol
        //dotnet add package Microsoft.Agents.AI.Hosting.A2A.AspNetCore--prerelease
        //curl -X POST "https://localhost:7219/a2a/pirate" -H "Content-Type: application/json" -d "{\"prompt\": \"Tell me a pirate joke.\"}"
        //Not tested
        //app.MapA2AHttpJson(corsair, "/a2a/pirate");


        //9. Harness Agent with Sandboxed Workspace (POST /api/coder/{sessionId})
        /*
         
        ### Step 1: Plan Mode — Agent creates a to-do plan without modifying files yet
        POST {{host}}/api/coder/{{sessionId}}
        Content-Type: application/json

        {
          "prompt": "Create a Calculator.cs file with Add and Divide methods (handle division by zero), plus a README.md explaining how to use it. Plan the steps first."
        }

        ### Step 2: Execute Mode — Reuse the SAME sessionId so the agent switches to execute mode and writes the files
        POST {{host}}/api/coder/{{sessionId}}
        Content-Type: application/json

        {
          "prompt": "The plan looks great. Switch to execute mode and create both files in the workspace now."
        }
         
         # Turn 1: Plan Mode
            curl -k -X POST "https://localhost:7219/api/coder/task-01" \
              -H "Content-Type: application/json" \
              -d "{\"prompt\": \"Create a Calculator.cs file with Add and Divide methods and a README.md. Plan the steps first.\"}"

            # Turn 2: Execute Mode (same sessionId = task-01)
            curl -k -X POST "https://localhost:7219/api/coder/task-01" \
              -H "Content-Type: application/json" \
              -d "{\"prompt\": \"Approved. Switch to execute mode and write both files to disk.\"}"

         * 
         * */
#pragma warning disable MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        app.MapPost("/api/coder/{sessionId}", async (
            [FromRoute] string sessionId,
            ChatRequest request,
            [FromKeyedServices("coderHarness")] AIAgent agent,
            [FromKeyedServices("coderHarness")] AgentSessionStore sessionStore,
            CancellationToken ct) =>
        {
            var key = new AgentSessionStoreKey( sessionId: sessionId);
            AgentSession session = await sessionStore.GetOrCreateSessionAsync(agent, key, ct);

            AgentResponse response = await agent.RunAsync(request.Prompt, session, cancellationToken: ct);

            await sessionStore.SaveSessionAsync(agent, key, session, ct);

            var pendingApprovals = response.Messages
                .SelectMany(m => m.Contents)
                .OfType<ToolApprovalRequestContent>()
                .Select(r => r.ToolCall.CallId)
                .ToList();

            return Results.Ok(new
            {
                sessionId,
                workspaceFiles = Directory.GetFiles(workspaceDir).Select(Path.GetFileName),
                reply = response.Text,
                pendingApprovals
            });
        });
#pragma warning restore MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.


        /*
         * https://learn.microsoft.com/en-us/agent-framework/concepts/agents/conversations/context-providers?pivots=programming-language-csharp
         * 
         AIContextProvider is the second half of the Context Layer (Layer 2) in the Agent Pipeline—whereas your FileChatHistoryProvider 
        stores raw chat transcripts, an AIContextProvider dynamically injects extra instructions, retrieved RAG documents, 
        user preferences, or context-specific tools right before every LLM call.

        In AdvancedServiceMemoryProvider, the documentation focuses on taking full manual control over message filtering, 
        source stamping, and context merging (InvokingCoreAsync / InvokedCoreAsync) to prevent "memory feedback loops" and 
        keep provider-injected messages isolated from real user messages.

        When you inherit from AIContextProvider, the simple methods (ProvideAIContextAsync / StoreAIContextAsync) hide this 
        plumbing behind the scenes. AdvancedServiceMemoryProvider overrides InvokingCoreAsync and InvokedCoreAsync directly to 
        demonstrate four critical architectural safeguards:

        
        - What AdvancedServiceMemoryProvider Focuses On

        1. Preventing Feedback Loops (AgentRequestMessageSourceType.External):
	        • Without filtering, context.RequestMessages contains both what the user actually typed (External) and messages injected by ChatHistoryProvider or other AIContextProviders.
	        • AdvancedServiceMemoryProvider explicitly filters with .Where(m => m.GetAgentRequestMessageSourceType() == AgentRequestMessageSourceType.External) so it only searches or stores memories based on genuine user input—never re-indexing its own injected memory text over and over.
        2. Stamping Injected Messages (WithAgentRequestMessageSource):
	        • Before injecting retrieved knowledge into the prompt, it tags each message using .WithAgentRequestMessageSource(AgentRequestMessageSourceType.AIContextProvider, GetType().FullName!).
	        • This tells downstream providers and telemetry layers that the message came from a context provider rather than the end user.
        3. Manual Merging (AIContext):
	        • Unlike ProvideAIContextAsync (where the base class automatically appends your returned items), InvokingCoreAsync requires you to explicitly merge Instructions, Messages.Concat(...), and Tools so you don't accidentally overwrite existing prompt context.
        4. Error Guarding (context.InvokeException):
	        • Inside InvokedCoreAsync, it checks if (context.InvokeException is not null) return; so failed LLM calls don't pollute your memory store.

         **/

        //10. Custom AIContextProvider (POST /api/context)
        //curl -X POST "https://localhost:7219/api/context" -H "Content-Type: application/json" -d "{\"prompt\": \"How many days do I have to ask for a refund?.\"}"
        //curl -X POST "https://localhost:7219/api/context" -H "Content-Type: application/json" -d "{\"prompt\": \"How fast is express shipping?.\"}"
        app.MapPost("/api/context", async (
            ChatRequest request,
            [FromKeyedServices("SupportRagBot")] AIAgent agent,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Prompt))
            {
                return Results.BadRequest(new { error = "Prompt is required." });
            }
            var response = await agent.RunAsync(request.Prompt, cancellationToken: cancellationToken);
            return Results.Ok(new
            {
                reply = response.ToString()
            });
        });


        /*
     To run semantic vector memory (ChatHistoryMemoryProvider) 100% locally without needing an /embeddings endpoint on FreeLLMAPI, 
    install SmartComponents.LocalEmbeddings and wrap LocalEmbedder in a lightweight 
    IEmbeddingGenerator<string, Embedding<float>> adapter (producing 384-dimensional vectors).

    This lets your local claude-haiku-5.5 chat model use OnDemandFunctionCalling (Search tool) to recall memories across sessions while all 
    vector embeddings run locally on your CPU.

    dotnet add package SmartComponents.LocalEmbeddings --prerelease
    dotnet add package Microsoft.SemanticKernel.Connectors.InMemory --prerelease

        var web = WebApplication.CreateBuilder(args);
web.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>, LocalOnnxEmbeddingGenerator>();
web.Services.AddSingleton<VectorStore>(sp => new InMemoryVectorStore(new() { EmbeddingGenerator = sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>() }));
web.AddAIAgent("recallBot", (sp, key) => new ChatClientAgent(sp.GetRequiredService<IChatClient>(), new ChatClientAgentOptions { Name = key, AIContextProviders = [sp.GetRequiredService<ChatHistoryMemoryProvider>()] }));

     * */


        app.Run();
    }
}

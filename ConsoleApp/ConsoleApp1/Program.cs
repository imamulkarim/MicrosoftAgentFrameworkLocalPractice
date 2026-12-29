using CommunityToolkit.VectorData.InMemory;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.ComponentModel;
using System.Text.Json;

namespace ConsoleApp1;
//tutorial on that page using Microsoft Foundry, I don't have now Foundry access due to credit limit. what if i want to do this tutorial using Microsoft.Agents.AI.OpenAI . where my pc has FreeLLMAPI app running and which providing a url and key, from their I can use Claude, Gemini. can I do the same code using Microsoft.Agents.AI.OpenAI
//Now I want to implement this feature : https://learn.microsoft.com/en-us/agent-framework/get-started/workflows?pivots=programming-language-csharp
internal class Program
{
    static async Task Main(string[] args)
    {

        // 1. Point to your local FreeLLMAPI URL (ensure it includes /v1 if required by your proxy)
        var options = new OpenAIClientOptions
        {
            Endpoint = new Uri("http://127.0.0.1:31415")
        };
        //dotnet add package Microsoft.Agents.AI.OpenAI --prerelease
        // 2. Pass your FreeLLMAPI key
        var credential = new ApiKeyCredential("freellmapi-bf5b9adeecab008258e92215527e847a17cbbb66bb129f54");

        // 3. Create the OpenAI client and select your model ID (e.g., Claude or Gemini model ID from FreeLLMAPI)
        var client = new OpenAIClient(credential, options);
        var chatClient = client.GetChatClient("claude-haiku-5.5");
        var ichatClient = client.GetChatClient("claude-haiku-5.5").AsIChatClient();
        

        string version = "V13";

        switch (version)
        {
            case "V1":
                await Example1Chat(chatClient);
                break;
            case "V2":
                await Example2Tools(chatClient);
                break;
            case "V3":
                await Example3MultiTurnConversation(chatClient);
                break;
            case "V4":
                await Example4MemoryAndPersistence(chatClient);
                break;
            case "V5":
                await Example5MemoryAndPersistence2(chatClient);
                break;
            case "V6":
                await Example6MemoryAndPersistence3(chatClient);
                break;
            case "V7":
                await Example7WorkFlow(chatClient);
                break;
            case "V8":
                await Example8WorkflowAgentOptionA(chatClient);
                break;
            case "V9":
                await Example9WorkflowAgentOptionB(chatClient);
                break;
            case "V10":
                await Example10Harness(ichatClient);
                break;
            case "V11":
                await Example11AIContextProvider(ichatClient);
                break;
            case "V12":
                await Example12MemoryAndPersistenceWithEmbededFromAI(ichatClient, client);
                break;
            case "V13":
                await Example13MemoryAndPersistenceWithEmbededLocal(ichatClient, client);
                break;
            default:
                Console.WriteLine("Invalid version specified.");
                break;
        }

    }

    private static async Task Example1Chat(ChatClient chatClient)
    {
        // 4. Convert to AIAgent — identical interface to the Foundry tutorial
        AIAgent agent = chatClient.AsAIAgent(
            instructions: "You are a friendly assistant. Keep your answers brief.",
            name: "HelloAgent");

        // 5. Run 
        Console.WriteLine(await agent.RunAsync("What is the largest city in France?"));

        await foreach (var update in agent.RunStreamingAsync("Tell me a one-sentence fun fact."))
        {
            Console.WriteLine(update);
        }
    }

    private static async Task Example2Tools(ChatClient chatClient)
    {
        // 4. Convert to AIAgent — identical interface to the Foundry tutorial
        AIAgent agent = chatClient.AsAIAgent(
            instructions: "You are a friendly assistant. Keep your answers brief.",
            name: "HelloAgent",
            tools: [AIFunctionFactory.Create(GetWeather)]);

        // 5. Run 
        Console.WriteLine(await agent.RunAsync("What is the weather like in Amsterdam?"));
    }

    private static async Task Example3MultiTurnConversation(ChatClient chatClient)
    {
        //https://learn.microsoft.com/en-us/agent-framework/get-started/multi-turn?pivots=programming-language-csharp

        AIAgent agent = chatClient.AsAIAgent(
            instructions: "You are a friendly assistant. Keep your answers brief.",
            name: "ConversationAgent");

        // Create a session to maintain conversation history
        AgentSession session = await agent.CreateSessionAsync();

        // First turn
        Console.WriteLine(await agent.RunAsync("My name is Alice and I love hiking.", session));

        // Second turn — the agent remembers the user's name and hobby
        Console.WriteLine(await agent.RunAsync("What do you remember about me?", session));
    }

    private static async Task Example4MemoryAndPersistence(ChatClient chatClient)
    {
        //https://learn.microsoft.com/en-us/agent-framework/get-started/memory?pivots=programming-language-csharp
        //dotnet add package CommunityToolkit.VectorData.InMemory --prerelease
        //https://github.com/microsoft/agent-framework/blob/main/dotnet/samples/02-agents/Agents/Agent_Step04_3rdPartyChatHistoryStorage/Program.cs

        // Create a vector store to store the chat messages in.
        // Replace this with a vector store implementation of your choice if you want to persist the chat history to disk.
        VectorStore vectorStore = new InMemoryVectorStore();
        
        AIAgent agent = chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                Name = "Joker",
                ChatOptions = new()
                {
                    Instructions = "You are good at telling jokes."
                },
                // Replace with your custom ChatHistoryProvider implementation
                ChatHistoryProvider = new VectorChatHistoryProvider(vectorStore)
            });


        // Create a session to maintain conversation history
        AgentSession session = await agent.CreateSessionAsync();

        // Run the agent with the session that stores chat history in the vector store.
        Console.WriteLine(await agent.RunAsync("Tell me a joke about a pirate.", session));

        // Serialize the session state, so it can be stored for later use.
        // Since the chat history is stored in the vector store, the serialized session
        // only contains the guid that the messages are stored under in the vector store.
        JsonElement serializedSession = await agent.SerializeSessionAsync(session);

        Console.WriteLine("\n--- Serialized session ---\n");
        Console.WriteLine(JsonSerializer.Serialize(serializedSession, new JsonSerializerOptions { WriteIndented = true }));

        // The serialized session can now be saved to a database, file, or any other storage mechanism
        // and loaded again later.

        // Deserialize the session state after loading from storage.
        AgentSession resumedSession = await agent.DeserializeSessionAsync(serializedSession);

        // Run the agent with the session that stores chat history in the vector store a second time.
        Console.WriteLine(await agent.RunAsync("Now tell the same joke in the voice of a pirate, and add some emojis to the joke.", resumedSession));

        // We can access the VectorChatHistoryProvider via the agent's GetService method
        // if we need to read the key under which chat history is stored. The key is stored
        // in the session state, and therefore we need to provide the session when reading it.
        var chatHistoryProvider = agent.GetService<VectorChatHistoryProvider>()!;
        Console.WriteLine($"\nSession is stored in vector store under key: {chatHistoryProvider.GetSessionDbKey(resumedSession)}");

    }

    private static async Task Example5MemoryAndPersistence2(ChatClient chatClient)
    {
        //https://learn.microsoft.com/en-us/agent-framework/get-started/memory?pivots=programming-language-csharp
        //dotnet add package CommunityToolkit.VectorData.InMemory --prerelease

        // Point stateInitializer to the existing history file's GUID (without .json)
        var historyProvider = new ObservableFileHistoryProvider(
            folderPath: "./session_logs",
            init: _ => new ObservableFileHistoryProvider.FileState("8abf205f90d0479d8ccb7b33bd5806bb"));

        AIAgent agent = chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                Name = "Joker",
                ChatOptions = new()
                {
                    Instructions = "You are good at telling jokes."
                },
                // Replace with your custom ChatHistoryProvider implementation
                ChatHistoryProvider = historyProvider
                //new ObservableFileHistoryProvider("./session_logs")
            });


        // 2. On startup: Check if a saved session file exists
        AgentSession session = await agent.CreateSessionAsync();
        Console.WriteLine("Created a new session.\n");

        // Enable when //new ObservableFileHistoryProvider("./session_logs") is used instead of historyProvider
        // TURN 1: Triggers ProvideChatHistoryAsync (0 msgs) -> LLM -> StoreChatHistoryAsync (saves 2 msgs)
        //Console.WriteLine("=== Turn 1 ===");
        //Console.WriteLine("Agent: " + await agent.RunAsync("Hi! Remember the secret code is 4299.", session));

        //// TURN 2: Triggers ProvideChatHistoryAsync (loads 2 msgs) -> LLM -> StoreChatHistoryAsync (saves 2 more msgs)
        //Console.WriteLine("\n=== Turn 2 ===");
        //Console.WriteLine("Agent: " + await agent.RunAsync("What is the secret code?", session));

        // Enable when using historyProvider to load existing history from disk
        // 3. Run the agent — ProvideChatHistoryAsync automatically loads prior messages using the restored key
        Console.Write("You: ");
        
        Console.WriteLine($"Agent: {await agent.RunAsync("What were we talking about?", session)}\n");

    }

    private static async Task Example6MemoryAndPersistence3(ChatClient chatClient)
    {
        //https://learn.microsoft.com/en-us/agent-framework/get-started/memory?pivots=programming-language-csharp
        //dotnet add package CommunityToolkit.VectorData.InMemory --prerelease

        const string SessionStateFile = "./session_logs/active_session.json";

        AIAgent agent = chatClient.AsAIAgent(
            options: new ChatClientAgentOptions
            {
                Name = "Joker",
                ChatOptions = new()
                {
                    Instructions = "You are good at telling jokes."
                },
                // Replace with your custom ChatHistoryProvider implementation
                ChatHistoryProvider = new FileChatHistoryProvider("./session_logs")
            });


        // 2. On startup: Check if a saved session file exists
        AgentSession session;
        if (File.Exists(SessionStateFile))
        {
            string savedJson = await File.ReadAllTextAsync(SessionStateFile);
            using JsonDocument doc = JsonDocument.Parse(savedJson);

            // Restore the session (which recovers the SessionDbKey inside StateBag)
            session = await agent.DeserializeSessionAsync(doc.RootElement);
            Console.WriteLine("Resumed existing session from disk.\n");


            // 3. Run the agent — ProvideChatHistoryAsync automatically loads prior messages using the restored key
            Console.Write("You: ");
            string prompt = "What were we talking about?";
            Console.WriteLine($"Agent: {await agent.RunAsync(prompt, session)}\n");

        }
        else
        {
            // Start a brand-new session if none exists
            session = await agent.CreateSessionAsync();
            Console.WriteLine("Created a new session.\n");

            // TURN 1: Triggers ProvideChatHistoryAsync (0 msgs) -> LLM -> StoreChatHistoryAsync (saves 2 msgs)
            Console.WriteLine("=== Turn 1 ===");
            Console.WriteLine("Agent: " + await agent.RunAsync("Hi! Remember the secret code is 4299.", session));

            // TURN 2: Triggers ProvideChatHistoryAsync (loads 2 msgs) -> LLM -> StoreChatHistoryAsync (saves 2 more msgs)
            Console.WriteLine("\n=== Turn 2 ===");
            Console.WriteLine("Agent: " + await agent.RunAsync("What is the secret code?", session));
        }

        // 4. Before exiting: Serialize the updated session state back to disk
        JsonElement serializedSession = await agent.SerializeSessionAsync(session);
        await File.WriteAllTextAsync(SessionStateFile, serializedSession.GetRawText());
        Console.WriteLine("Session state saved. Restart the app to continue this conversation.");


    }

    private static async Task Example7WorkFlow(ChatClient chatClient)
    {
        //https://learn.microsoft.com/en-us/agent-framework/get-started/workflows?pivots=programming-language-csharp
        //dotnet add package Microsoft.Agents.AI.Workflows --prerelease
        //https://github.com/microsoft/agent-framework/blob/main/dotnet/samples/01-get-started/05_first_workflow.cs


        // Create the executors
        Func<string, string> uppercaseFunc = s => s.ToUpperInvariant();
        var uppercase = uppercaseFunc.BindAsExecutor("UppercaseExecutor");
        //Microsoft.Agents.AI.Workflows that wraps a standard C# delegate (Func<TInput, TOutput>) into a workflow node (Executor) named "UppercaseExecutor".
        //It saves you from having to write a full boilerplate class inheriting from Executor<TInput, TOutput> whenever a workflow step is just a simple function.


        ReverseTextExecutor reverse = new();

        // Build the workflow by connecting executors sequentially
        WorkflowBuilder builder = new(uppercase);
        builder.AddEdge(uppercase, reverse).WithOutputFrom(reverse);
        var workflow = builder.Build();

        // Execute the workflow with input data
        await using Run run = await InProcessExecution.RunAsync(workflow, "Hello, World!");
        foreach (WorkflowEvent evt in run.NewEvents)
        {
            if (evt is ExecutorCompletedEvent executorComplete)
            {
                Console.WriteLine($"{executorComplete.ExecutorId}: {executorComplete.Data}");
            }
        }

    }

    private static async Task Example8WorkflowAgentOptionA(ChatClient chatClient)
    {
        //https://learn.microsoft.com/en-us/agent-framework/get-started/workflows?pivots=programming-language-csharp
        //dotnet add package Microsoft.Agents.AI.Workflows --prerelease

        AIAgent writerAgent = chatClient.AsAIAgent(
    instructions: "Write a 2-sentence story about the given topic.",
    name: "WriterAgent");

        AIAgent translatorAgent = chatClient.AsAIAgent(
            instructions: "Translate the incoming text into pirate slang.",
            name: "PirateTranslator");

        // Pass AIAgents directly into WorkflowBuilder
        var workflow = new WorkflowBuilder(writerAgent)
            .AddEdge(writerAgent, translatorAgent)
            .WithOutputFrom(translatorAgent)
            .Build();

        await using Run run = await InProcessExecution.RunAsync(
            workflow,
            new Microsoft.Extensions.AI.ChatMessage(ChatRole.User, "A cat who lost its bow"));

        foreach (WorkflowEvent evt in run.NewEvents)
        {
            if (evt is WorkflowOutputEvent output)
            {
                Console.WriteLine(output.Data);
            }
        }

    }

    private static async Task Example9WorkflowAgentOptionB(ChatClient chatClient)
    {
        //https://learn.microsoft.com/en-us/agent-framework/get-started/workflows?pivots=programming-language-csharp
        //dotnet add package Microsoft.Agents.AI.Workflows --prerelease

        // view comparison of Option A vs Option B in the docs: ./WorkFlow.md

        AIAgent writerAgent = chatClient.AsAIAgent(
        instructions: "Write a 2-sentence story about the given topic.",
        name: "WriterAgent");

        AIAgent translatorAgent = chatClient.AsAIAgent(
            instructions: "Translate the incoming text into pirate slang.",
            name: "PirateTranslator");

        // Wrap both agents as clean string -> string workflow steps
        Func<string, CancellationToken, ValueTask<string>> writerStep = async (prompt, ct) =>
            (await writerAgent.RunAsync(prompt, cancellationToken: ct)).ToString();

        Func<string, CancellationToken, ValueTask<string>> translatorStep = async (story, ct) =>
            (await translatorAgent.RunAsync(story, cancellationToken: ct)).ToString();

        ExecutorBinding writerNode = writerStep.BindAsExecutor("WriterStep");
        ExecutorBinding translatorNode = translatorStep.BindAsExecutor("TranslatorStep");

        // Start node (writerNode) now matches the source of AddEdge(writerNode, translatorNode)
        var workflow = new WorkflowBuilder(writerNode)
            .AddEdge(writerNode, translatorNode)
            .WithOutputFrom(translatorNode)
            .Build();

        // Pass a plain string matching writerNode's input type
        await using Run run = await InProcessExecution.RunAsync(
            workflow,
            "A cat who lost its bow");

        foreach (WorkflowEvent evt in run.NewEvents)
        {
            if (evt is WorkflowOutputEvent output)
            {
                Console.WriteLine(output.Data);
                Console.WriteLine("***************************");
            }
        }

    }

    private static async Task Example10Harness(IChatClient ichatClient)
    {
        //https://learn.microsoft.com/en-us/agent-framework/get-started/workflows?pivots=programming-language-csharp
        //dotnet add package Microsoft.Agents.AI.Harness --prerelease
        //dotnet add package Microsoft.Extensions.AI --prerelease


        // 1. Create a sandboxed workspace folder with a sample buggy file to inspect
        string workspaceDir = Path.Combine(AppContext.BaseDirectory, "agent_workspace");
        Directory.CreateDirectory(workspaceDir);
        await File.WriteAllTextAsync(
            Path.Combine(workspaceDir, "UserService.cs"),
            """
            public class UserService {
                public string GetUserSql(string id) => "SELECT * FROM Users WHERE Id = '" + id + "'";
            }
            """);

        // 2. Connect to your local FreeLLMAPI endpoint

        // 3. Configure HarnessAgent with real workspace file access + read-only auto-approval
#pragma warning disable MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        AIAgent codingAgent = ichatClient.AsHarnessAgent(new HarnessAgentOptions
        {
            Name = "CodeAgent",
            DisableWebSearch = true,
            FileAccessStore = new FileSystemAgentFileStore(workspaceDir),
            ToolApprovalAgentOptions = new ToolApprovalAgentOptions
            {
                // Let the agent read/list workspace files freely, but pause for approval on writes
                AutoApprovalRules = [FileAccessProvider.ReadOnlyToolsAutoApprovalRule]
            },
            ChatOptions = new ChatOptions
            {
                Instructions = """
            You are an autonomous C# coding assistant working inside the workspace directory.
            1. In 'plan' mode: inspect existing files, add tasks to your todo list, and present a clear plan.
            2. Once the user approves, switch to 'execute' mode, fix the files on disk, and verify your changes.
            """,
                Tools = [AIFunctionFactory.Create(RunDotnetBuildCheck)]
            }
        });
#pragma warning restore MAAI001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.


        AgentSession session = await codingAgent.CreateSessionAsync();
        Console.WriteLine($"Workspace: {workspaceDir}");
        Console.WriteLine("Agent ready (starts in PLAN mode). Type 'exit' to quit.\n");

        // 4. Interactive coding-agent loop with human-in-the-loop approval handling
        while (true)
        {
            Console.Write("You > ");
            string? input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input) || input.Equals("exit", StringComparison.OrdinalIgnoreCase))
                break;

            AgentResponse response = await codingAgent.RunAsync(input, session);

            // Handle any pending write/tool approval requests (just like Claude Code / Copilot prompts)
            while (response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().Any())
            {
                var approvalMessages = response.Messages
                    .SelectMany(m => m.Contents)
                    .OfType<ToolApprovalRequestContent>()
                    .Select(req =>
                    {
                        Console.Write($"\n[Approval Required] Allow tool '{req.ToolCall.CallId}'? (y/n): ");
                        bool approved = Console.ReadLine()?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true;
                        return new Microsoft.Extensions.AI.ChatMessage(ChatRole.User, [req.CreateResponse(approved)]);
                    })
                    .ToList();

                response = await codingAgent.RunAsync(approvalMessages, session);
            }

            Console.WriteLine($"\nAgent > {response.Text}\n");
        }

    }

    private static async Task Example11AIContextProvider(IChatClient ichatClient)
    {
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

        // 1. Create a sample local knowledge base folder with .md / .txt docs
        string kbFolder = Path.Combine(AppContext.BaseDirectory, "knowledge_base");
        Directory.CreateDirectory(kbFolder);
        await File.WriteAllTextAsync(Path.Combine(kbFolder, "refund-policy.md"),
            "# Refund Policy\nCustomers can request a full refund within 30 days of purchase if usage is under 10 hours.");
        await File.WriteAllTextAsync(Path.Combine(kbFolder, "shipping-faq.txt"),
            "Shipping SLA: Standard delivery takes 3-5 business days. Express delivery takes 24 hours.");

        // 2. Setup your FreeLLMAPI client and attach the LocalFileRagContextProvider

        AIAgent ragAgent = ichatClient.AsAIAgent(new ChatClientAgentOptions
        {
            Name = "SupportRagBot",
            ChatOptions = new() { Instructions = "Answer user questions using only the provided knowledge base context when available. when no relevant information is found, respond with 'I don't have information about that.'" },
            AIContextProviders = [new LocalFileRagContextProvider(kbFolder)]
        });

        AgentSession session = await ragAgent.CreateSessionAsync();

        // 3. Ask questions — LocalFileRagContextProvider automatically finds matching .md/.txt snippets
        Console.WriteLine(await ragAgent.RunAsync("How many days do I have to ask for a refund?", session));
        Console.WriteLine("****************************");
        Console.WriteLine(await ragAgent.RunAsync("How fast is express shipping?", session));
        Console.WriteLine("****************************");
        Console.WriteLine(await ragAgent.RunAsync("Write a 2-sentence story about the given topic: Bangladesh", session));



    }

    private static async Task Example12MemoryAndPersistenceWithEmbededFromAI(IChatClient chatClient, OpenAIClient client)
    {
        //https://learn.microsoft.com/en-us/agent-framework/concepts/agents/conversations/chat-history-memory-provider?pivots=programming-language-csharp
        //dotnet add package CommunityToolkit.VectorData.InMemory --prerelease

        // Create a vector store to store the chat messages in.
        // Replace this with a vector store implementation of your choice if you want to persist the chat history to disk.
        //VectorStore vectorStore = new InMemoryVectorStore();
        var vectorStore = new InMemoryVectorStore(new() { EmbeddingGenerator = client.GetEmbeddingClient("text-embedding-3-small").AsIEmbeddingGenerator() });

        var memProvider = new ChatHistoryMemoryProvider(vectorStore, "user_notes", 1536,
    _ => new(storageScope: new() { UserId = "u1", SessionId = Guid.NewGuid().ToString() }, searchScope: new() { UserId = "u1" }),
    new() { SearchTime = ChatHistoryMemoryProviderOptions.SearchBehavior.OnDemandFunctionCalling });
        var bot = client.GetChatClient("claude-haiku-5.5").AsAIAgent(new ChatClientAgentOptions { AIContextProviders = [memProvider] });

        // explore in future

        //AIAgent agent = chatClient.AsAIAgent(
        //    options: new ChatClientAgentOptions
        //    {
        //        Name = "Joker",
        //        ChatOptions = new()
        //        {
        //            Instructions = "You are good at telling jokes."
        //        },
        //        // Replace with your custom ChatHistoryProvider implementation
        //        ChatHistoryProvider = new VectorChatHistoryProvider(vectorStore)
        //    });
        

    }

    /*
     To run semantic vector memory (ChatHistoryMemoryProvider) 100% locally without needing an /embeddings endpoint on FreeLLMAPI, 
    install SmartComponents.LocalEmbeddings and wrap LocalEmbedder in a lightweight 
    IEmbeddingGenerator<string, Embedding<float>> adapter (producing 384-dimensional vectors).

    This lets your local claude-haiku-5.5 chat model use OnDemandFunctionCalling (Search tool) to recall memories across sessions while all 
    vector embeddings run locally on your CPU.

    dotnet add package SmartComponents.LocalEmbeddings --prerelease
    dotnet add package Microsoft.SemanticKernel.Connectors.InMemory --prerelease

     * */

    private static async Task Example13MemoryAndPersistenceWithEmbededLocal(IChatClient chatClient, OpenAIClient client)
    {
        //https://learn.microsoft.com/en-us/agent-framework/concepts/agents/conversations/chat-history-memory-provider?pivots=programming-language-csharp
        //dotnet add package SmartComponents.LocalEmbeddings --prerelease
        //dotnet add package Microsoft.SemanticKernel.Connectors.InMemory--prerelease

            var vecDb = new InMemoryVectorStore(new InMemoryVectorStoreOptions { EmbeddingGenerator = new LocalOnnxEmbeddingGenerator() });
        var memProvider = new ChatHistoryMemoryProvider(vecDb, "user_facts", 384,
            _ => new(storageScope: new() { UserId = "dev-1", SessionId = Guid.NewGuid().ToString() }, searchScope: new() { UserId = "dev-1" }),
            new() { SearchTime = ChatHistoryMemoryProviderOptions.SearchBehavior.OnDemandFunctionCalling });
        
        var bot = client.GetChatClient("claude-haiku-5.5").AsIChatClient().AsAIAgent(new ChatClientAgentOptions { AIContextProviders = [memProvider] });

        while (true)
        {
            Console.Write("You > ");
            string? input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input) || input.Equals("exit", StringComparison.OrdinalIgnoreCase))
                break;
            AgentResponse response = await bot.RunAsync(input);
            
            Console.WriteLine($"\nAgent > {response.Text}\n");
        }

    }


    /*.
     * https://learn.microsoft.com/en-us/agent-framework/concepts/agents/middleware/?pivots=programming-language-csharp
     Middleware is the final missing piece of the 3-layer Agent Pipeline we covered earlier—just like ASP.NET Core request middleware, 
    it lets you intercept, log, block, or modify inputs and outputs at three distinct checkpoints without touching your agent's core 
    instructions or tool code.

    IChatClient rawLlm = new OpenAIClient(new ApiKeyCredential("your-key"), new OpenAIClientOptions { Endpoint = new Uri("http://127.0.0") })
    .GetChatClient("claude-haiku-5.5").AsIChatClient()
    .AsBuilder().Use(getResponseFunc: LogModelCall, getStreamingResponseFunc: null).Build();

AIAgent guardedBot = rawLlm.AsAIAgent(instructions: "Use tools when asked.", tools: [AIFunctionFactory.Create(CheckStock)])
    .AsBuilder().Use(runFunc: BlockBannedWords, runStreamingFunc: null).Use(AuditToolCall).Build();

    
Middleware Type	How You Register It	Practical Use Case in Your Code
1. Agent Run Middleware 	    agent.AsBuilder().Use(runFunc, runStreamingFunc).Build()	Guardrails & Timing: Block prompts containing sensitive words before hitting FreeLLMAPI, or measure total end-to-end turn latency (works even on your A2AAgent).
2. Function Calling Middleware	agent.AsBuilder().Use(functionMiddleware).Build()	        Tool Auditing & Rate Limiting: Log which C# tool (LookupOrderStatus or GetWeather) the model called, inspect its arguments, or block unauthorized tool parameters.
3. IChatClient Middleware	    chatClient.AsBuilder().Use(chatFunc, streamFunc).Build()	Token & Loop Monitoring: Count how many raw HTTP round-trips are sent to FreeLLMAPI (especially useful when a single RunAsync triggers a 3-step tool loop).

     */

    [Description("Get the weather for a given location.")]
static string GetWeather([Description("The location to get the weather for.")] string location)
    => $"The weather in {location} is cloudy with a high of 15°C.";


    [Description("Runs a simulated build & security check on the workspace files.")]
    static string RunDotnetBuildCheck() => "Build succeeded with 0 warnings and 0 errors.";
}



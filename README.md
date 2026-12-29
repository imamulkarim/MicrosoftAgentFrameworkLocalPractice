# Microsoft Agent Framework (C#) — Local Practice Lab (Console & Minimal API)

A hands-on C# learning repository demonstrating the **Microsoft Agent Framework** (`Microsoft.Agents.AI`) running locally against an OpenAI-compatible proxy (**FreeLLMAPI**) instead of Azure AI Foundry.

The solution covers both a **Console Application** and an **ASP.NET Core Minimal API** implementing core agent patterns: basic chat & streaming, C# function tools, file-backed session history, semantic vector memory (offline ONNX embeddings), RAG context providers, multi-step workflows, `HarnessAgent` autonomous workspace coding, middleware, and the Agent-to-Agent (A2A) protocol.

---

## 1. Prerequisites & Local LLM Setup

### Requirements
* **.NET 10 SDK** (or .NET 8/9+)
* **FreeLLMAPI** running locally (default endpoint: `http://127.0.0.1:31415/v1`) providing access to models such as `claude-haiku-5.5` or `gemini-2.5-pro`.

### NuGet Packages
```bash
# Core OpenAI-compatible Agent Framework provider
dotnet add package Microsoft.Agents.AI.OpenAI --prerelease

# Workflows & Graph Execution
dotnet add package Microsoft.Agents.AI.Workflows --prerelease

# ASP.NET Core Hosting & A2A Protocol
dotnet add package Microsoft.Agents.AI.Hosting --prerelease
dotnet add package Microsoft.Agents.AI.Hosting.A2A.AspNetCore --prerelease

# Autonomous Coding / Task Runtime (HarnessAgent)
dotnet add package Microsoft.Agents.AI.Harness --prerelease

# Offline Local Embeddings & In-Memory Vector Store (384-dim ONNX)
dotnet add package SmartComponents.LocalEmbeddings
dotnet add package Microsoft.SemanticKernel.Connectors.InMemory --prerelease
```

### Connecting to FreeLLMAPI (Replacing `AIProjectClient`)
Instead of connecting to Microsoft Foundry with `AIProjectClient`, initialize a standard `OpenAIClient` pointed at your local proxy URL and convert it to `IChatClient` or `AIAgent`:

```csharp
var options = new OpenAIClientOptions
{
    Endpoint = new Uri("http://127.0.0.1:31415/v1")
};

var openAiClient = new OpenAIClient(
    new ApiKeyCredential("your-freellmapi-key"),
    options);

// For direct console usage:
AIAgent agent = openAiClient
    .GetChatClient("claude-haiku-5.5")
    .AsAIAgent(instructions: "You are a friendly assistant.", name: "HelloAgent");

// For Dependency Injection & HarnessAgent:
IChatClient chatClient = openAiClient
    .GetChatClient("claude-haiku-5.5")
    .AsIChatClient();
```

> **Security Tip:** Keep API keys in `dotnet user-secrets` or environment variables (`appsettings.Development.json`) rather than committing them to source control.

---

## 2. Architecture Overview: The 3-Layer Agent Pipeline

Every `agent.RunAsync(prompt, session)` call passes through three layers:

```text
  agent.RunAsync("Hello", session)
         │
         ▼
┌─────────────────────────────────────────────────────────────────────────┐
│ LAYER 1: Agent Middleware (.AsBuilder().Use(...))                       │
│   └── Outer logging, timing, prompt guardrails, response overrides      │
├─────────────────────────────────────────────────────────────────────────┤
│ LAYER 2: Context Layer                                                  │
│   ├── ChatHistoryProvider  -> FileChatHistoryProvider (./chat_history)  │
│   └── AIContextProviders   -> LocalFileRagContextProvider / VectorStore │
├─────────────────────────────────────────────────────────────────────────┤
│ LAYER 3: Chat Client Layer (IChatClient)                                │
│   ├── FunctionInvocation   -> Executes [Description] C# tools           │
│   ├── ChatClient Middleware -> Per-LLM-call logging & token tracking    │
│   └── OpenAIClient         -> HTTP POST to http://127.0.0.1:31415/v1    │
└─────────────────────────────────────────────────────────────────────────┘
```

---

## 3. Console App Modules & Concepts

| Feature | Key Classes / Methods | What It Demonstrates |
| :--- | :--- | :--- |
| **Basic Chat & Streaming** | `agent.RunAsync(...)`, `agent.RunStreamingAsync(...)` | Synchronous and incremental token streaming responses. |
| **C# Function Tools** | `AIFunctionFactory.Create(...)`, `[Description]` | Automatic tool schema generation and multi-tool execution loops (`GetWeather`, `LookupOrderStatus`). |
| **In-Memory Session** | `agent.CreateSessionAsync()` | Multi-turn conversation state tracked via `AgentSession`. |
| **Disk Chat History** | `FileChatHistoryProvider : ChatHistoryProvider` | Overrides `ProvideChatHistoryAsync` & `StoreChatHistoryAsync` using `AIJsonUtilities.DefaultOptions` to persist `./chat_history/{guid}.json`. |
| **App Restart Resume** | `agent.SerializeSessionAsync(session)`, `DeserializeSessionAsync` | Saves `{"stateBag": ...}` to `./active_session.json` (kept separate from the message array file `./chat_history/{guid}.json`). |
| **Local File RAG** | `LocalFileRagContextProvider : AIContextProvider` | Overrides `InvokingCoreAsync`, filters to `AgentRequestMessageSourceType.External` to prevent feedback loops, and injects `.md`/`.txt` matches. |
| **Semantic Vector Memory** | `ChatHistoryMemoryProvider`, `LocalOnnxEmbeddingGenerator` | Uses `SmartComponents.LocalEmbeddings` (**384 dimensions**) + `InMemoryVectorStore` with `OnDemandFunctionCalling` (`Search` tool) for cross-session recall. |
| **Workflows** | `WorkflowBuilder`, `.BindAsExecutor(...)`, `InProcessExecution` | Chains pure C# functions (`Func<TIn, TOut>`), async delegates, and `AIAgent` steps sequentially. |
| **Autonomous Coding Runtime** | `chatClient.AsHarnessAgent(...)`, `FileSystemAgentFileStore` | Plan-then-execute mode (`AgentModeProvider`), internal to-do lists (`TodoProvider`), sandboxed file read/write, and `ToolApprovalRequestContent` `[y/n]` prompts. |
| **Pipeline Middleware** | `.AsBuilder().Use(...)` | Intercepts outer agent runs, individual C# tool invocations, and inner `IChatClient` round-trips. |

---

## 4. ASP.NET Core Minimal API Endpoints

The Web API project registers `IChatClient` and agents in Dependency Injection (`builder.AddChatClientAgent` / `builder.AddAIAgent`) and exposes each pattern as a dedicated route:

| Method & Route | Feature Demonstrated | Key API / Implementation Detail |
| :--- | :--- | :--- |
| **`POST /api/basic`** | Basic Hosted Agent | Resolves `[FromKeyedServices("basicBot")] AIAgent` and runs a single prompt. |
| **`GET /api/stream?prompt=...`** | Server-Sent Events (SSE) | Streams `agent.RunStreamingAsync(...)` chunks over `text/event-stream`. |
| **`POST /api/tools`** | Hosted Tool Agent | Uses `builder.AddAIAgent(...)` factory to attach `AIFunctionFactory.Create(...)` tools. |
| **`POST /api/models/{tier}`** | Multi-Model Keyed Routing | Uses `AddKeyedSingleton("fast-model", ...)` & `chatClientServiceKey` to route between Claude and Gemini. |
| **`POST /api/session/{sessionId}`** | Server Session Store | Uses `.WithInMemorySessionStore(...)` and `AgentSessionStore` with `new AgentSessionStoreKey(isolationKey: null, sessionId)`. |
| **`POST /api/file-memory/{conversationId}`** | Per-Conversation Disk Persistence | Binds `{conversationId}` via `AsyncLocal<string?>` inside `FileChatHistoryProvider` so logs survive server restarts. |
| **`POST /api/semantic-memory/{userId}`** | Cross-Session Vector Recall | Uses `ChatHistoryMemoryProvider` + 384-dim local ONNX embeddings scoped by `userId`. |
| **`POST /api/workflow`** | Hosted Multi-Agent Workflow | Chains agents via `AgentWorkflowBuilder.BuildSequential(...)` and exposes the graph as a single agent via `.AddAsAIAgent()`. |
| **`POST /api/coder/{sessionId}`** | Autonomous Workspace Agent | Hosts `HarnessAgent` with `FileSystemAgentFileStore` and `AutoApprovalRules` to write files in `api_workspace/`. |
| **`POST /a2a/pirate/message:send`** | A2A HTTP+JSON Protocol | Exposes the agent via `.AddA2AServer()` and `app.MapA2AHttpJson(...)` for cross-agent discovery and messaging. |

---

## 5. Quick API Test Examples (`.http`)

Create a `requests.http` file in your Web API project to test endpoints directly from Visual Studio:

```http
@host = https://localhost:7219

### 1. Basic Chat
POST {{host}}/api/basic
Content-Type: application/json

{
  "prompt": "Explain dependency injection in one sentence."
}

### 2. Agent with C# Tools
POST {{host}}/api/tools
Content-Type: application/json

{
  "prompt": "Check order ORD-1042 and tell me the weather in Dhaka."
}

### 3. Persistent File Memory (Survives Server Restarts)
POST {{host}}/api/file-memory/project-alpha
Content-Type: application/json

{
  "prompt": "Remember that our release code is 4299."
}

### 4. Hosted Sequential Workflow
POST {{host}}/api/workflow
Content-Type: application/json

{
  "prompt": "A white fluffy cat wearing a pink bow."
}

### 5. A2A Protocol Message Send
POST {{host}}/a2a/pirate/message:send
Content-Type: application/json

{
  "message": {
    "role": "user",
    "messageId": "msg-001",
    "parts": [
      {
        "text": "Ahoy! Give me a one-sentence pirate greeting."
      }
    ]
  }
}
```

---

## 6. Important Gotchas & Lessons Learned

1. **Session State File vs. Chat History File:**
   * `agent.SerializeSessionAsync(session)` produces a **JSON object** (`{"stateBag":{...}}`).
   * `FileChatHistoryProvider` produces a **JSON array** (`[{"role":"user",...}]`).
   * Always save them to **two separate paths** (e.g., `./active_session.json` vs. `./chat_history/{guid}.json`). Passing a JSON array into `DeserializeSessionAsync` throws `The serialized session state must be a JSON object`.
2. **Triggering `StateBag` Initialization:**
   * `ProviderSessionState<T>` only writes into `session.StateBag` when `GetOrInitializeState(session)` is called (either during `agent.RunAsync(..., session)` or explicitly). Calling `SerializeSessionAsync` on an unused session outputs `{"stateBag":{}}`.
3. **Always Pass `AIJsonUtilities.DefaultOptions`:**
   * When serializing or deserializing `List<ChatMessage>`, always pass `AIJsonUtilities.DefaultOptions` so polymorphic `AIContent` items (text, tool calls, tool results) round-trip cleanly.
4. **Embedding Dimensions Must Match:**
   * `SmartComponents.LocalEmbeddings` (`bge-micro-v2`) outputs **384** floats. Always pass `vectorDimensions: 384` to `ChatHistoryMemoryProvider`.
5. **A2A Message-Only vs. Task Mode:**
   * `AddA2AServer()` runs in **message-only mode** by default (`message:send` and `message:stream`). Calling `/tasks/{id}` returns `400 UNSUPPORTED_OPERATION` unless a task store is configured.
6. **Non-Interactive File Writes in `HarnessAgent` Web APIs:**
   * By default, `HarnessAgent` pauses for human approval (`ToolApprovalRequestContent`) before writing files. In a Minimal API, configure `ToolApprovalAgentOptions.AutoApprovalRules` for your sandboxed `FileAccessStore` directory so HTTP requests complete without hanging.

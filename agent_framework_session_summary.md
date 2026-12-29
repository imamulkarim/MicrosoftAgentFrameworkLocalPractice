# Microsoft Agent Framework (C#) — Session Summary

Here is a complete, structured summary of everything covered and built in this session so you can paste it into a new chat and pick up right where you left off.

---

### 1. Environment & Core Setup (Local FreeLLMAPI Replacement for Foundry)
* **Goal:** Follow the C# Microsoft Agent Framework documentation without Azure Foundry credits by routing `Microsoft.Agents.AI.OpenAI` to your local **FreeLLMAPI** proxy (`http://127.0.0.1:31415/v1`).
* **Core Pattern:** Use `OpenAIClient` with `ApiKeyCredential` and `OpenAIClientOptions { Endpoint = new Uri("http://127.0.0.1:31415/v1") }`, call `.GetChatClient("claude-haiku-5.5")` (or `.AsIChatClient()` for DI/Harness), and convert via `.AsAIAgent(...)`.
* **Key Packages Used:**
  * `Microsoft.Agents.AI.OpenAI --prerelease`
  * `Microsoft.Agents.AI.Workflows --prerelease`
  * `Microsoft.Agents.AI.Hosting --prerelease`
  * `Microsoft.Agents.AI.Hosting.A2A.AspNetCore --prerelease`
  * `Microsoft.Agents.AI.Harness --prerelease`
  * `SmartComponents.LocalEmbeddings` + `Microsoft.SemanticKernel.Connectors.InMemory --prerelease`

---

### 2. Core Features & Patterns Implemented

#### A. Basic Agent & Tools (Steps 1–2)
* Executed `agent.RunAsync(...)` and `agent.RunStreamingAsync(...)`.
* Registered local C# functions (`GetWeather`, `LookupOrderStatus`) decorated with `[Description]` using `AIFunctionFactory.Create(...)`.

#### B. Session Memory & Custom Disk Persistence (Step 4)
* **Built-in Sessions:** Created `AgentSession` via `await agent.CreateSessionAsync()` and passed it into every `agent.RunAsync(prompt, session)` call.
* **Custom `FileChatHistoryProvider`:** Subclassed `ChatHistoryProvider` using `ProviderSessionState<StoreState>` and `AIJsonUtilities.DefaultOptions` to automatically load (`ProvideChatHistoryAsync`) and save (`StoreChatHistoryAsync`) `List<ChatMessage>` transcripts to `./chat_history/{guid}.json`.
* **Session Serialization Across App Restarts:**
  * Keep the session state file (`./active_session.json`, root JSON object `{"stateBag": ...}`) **separate** from the message array files (`./chat_history/{guid}.json`, root JSON array `[...]`).
  * `GetOrInitializeState(session)` must run (via a turn or explicit call) before `agent.SerializeSessionAsync(session)` so `StateBag` is populated.
  * For Minimal APIs, used `AsyncLocal<string?>` inside `stateInitializer` to bind per-request `{conversationId}` routes to separate JSON files on disk.

#### C. Multi-Step Workflows (Step 5)
* **Functional & Class Executors:** Wrapped delegates using `.BindAsExecutor("StepId")` (for sync `Func<TIn, TOut>` or async `Func<TIn, CancellationToken, ValueTask<TOut>>`) or subclassed `Executor<TIn, TOut>`.
* **Option A vs. Option B:**
  * **Option A (`AgentWorkflowBuilder.BuildSequential` / raw `AIAgent` nodes):** Passes `ChatMessage` streams directly and accumulates thread history.
  * **Option B (`BindAsExecutor` string wrappers):** Isolates each step, allows custom prompt shaping between steps, and mixes seamlessly with plain C# code steps.

#### D. ASP.NET Core Minimal API Hosting & A2A Protocol (Step 7)
* Registered `IChatClient` in DI (`AddSingleton` or `AddKeyedSingleton` for multi-model routing like `"fast-model"` vs. `"smart-model"`).
* Built Minimal API endpoints for:
  * Basic chat (`POST /api/basic`) and SSE streaming (`GET /api/stream`)
  * Tool-equipped agents via `builder.AddAIAgent(...)` (`POST /api/tools`)
  * Server-managed sessions via `.WithInMemorySessionStore(...)` and `AgentSessionStore` using `new AgentSessionStoreKey(isolationKey: null, sessionId)` (`POST /api/session/{sessionId}`)
  * Hosted sequential workflows exposed as agents via `builder.AddWorkflow(...).AddAsAIAgent()` (`POST /api/workflow`)
  * **A2A Protocol (`AddA2AServer` + `MapA2AHttpJson`):** Learned that `AddA2AServer()` defaults to **message-only mode** (`POST /a2a/pirate/message:send` and `:stream`), so calling `/tasks/{id}` returns `400 UNSUPPORTED_OPERATION` unless a task store is configured.

#### E. `HarnessAgent` (Coding / Task Runtime)
* Created via `chatClient.AsHarnessAgent(new HarnessAgentOptions { ... })` with built-in **TodoProvider**, **AgentModeProvider** (`plan` -> `execute`), **FileMemoryProvider** (`agent-file-memory/`), and optional **FileAccessStore** (`FileSystemAgentFileStore`).
* Learned how `ToolApprovalRequestContent` handles human-in-the-loop `[y/n]` approvals in console apps, and how `AutoApprovalRules` (or `DisableFileMemory = true`) configures non-interactive file writes inside a sandboxed workspace folder in Minimal APIs.

#### F. Advanced Context Providers, Semantic Vector Memory & Middleware
* **Agent Pipeline Architecture (3 Layers):**
  1. *Layer 1:* Agent Run Middleware (`agent.AsBuilder().Use(...)`)
  2. *Layer 2:* Context Layer (`ChatHistoryProvider` + `AIContextProviders`)
  3. *Layer 3:* Chat Client Layer (`FunctionInvocation` tool loop + `IChatClient` middleware + `OpenAIClient`)
* **Custom `AIContextProvider` (`LocalFileRagContextProvider`):** Filtered strictly to `AgentRequestMessageSourceType.External` and stamped injected RAG messages with `WithAgentRequestMessageSource(...)` to prevent memory feedback loops.
* **Semantic Vector Memory (`ChatHistoryMemoryProvider`):** Paired `SmartComponents.LocalEmbeddings` (`LocalOnnxEmbeddingGenerator`, **384 dimensions**) with `InMemoryVectorStore`, scoping `storageScope` to `{ UserId, SessionId }` and `searchScope` to `{ UserId }` with `SearchTime = OnDemandFunctionCalling`.
* **Middleware:** Covered Agent Run Middleware (`runFunc` / `runStreamingFunc`), Function Calling Middleware (`FunctionInvocationContext`, including `Terminate`), and `IChatClient` Middleware.

---

### 3. Suggested Next Steps for Your New Session
You can paste this summary into a new chat and continue with any of these topics:

1. **Capstone Minimal API Project:** Combine FreeLLMAPI + `FileChatHistoryProvider` + `ChatHistoryMemoryProvider` (384-dim local ONNX) + Tools + Middleware into one clean, modular ASP.NET Core project.
2. **Persistent Vector Database:** Replace `InMemoryVectorStore` with SQLite or Qdrant so semantic embeddings survive server restarts.
3. **Custom `AgentSkillsProvider` (`SKILL.md`):** Give `HarnessAgent` reusable skill folders and scripts.
4. **OpenTelemetry & Observability:** Wire tracing and metrics into your agent middleware pipeline.

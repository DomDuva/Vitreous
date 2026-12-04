# VitreousAgent.1

A chat assistant on [Microsoft Agent Framework](https://learn.microsoft.com/agent-framework/) whose tools are [Vitreous](https://domduva.github.io/Vitreous/) commands and queries. It manages a to-do list: the model reads and changes it only through the tools, and you approve every change before it runs.

## Layout

```text
src/VitreousAgent.1/
  Program.cs                  service registration: handlers, agent tools, budgets, the model
  Agent/
    AgentChat.cs              the chat loop, and the approval prompt with its dry-run preview
    ModelClient.cs            the chat client for the model in appsettings.json
<!--#if (UseMcp) -->
    McpServer.cs              'dotnet run -- mcp': the same tools over the Model Context Protocol
<!--#endif -->
  Features/Todos/             one file per tool: the message ([AgentTool]) and its handler
    ListTodos.cs              query, risk Read: runs without asking
    AddTodo.cs                command, risk Write: you approve each call
    CompleteTodo.cs           command with a dry run
    DeleteTodo.cs             risk Destructive, with a dry run
    TodoStore.cs              the to-dos, in memory
<!--#if (tests) -->
tests/                        tool tests, and whole chats with a scripted model (no network)
<!--#endif -->
```

## Run it

Point it at a model in `appsettings.json` (`Model:Endpoint` and `Model:Name`). Any OpenAI-compatible endpoint works: OpenAI, Azure OpenAI, or [Ollama](https://ollama.com) on your machine (`http://localhost:11434/v1`). Then set the API key and start the chat:

```sh
cd src/VitreousAgent.1
dotnet user-secrets set Model:ApiKey <your key>      # Ollama accepts any value
dotnet run
```

```text
> what do I still have to do?
You have two open to-dos: renew the car insurance (due in 3 days) and book the dentist.
> the dentist is booked
Approve complete_todo (write)?
  arguments: {"id":2}
  preview:   {"id":2,"title":"Book the dentist","due":null,"done":true}
  [y/N] y
Done: "Book the dentist" is marked as done.
```

Each tool call is logged on stderr (category `Vitreous.Agents.Audit`). Set it to `Warning` in `appsettings.json` to hide those lines.
<!--#if (UseMcp) -->

## Use the tools from an MCP client

`dotnet run -- mcp` serves the same tools over the Model Context Protocol on stdin/stdout, for Claude Code, VS Code, Cursor or any other MCP client. It needs no model or API key: the client brings its own. For example, in Claude Code:

```sh
claude mcp add todos -- dotnet run --project /path/to/src/VitreousAgent.1 -- mcp
```

Tools that need approval ask you through MCP elicitation; a client that can't ask gets an `APPROVAL_REQUIRED` error, and the tool doesn't run.
<!--#endif -->
<!--#if (tests) -->

## Test it

```sh
dotnet test
```
<!--#endif -->

## Add a tool

1. Write a command or query and its handler, the same as for any Vitreous app.
2. Mark the message with `[AgentTool]`, and give it a `/// <summary>` and `<param>` tags: they are the prompt the model reads to decide when to call the tool and what to send.
3. Choose its risk: queries are `Read`, commands `Write` (approved each time). Make it `Destructive` when it can't be undone.
4. Return errors (`Error.NotFound`, `Error.Validation`, `Error.Conflict`) instead of throwing, with a message that tells the model what to do next.

The source generator registers the new tool at build time, so there is nothing to add to `Program.cs`. Mark arguments that hold secrets or personal data with `[Sensitive]`, so the audit shows `***`.

## Learn more

- [Agent tools](https://domduva.github.io/Vitreous/guides/agent-tools/): approval, dry runs, budgets, the audit, tracing and MCP
- [Project templates](https://domduva.github.io/Vitreous/guides/templates/): every option of this template
- [Commands, queries and notifications](https://domduva.github.io/Vitreous/concepts/messages/)
- [Results and errors](https://domduva.github.io/Vitreous/concepts/results-and-errors/)

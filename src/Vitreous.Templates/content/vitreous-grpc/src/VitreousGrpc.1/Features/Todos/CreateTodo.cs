#if (UseValidation)
using FluentValidation;
#endif
using Vitreous;
using Vitreous.Abstractions;

namespace VitreousGrpc._1.Features.Todos;

// A vertical slice: a feature's messages, handlers and service live in one folder, so a feature
// is read, changed or deleted in one place. Add the next message from its folder with:
//   dotnet new vitreous-command -n <Name>

// The command is a C# record, not the generated request message: the handler doesn't depend on the
// .proto, and the same handler would serve an API or a web page.
public sealed record CreateTodoCommand(string Title) : ICommand<TodoDto>;
#if (UseValidation)

// Runs before the handler. When it fails, the handler is skipped and the service gets
// Error.Validation with the messages per property, which the client receives as field violations
// (RpcErrorExtensions).
public sealed class CreateTodoValidator : AbstractValidator<CreateTodoCommand>
{
    public CreateTodoValidator()
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(200);
    }
}
#endif

public sealed class CreateTodoHandler(TodoStore store) : ICommandHandler<CreateTodoCommand, TodoDto>
{
    public ValueTask<Result<TodoDto>> Handle(CreateTodoCommand command, CancellationToken ct = default)
    {
#if (!UseValidation)
        // Expected failures are returned as an Error, not thrown.
        if (string.IsNullOrWhiteSpace(command.Title))
            return new(Error.Validation("A todo needs a title."));
        if (command.Title.Length > 200)
            return new(Error.Validation("A todo's title can't be longer than 200 characters."));

#endif
        return new(store.Add(command.Title.Trim()));
    }
}

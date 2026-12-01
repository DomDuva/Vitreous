#if (UseValidation)
using FluentValidation;
#endif
using Vitreous;
using Vitreous.Abstractions;

namespace VitreousBlazor._1.Features.Todos;

// A vertical slice: a feature's messages, handlers and components live in one folder, so a feature
// is read, changed or deleted in one place. Add the next message from its folder with:
//   dotnet new vitreous-command -n <Name>

// The create page sends this from its form. The failures are named after its properties, so they
// land on the form fields of the same name (see ValidationMessageStoreExtensions).
public sealed record CreateTodoCommand(string Title) : ICommand<TodoDto>;
#if (UseValidation)

// Runs before the handler. When it fails, the handler is skipped and the page gets
// Error.Validation with the messages per property, which go back to the form.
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

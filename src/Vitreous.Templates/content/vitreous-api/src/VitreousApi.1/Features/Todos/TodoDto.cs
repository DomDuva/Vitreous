namespace VitreousApi._1.Features.Todos;

/// <summary>A todo as the API returns it.</summary>
public sealed record TodoDto(Guid Id, string Title, bool Done);

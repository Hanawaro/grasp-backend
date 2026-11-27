namespace Grasp.Application.Common.Exceptions;

/// <summary>
/// Нарушение предусловий валидации. Единственное доменное исключение, которое
/// перехватывается middleware и превращается в ValidationProblemDetails.
/// </summary>
public sealed class RequestValidationException : Exception
{
    public RequestValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("Запрос содержит ошибки валидации.")
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

namespace WinUIModToggler.AppRuntime.Models;

public sealed record Result(
    bool IsSuccess,
    string? ErrorMessage = null)
{
    public static Result Success() => new(true);
    public static Result Fail(string message) => new(false, message);
}

public sealed record Result<T>(
    bool IsSuccess,
    T? Value = default,
    string? ErrorMessage = null)
{
    public static Result<T> Success(T value) => new(true, value);
    public static Result<T> Fail(string message) => new(false, default, message);
}
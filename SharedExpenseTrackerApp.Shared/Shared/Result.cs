namespace SharedExpenseTrackerApp.Domain.Shared;

public class Result<T>
{
    public bool IsSuccess { get; set; }
    public bool IsError => !IsSuccess;
    private EnumResType Type { get; set; }
    public string Message { get; set; } = string.Empty;
    public T? Data { get; set; }

    public EnumResType GetEnumType() => Type;

    public static Result<T> Success(T? data, string message = "Success") => new()
    {
        IsSuccess = true,
        Type = EnumResType.Success,
        Data = data,
        Message = message
    };

    public static Result<T> DeleteSuccess(string message = "Delete success") => new()
    {
        IsSuccess = true,
        Type = EnumResType.Success,
        Message = message
    };

    public static Result<T> ValidationError(string message, T? data = default) => new()
    {
        IsSuccess = false,
        Type = EnumResType.ValidationError,
        Data = data,
        Message = message
    };

    public static Result<T> SystemError(string message, T? data = default) => new()
    {
        IsSuccess = false,
        Type = EnumResType.SystemError,
        Data = data,
        Message = message
    };

    public static Result<T> NotFound(string message, T? data = default) => new()
    {
        IsSuccess = false,
        Type = EnumResType.NotFound,
        Data = data,
        Message = message
    };
}

public enum EnumResType
{
    None,
    Success,
    ValidationError,
    SystemError,
    NotFound
}

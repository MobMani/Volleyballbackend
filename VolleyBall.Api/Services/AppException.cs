namespace VolleyBall.Api.Services;

/// <summary>
/// A request that cannot be done, with a message for the person using the app. Turned into an
/// HTTP error whose "title" is the message (see ErrorHandler in Program.cs).
/// </summary>
public class AppException(string message, int status = StatusCodes.Status400BadRequest) : Exception(message)
{
    public int Status { get; } = status;

    public static AppException NotFound(string message) => new(message, StatusCodes.Status404NotFound);

    /// <summary>The data changed in the meantime, e.g. someone else bid first.</summary>
    public static AppException Conflict(string message) => new(message, StatusCodes.Status409Conflict);

    public static AppException Forbidden(string message) => new(message, StatusCodes.Status403Forbidden);
}

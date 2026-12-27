using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedExpenseTrackerApp.Database.AppDbContextModels;
using SharedExpenseTrackerApp.Database.DataStore;
using SharedExpenseTrackerApp.Domain.Models.Auth;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.Auth;

public class AuthService : IAuthService
{
    private const int MinimumPasswordLength = 8;

    private readonly IAppDataStore dataStore;
    private readonly ILogger<AuthService> logger;

    public AuthService(IAppDataStore dataStore, ILogger<AuthService> logger)
    {
        this.dataStore = dataStore;
        this.logger = logger;
    }

    public async Task<Result<LoginRespModel>> LoginAsync(LoginReqModel request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.Password))
            return Result<LoginRespModel>.ValidationError("Phone number and password are required.");

        try
        {
            var user = await dataStore.GetUserByPhoneAsync(request.PhoneNumber, ct);
            if (user is null)
                return Result<LoginRespModel>.ValidationError("Invalid phone number or password.");

            if (!BCrypt.Net.BCrypt.Verify(request.Password, user.Password))
                return Result<LoginRespModel>.ValidationError("Invalid password.");

            return Result<LoginRespModel>.Success(new LoginRespModel
            {
                Id = user.Id,
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber
            }, "Login successful.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Authentication lookup failures must be logged and rethrown rather than represented as invalid credentials.
            logger.LogError(ex, "LoginAsync failed unexpectedly.");
            throw;
        }
    }

    public async Task<Result<string>> RegisterAsync(RegisterReqModel request, CancellationToken ct = default)
    {
        if (request is null)
            return Result<string>.ValidationError("Registration details are required.");

        if (string.IsNullOrWhiteSpace(request.FullName))
            return Result<string>.ValidationError("Full name is required.");

        if (string.IsNullOrWhiteSpace(request.PhoneNumber))
            return Result<string>.ValidationError("Phone number is required.");

        var passwordError = ValidateNewPassword(request.Password, request.ConfirmPassword, "Password");
        if (passwordError is not null)
            return Result<string>.ValidationError(passwordError);

        try
        {
            if (await dataStore.UserPhoneExistsAsync(request.PhoneNumber, ct))
                return Result<string>.ValidationError("Phone number is already registered.");

            var user = new TblUser
            {
                FullName = request.FullName,
                PhoneNumber = request.PhoneNumber,
                Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
                CreatedAt = DateTime.UtcNow
            };

            await dataStore.AddUserAsync(user, ct);
            return Result<string>.Success("Registration successful.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "RegisterAsync encountered a database update conflict.");
            return Result<string>.ValidationError("Phone number is already registered.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "RegisterAsync failed unexpectedly.");
            return Result<string>.SystemError("An unexpected error occurred during registration. Please try again.");
        }
    }

    public async Task<Result<UserProfileRespModel>> GetCurrentUserAsync(long userId, CancellationToken ct = default)
    {
        try
        {
            var user = await dataStore.GetUserByIdAsync(userId, ct);
            if (user is null)
                return Result<UserProfileRespModel>.NotFound("User not found.");

            return Result<UserProfileRespModel>.Success(new UserProfileRespModel
            {
                Id = user.Id,
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber,
                CreatedAt = user.CreatedAt
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GetCurrentUserAsync failed unexpectedly for UserId {UserId}.", userId);
            return Result<UserProfileRespModel>.SystemError("An unexpected error occurred. Please try again.");
        }
    }

    public async Task<Result<string>> ForgotPasswordAsync(ForgotPasswordReqModel request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.PhoneNumber))
            return Result<string>.ValidationError("Phone number is required.");

        var passwordError = ValidateNewPassword(request.NewPassword, request.ConfirmPassword, "New password");
        if (passwordError is not null)
            return Result<string>.ValidationError(passwordError);

        try
        {
            var user = await dataStore.GetUserByPhoneAsync(request.PhoneNumber, ct);
            if (user is null)
                return Result<string>.NotFound("No account found with that phone number.");

            var hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            await dataStore.UpdateUserPasswordAsync(user.Id, hashedPassword, ct);

            return Result<string>.Success("Password has been reset successfully. Please sign in with your new password.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ForgotPasswordAsync failed unexpectedly.");
            return Result<string>.SystemError("An unexpected error occurred while resetting password. Please try again.");
        }
    }

    private static string? ValidateNewPassword(string? password, string? confirmPassword, string fieldLabel)
    {
        if (string.IsNullOrWhiteSpace(password))
            return $"{fieldLabel} is required.";

        if (password.Length < MinimumPasswordLength)
            return $"Password must be at least {MinimumPasswordLength} characters.";

        if (string.IsNullOrWhiteSpace(confirmPassword))
            return "Confirm password is required.";

        if (password != confirmPassword)
            return "Passwords do not match.";

        return null;
    }
}

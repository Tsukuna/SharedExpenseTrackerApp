using Microsoft.EntityFrameworkCore;
using SharedExpenseTrackerApp.Database.AppDbContextModels;
using SharedExpenseTrackerApp.Domain.Models.Auth;
using SharedExpenseTrackerApp.Domain.Shared;

namespace SharedExpenseTrackerApp.Domain.Features.Auth;

public class AuthService : IAuthService
{
    private readonly AppDbContext _dbContext;

    public AuthService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<LoginRespModel>> LoginAsync(LoginReqModel request, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.PhoneNumber) || string.IsNullOrWhiteSpace(request.Password))
                return Result<LoginRespModel>.ValidationError("Phone number and password are required.");

            var user = await _dbContext.TblUsers
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.PhoneNumber == request.PhoneNumber, ct);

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
        catch (Exception)
        {
            return Result<LoginRespModel>.SystemError("An unexpected error occurred during login. Please try again.");
        }
    }

    public async Task<Result<string>> RegisterAsync(RegisterReqModel request, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.FullName))
                return Result<string>.ValidationError("Full name is required.");
            if (string.IsNullOrWhiteSpace(request.PhoneNumber))
                return Result<string>.ValidationError("Phone number is required.");
            if (string.IsNullOrWhiteSpace(request.Password))
                return Result<string>.ValidationError("Password is required.");
            if (request.Password.Length < 8)
                return Result<string>.ValidationError("Password must be at least 6 characters.");
            if (string.IsNullOrWhiteSpace(request.ConfirmPassword))
                return Result<string>.ValidationError("Confirm password is required.");
            if (request.Password != request.ConfirmPassword)
                return Result<string>.ValidationError("Passwords do not match.");

            var exists = await _dbContext.TblUsers
                .AsNoTracking()
                .AnyAsync(u => u.PhoneNumber == request.PhoneNumber, ct);

            if (exists)
                return Result<string>.ValidationError("Phone number is already registered.");

            var hashed = BCrypt.Net.BCrypt.HashPassword(request.Password);

            var user = new TblUser
            {
                FullName = request.FullName,
                PhoneNumber = request.PhoneNumber,
                Password = hashed,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.TblUsers.Add(user);
            await _dbContext.SaveChangesAsync(ct);

            return Result<string>.Success("Registration successful.");
        }
        catch (DbUpdateException)
        {
            return Result<string>.ValidationError("Phone number is already registered.");
        }
        catch (Exception)
        {
            return Result<string>.SystemError("An unexpected error occurred during registration. Please try again.");
        }
    }

    public async Task<Result<UserProfileRespModel>> GetCurrentUserAsync(long userId, CancellationToken ct = default)
    {
        try
        {
            var user = await _dbContext.TblUsers
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId, ct);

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
        catch (Exception)
        {
            return Result<UserProfileRespModel>.SystemError("An unexpected error occurred. Please try again.");
        }
    }

    // shortcut: no OTP verification on password reset yet, upgrade to Gmail OTP before public release
    public async Task<Result<string>> ForgotPasswordAsync(ForgotPasswordReqModel request, CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.PhoneNumber))
                return Result<string>.ValidationError("Phone number is required.");
            if (string.IsNullOrWhiteSpace(request.NewPassword))
                return Result<string>.ValidationError("New password is required.");
            if (request.NewPassword.Length < 8)
                return Result<string>.ValidationError("Password must be at least 6 characters.");
            if (string.IsNullOrWhiteSpace(request.ConfirmPassword))
                return Result<string>.ValidationError("Confirm password is required.");
            if (request.NewPassword != request.ConfirmPassword)
                return Result<string>.ValidationError("Passwords do not match.");

            var user = await _dbContext.TblUsers
                .FirstOrDefaultAsync(u => u.PhoneNumber == request.PhoneNumber, ct);

            if (user is null)
                return Result<string>.NotFound("No account found with that phone number.");

            user.Password = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            await _dbContext.SaveChangesAsync(ct);

            return Result<string>.Success("Password has been reset successfully. Please sign in with your new password.");
        }
        catch (Exception)
        {
            return Result<string>.SystemError("An unexpected error occurred while resetting password. Please try again.");
        }
    }
}

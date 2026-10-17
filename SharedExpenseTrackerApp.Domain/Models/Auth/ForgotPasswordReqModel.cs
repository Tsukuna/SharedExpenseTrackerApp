namespace SharedExpenseTrackerApp.Domain.Models.Auth;

public class ForgotPasswordReqModel
{
    public string PhoneNumber { get; set; } = null!;
    public string NewPassword { get; set; } = null!;
    public string ConfirmPassword { get; set; } = null!;
}

using System.Globalization;
using Malabak.Modules.Identity.Application.Common;
using Microsoft.Extensions.Hosting;

namespace Malabak.Modules.Identity.Infrastructure.Services;

/// <summary>
/// Posts security alerts to the same Slack channel as OTP codes, for testing before an SMS provider is
/// integrated. Phone numbers are masked in the message; recovery and invitation links are shown because testers need them,
/// which is one more reason the Slack provider is refused in Production. Nothing but the alert kind is logged.
/// </summary>
public sealed class SlackSmsAlertService : ISmsAlertService
{
    private readonly SlackWebhookClient _slack;
    private readonly IHostEnvironment _environment;

    public SlackSmsAlertService(SlackWebhookClient slack, IHostEnvironment environment)
    {
        _slack = slack;
        _environment = environment;
    }

    public Task SendSecurityAlertAsync(string phoneNumber, SecurityAlert alert, CancellationToken cancellationToken = default) =>
        _slack.PostAsync(BuildMessage(phoneNumber, alert, _environment.EnvironmentName), $"{alert.Kind} security alert", cancellationToken);

    public static string BuildMessage(string phoneNumber, SecurityAlert alert, string environmentName)
    {
        var header = $"""
            *ملعبك — تنبيه أمان* ({environmentName})
            الرقم: `{PhoneNumberMasker.Mask(phoneNumber)}`
            """;

        return alert.Kind switch
        {
            SecurityAlertKind.PhoneChanged => $"""
                {header}
                النوع: تم تغيير رقم الحساب إلى `{PhoneNumberMasker.Mask(alert.NewPhoneNumber ?? string.Empty)}`
                رابط الاسترجاع (صالح 24 ساعة): {alert.RecoveryLink}
                """,
            SecurityAlertKind.PhoneRestored => $"""
                {header}
                النوع: تم استرجاع رقم الحساب وإنهاء كل الجلسات الأخرى
                """,
            SecurityAlertKind.NewDeviceSignIn => $"""
                {header}
                النوع: تسجيل دخول من جهاز جديد ({alert.DeviceName}) الساعة {alert.OccurredAtUtc?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC
                """,
            SecurityAlertKind.StaffInvitation => $"""
                {header}
                النوع: دعوة للانضمام إلى {alert.VenueName} بدور {alert.Role}
                رابط الدعوة (صالح 48 ساعة): {alert.InvitationLink}
                """,
            SecurityAlertKind.AccountActivation => $"""
                {header}
                النوع: تفعيل حساب ملعب جديد
                فعّل حسابك من اللينك ده: {alert.ActivationLink}
                """,
            SecurityAlertKind.AdminAccountSetup => $"""
                {header}
                حساب مشرف جديد. عيّن كلمة المرور خلال 30 دقيقة من الرابط: {alert.SetupLink}
                """,
            SecurityAlertKind.PasswordReset => $"""
                {header}
                طلب تغيير كلمة المرور. استخدم الرابط خلال 30 دقيقة: {alert.SetupLink}
                """,
            _ => $"""
                {header}
                النوع: {alert.Kind}
                """,
        };
    }
}

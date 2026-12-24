using FastBip.Services.Interfaces;

namespace FastBip.Services;

/// <summary>Password reset email text in the language chosen on the page.</summary>
public static class PasswordResetEmail
{
    public static EmailMessage Build(string to, string link, string? language)
    {
        return PushLanguages.Normalize(language) switch
        {
            PushLanguages.French => new EmailMessage(
                to,
                "Réinitialiser votre mot de passe FastBip",
                string.Join("\n",
                    "Bonjour,",
                    "",
                    "Nous avons reçu une demande de réinitialisation du mot de passe de votre compte FastBip.",
                    "",
                    "Ouvrez ce lien pour choisir un nouveau mot de passe :",
                    link,
                    "",
                    "Le lien est valable 1 heure et ne peut être utilisé qu’une fois. Si vous n’avez pas demandé cette réinitialisation, ignorez cet e-mail ; votre mot de passe reste inchangé.",
                    "",
                    "FastBip")),

            PushLanguages.Arabic => new EmailMessage(
                to,
                "إعادة تعيين كلمة مرور FastBip",
                string.Join("\n",
                    "مرحبًا،",
                    "",
                    "تلقينا طلبًا لإعادة تعيين كلمة المرور لحسابك في FastBip.",
                    "",
                    "افتح هذا الرابط لاختيار كلمة مرور جديدة:",
                    link,
                    "",
                    "الرابط صالح لمدة ساعة واحدة ويمكن استخدامه مرة واحدة فقط. إذا لم تطلب إعادة التعيين، يمكنك تجاهل هذه الرسالة وستبقى كلمة المرور كما هي.",
                    "",
                    "FastBip")),

            _ => new EmailMessage(
                to,
                "Reset your FastBip password",
                string.Join("\n",
                    "Hello,",
                    "",
                    "We received a request to reset the password of your FastBip account.",
                    "",
                    "Open this link to choose a new password:",
                    link,
                    "",
                    "The link works for 1 hour and can be used once. If you did not ask for a password reset, you can ignore this email; your password stays the same.",
                    "",
                    "FastBip"))
        };
    }
}
